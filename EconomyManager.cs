using System;
using System.Data;
using Terraria;
using TShockAPI;

namespace TEconomy
{
    public class EconomyManager
    {
        private readonly Database _db;
        private readonly Config _config;

        // آی‌دی آیتم‌های سکه در ترریا
        private const int CopperCoinID = 71;
        private const int SilverCoinID = 72;
        private const int GoldCoinID = 73;
        private const int PlatinumCoinID = 74;

        public EconomyManager(Database db, Config config)
        {
            _db = db;
            _config = config;
        }

        // موجودی را بر حسب کوچکترین واحد (معادل سکه مسی) برمی‌گرداند
        public long GetBalance(string username)
        {
            using var reader = _db.Connection.QueryReader(
                "SELECT Balance FROM TEconomy_Balances WHERE Username = @0", username);

            if (reader.Read())
                return reader.Get<long>("Balance");

            // اگر بازیکن هنوز رکورد ندارد، یکی برایش بساز
            _db.Connection.Query(
                "INSERT INTO TEconomy_Balances (Username, Balance) VALUES (@0, 0)", username);
            return 0;
        }

        public void SetBalance(string username, long amount)
        {
            if (amount < 0) amount = 0;

            // مطمئن شو رکورد وجود دارد
            GetBalance(username);

            _db.Connection.Query(
                "UPDATE TEconomy_Balances SET Balance = @0 WHERE Username = @1", amount, username);

            Log(username, "SET", amount, "تنظیم دستی موجودی");
        }

        public void AddBalance(string username, long amount)
        {
            if (amount <= 0) return;
            long current = GetBalance(username);
            SetBalanceRaw(username, current + amount);
            Log(username, "ADD", amount, "افزایش موجودی");
        }

        public bool SubtractBalance(string username, long amount)
        {
            if (amount <= 0) return false;
            long current = GetBalance(username);
            if (current < amount) return false;

            SetBalanceRaw(username, current - amount);
            Log(username, "SUB", amount, "کاهش موجودی");
            return true;
        }

        private void SetBalanceRaw(string username, long amount)
        {
            _db.Connection.Query(
                "UPDATE TEconomy_Balances SET Balance = @0 WHERE Username = @1", amount, username);
        }

        // انتقال پول بین دو بازیکن
        public bool TryPay(string fromUser, string toUser, long amount)
        {
            if (amount <= 0) return false;
            if (!SubtractBalance(fromUser, amount)) return false;

            AddBalance(toUser, amount);
            Log(fromUser, "PAY", amount, $"انتقال به {toUser}");
            return true;
        }

        // اسکن اینونتوری بازیکن و کم کردن سکه‌های فیزیکی به اندازه‌ی amount درخواستی، سپس افزودن معادلش به موجودی بانکی.
        // نرخ تبدیل: مسی=1، نقره=10، طلا=100، پلاتینیوم=1000
        public (bool success, string message) TryAddFromCoins(TSPlayer player, long amount)
        {
            if (amount <= 0)
                return (false, "مقدار باید یک عدد مثبت باشد.");

            if (player?.TPlayer == null)
                return (false, "خطای داخلی، دوباره تلاش کنید.");

            var inventory = player.TPlayer.inventory;

            // شمارش تعداد کل هر نوع سکه در کل اینونتوری
            int platinumCount = 0, goldCount = 0, silverCount = 0, copperCount = 0;
            for (int i = 0; i < inventory.Length; i++)
            {
                var item = inventory[i];
                if (item == null || item.stack <= 0) continue;

                if (item.netID == PlatinumCoinID) platinumCount += item.stack;
                else if (item.netID == GoldCoinID) goldCount += item.stack;
                else if (item.netID == SilverCoinID) silverCount += item.stack;
                else if (item.netID == CopperCoinID) copperCount += item.stack;
            }

            // الگوریتم حریصانه از بزرگترین واحد به کوچکترین، برای رسیدن دقیق به amount
            long remaining = amount;

            int takePlatinum = (int)Math.Min(platinumCount, remaining / 1000);
            remaining -= takePlatinum * 1000L;

            int takeGold = (int)Math.Min(goldCount, remaining / 100);
            remaining -= takeGold * 100L;

            int takeSilver = (int)Math.Min(silverCount, remaining / 10);
            remaining -= takeSilver * 10L;

            int takeCopper = (int)Math.Min(copperCount, remaining);
            remaining -= takeCopper;

            if (remaining > 0)
            {
                return (false,
                    $"سکه‌ی کافی برای ساختن دقیقاً {FormatCurrency(amount)} ندارید. " +
                    "(هر سکه مسی=1، نقره=10، طلا=100، پلاتینیوم=1000)");
            }

            // حذف واقعی سکه‌ها از اینونتوری
            RemoveCoinsFromInventory(player, PlatinumCoinID, takePlatinum);
            RemoveCoinsFromInventory(player, GoldCoinID, takeGold);
            RemoveCoinsFromInventory(player, SilverCoinID, takeSilver);
            RemoveCoinsFromInventory(player, CopperCoinID, takeCopper);

            AddBalance(player.Account.Name, amount);

            return (true, $"{FormatCurrency(amount)} به موجودی شما اضافه شد.");
        }

        // تعداد count عدد از سکه‌ی netID را از اسلات‌های اینونتوری بازیکن کم می‌کند
        private void RemoveCoinsFromInventory(TSPlayer player, int netID, int count)
        {
            if (count <= 0) return;

            var inventory = player.TPlayer.inventory;
            int remainingToRemove = count;

            for (int i = 0; i < inventory.Length && remainingToRemove > 0; i++)
            {
                var item = inventory[i];
                if (item == null || item.netID != netID || item.stack <= 0) continue;

                int take = Math.Min(item.stack, remainingToRemove);
                item.stack -= take;
                remainingToRemove -= take;

                if (item.stack <= 0)
                    inventory[i] = new Item();

                NetMessage.SendData((int)Terraria.ID.PacketTypes.PlayerSlot, -1, -1, null, player.Index, i);
            }
        }

        public string FormatCurrency(long amount)
        {
            return $"{amount:N0} {_config.CurrencyName}";
        }

        private void Log(string username, string action, long amount, string detail)
        {
            try
            {
                _db.Connection.Query(
                    "INSERT INTO TEconomy_Log (Username, Action, Amount, Detail, Time) VALUES (@0, @1, @2, @3, @4)",
                    username, action, amount, detail, DateTime.UtcNow);
            }
            catch { /* لاگ اختیاری است، نباید کل عملیات را متوقف کند */ }
        }
    }
}
