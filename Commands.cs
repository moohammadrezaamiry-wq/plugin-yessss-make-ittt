using System;
using System.Linq;
using System.Text;
using Terraria;
using TShockAPI;

namespace TEconomy
{
    public class Commands
    {
        private readonly EconomyManager _economy;
        private readonly ShopManager _shop;
        private readonly MarketManager _market;

        public Commands(EconomyManager economy, ShopManager shop, MarketManager market)
        {
            _economy = economy;
            _shop = shop;
            _market = market;
        }

        // /balance یا /bal [نام بازیکن]
        public void Balance(CommandArgs args)
        {
            var player = args.Player;

            if (args.Parameters.Count == 0)
            {
                long bal = _economy.GetBalance(player.Account.Name);
                player.SendInfoMessage($"موجودی شما: {_economy.FormatCurrency(bal)}");
                return;
            }

            if (!player.HasPermission("teconomy.admin"))
            {
                player.SendErrorMessage("شما اجازه دیدن موجودی دیگران را ندارید.");
                return;
            }

            string targetName = args.Parameters[0];
            long targetBal = _economy.GetBalance(targetName);
            player.SendInfoMessage($"موجودی {targetName}: {_economy.FormatCurrency(targetBal)}");
        }

        // /add <مقدار> -> تبدیل دستی سکه‌های اینونتوری به موجودی بانکی
        // نرخ: مسی=1، نقره=10، طلا=100، پلاتینیوم=1000
        public void Add(CommandArgs args)
        {
            var player = args.Player;

            if (args.Parameters.Count < 1 || !long.TryParse(args.Parameters[0], out long amount) || amount <= 0)
            {
                player.SendErrorMessage("استفاده صحیح: /add <مقدار>  (مثال: /add 1000)");
                player.SendInfoMessage("نرخ تبدیل: هر سکه مسی=1، نقره=10، طلا=100، پلاتینیوم=1000");
                return;
            }

            var (success, message) = _economy.TryAddFromCoins(player, amount);
            if (success)
                player.SendSuccessMessage(message);
            else
                player.SendErrorMessage(message);
        }

        // /pay <نام بازیکن> <مقدار>
        public void Pay(CommandArgs args)
        {
            var player = args.Player;

            if (args.Parameters.Count < 2)
            {
                player.SendErrorMessage("استفاده صحیح: /pay <نام بازیکن> <مقدار>");
                return;
            }

            var targetPlayers = TSPlayer.FindByNameOrID(args.Parameters[0]);
            if (targetPlayers.Count == 0)
            {
                player.SendErrorMessage("بازیکنی با این نام آنلاین پیدا نشد.");
                return;
            }
            if (targetPlayers.Count > 1)
            {
                player.SendErrorMessage("چند بازیکن با این نام پیدا شد، دقیق‌تر بنویسید.");
                return;
            }

            var target = targetPlayers[0];

            if (!long.TryParse(args.Parameters[1], out long amount) || amount <= 0)
            {
                player.SendErrorMessage("مقدار وارد شده معتبر نیست.");
                return;
            }

            if (target.Account.Name == player.Account.Name)
            {
                player.SendErrorMessage("نمی‌توانید به خودتان پول بفرستید.");
                return;
            }

            if (_economy.TryPay(player.Account.Name, target.Account.Name, amount))
            {
                player.SendSuccessMessage($"{_economy.FormatCurrency(amount)} به {target.Name} ارسال شد.");
                target.SendSuccessMessage($"{_economy.FormatCurrency(amount)} از {player.Name} دریافت کردید.");
            }
            else
            {
                player.SendErrorMessage("موجودی کافی نیست.");
            }
        }

        // /sshop -> لیست آیتم‌های فروشگاه سرور
        public void Shop(CommandArgs args)
        {
            var items = _shop.ListItems();
            if (items.Count == 0)
            {
                args.Player.SendInfoMessage("فروشگاه در حال حاضر خالی است.");
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("--- فروشگاه ---");
            foreach (var item in items)
            {
                sb.AppendLine($"#{item.Slot} - {item.Name} x{item.Stack} : {_economy.FormatCurrency(item.Price)}");
            }
            sb.Append("برای خرید: /buy <شماره آیتم>");

            args.Player.SendInfoMessage(sb.ToString());
        }

        // /buy <شماره آیتم>
        public void Buy(CommandArgs args)
        {
            if (args.Parameters.Count < 1 || !int.TryParse(args.Parameters[0], out int shopId))
            {
                args.Player.SendErrorMessage("استفاده صحیح: /buy <شماره آیتم> (لیست را با /sshop ببینید)");
                return;
            }

            var (success, message) = _shop.BuyItem(args.Player, shopId);
            if (success)
                args.Player.SendSuccessMessage(message);
            else
                args.Player.SendErrorMessage(message);
        }

        // /sell <قیمت> [تعداد] -> آیتمی که در دست دارید (اسلات انتخابی هات‌بار) را در بازار می‌گذارد
        public void Sell(CommandArgs args)
        {
            var player = args.Player;

            if (args.Parameters.Count < 1)
            {
                player.SendErrorMessage("استفاده صحیح: /sell <قیمت> [تعداد]");
                player.SendInfoMessage("آیتمی که می‌خواهید بفروشید را در اسلات انتخابی هات‌بار نگه دارید و دستور را بزنید.");
                return;
            }

            if (!long.TryParse(args.Parameters[0], out long price) || price <= 0)
            {
                player.SendErrorMessage("قیمت باید یک عدد مثبت باشد.");
                return;
            }

            var heldItem = player.SelectedItem;
            if (heldItem == null || heldItem.type <= 0 || heldItem.stack <= 0)
            {
                player.SendErrorMessage("باید آیتمی که می‌خواهید بفروشید را در دست داشته باشید.");
                return;
            }

            int sellStack = heldItem.stack;
            if (args.Parameters.Count >= 2)
            {
                if (!int.TryParse(args.Parameters[1], out sellStack) || sellStack <= 0 || sellStack > heldItem.stack)
                {
                    player.SendErrorMessage($"تعداد نامعتبر است. شما {heldItem.stack} عدد از این آیتم دارید.");
                    return;
                }
            }

            int itemType = heldItem.type;
            int prefix = heldItem.prefix;
            string itemName = heldItem.Name;
            int selectedSlot = player.TPlayer.selectedItem;

            // آیتم را از اینونتوری بازیکن کم کن
            if (sellStack >= heldItem.stack)
            {
                player.TPlayer.inventory[selectedSlot] = new Item();
            }
            else
            {
                heldItem.stack -= sellStack;
            }
            NetMessage.SendData((int)Terraria.ID.PacketTypes.PlayerSlot, -1, -1, null, player.Index, selectedSlot);

            int listingId = _market.CreateListing(player.Account.Name, player.Name, itemType, itemName, sellStack, prefix, price);

            if (listingId < 0)
            {
                player.SendErrorMessage("خطا در ثبت آگهی. لطفاً دوباره تلاش کنید.");
                return;
            }

            player.SendSuccessMessage(
                $"آگهی #{listingId} ثبت شد: {sellStack}x {itemName} به قیمت {_economy.FormatCurrency(price)}. " +
                "با /market می‌توانید ببینیدش.");
        }

        // /market [list|buy|cancel|my] ...
        public void Market(CommandArgs args)
        {
            var player = args.Player;
            string sub = args.Parameters.Count > 0 ? args.Parameters[0].ToLower() : "list";

            switch (sub)
            {
                case "buy":
                    {
                        if (args.Parameters.Count < 2 || !int.TryParse(args.Parameters[1], out int buyId))
                        {
                            player.SendErrorMessage("استفاده صحیح: /market buy <شماره آگهی>");
                            return;
                        }

                        var (success, message) = _market.BuyListing(player, buyId);
                        if (success) player.SendSuccessMessage(message);
                        else player.SendErrorMessage(message);
                        break;
                    }

                case "cancel":
                    {
                        if (args.Parameters.Count < 2 || !int.TryParse(args.Parameters[1], out int cancelId))
                        {
                            player.SendErrorMessage("استفاده صحیح: /market cancel <شماره آگهی>");
                            return;
                        }

                        var (success, message) = _market.CancelListing(player, cancelId);
                        if (success) player.SendSuccessMessage(message);
                        else player.SendErrorMessage(message);
                        break;
                    }

                case "my":
                    {
                        var myListings = _market.ListBySeller(player.Account.Name);
                        if (myListings.Count == 0)
                        {
                            player.SendInfoMessage("شما هیچ آگهی فعالی ندارید.");
                            return;
                        }

                        var sbMy = new StringBuilder();
                        sbMy.AppendLine("--- آگهی‌های شما ---");
                        foreach (var l in myListings)
                            sbMy.AppendLine($"#{l.ID} - {l.Stack}x {l.ItemName} : {_economy.FormatCurrency(l.Price)}");
                        player.SendInfoMessage(sbMy.ToString());
                        break;
                    }

                case "list":
                default:
                    {
                        var listings = _market.ListActive();
                        if (listings.Count == 0)
                        {
                            player.SendInfoMessage("در حال حاضر هیچ آگهی‌ای در بازار نیست. با /sell <قیمت> آیتمی برای فروش بگذارید.");
                            return;
                        }

                        var sb = new StringBuilder();
                        sb.AppendLine("--- بازار بازیکنان ---");
                        foreach (var l in listings)
                            sb.AppendLine($"#{l.ID} - {l.Stack}x {l.ItemName} : {_economy.FormatCurrency(l.Price)} (فروشنده: {l.SellerName})");
                        sb.Append("خرید: /market buy <شماره> | لغو آگهی خودتان: /market cancel <شماره> | آگهی‌های من: /market my");

                        player.SendInfoMessage(sb.ToString());
                        break;
                    }
            }
        }

        // /shopreload  (ادمین) — بعد از اینکه shop.json را دستی ویرایش کردید، بدون ری‌استارت سرور اعمال می‌شود
        public void ShopReload(CommandArgs args)
        {
            try
            {
                _shop.Load();
                args.Player.SendSuccessMessage("فایل shop.json دوباره بارگذاری شد.");
            }
            catch (Exception ex)
            {
                args.Player.SendErrorMessage($"خطا در بارگذاری shop.json: {ex.Message}");
            }
        }

        // /economy give/take/set <نام بازیکن> <مقدار>  (ادمین)
        public void EconomyAdmin(CommandArgs args)
        {
            if (args.Parameters.Count < 3)
            {
                args.Player.SendErrorMessage("استفاده صحیح: /economy <give|take|set> <نام بازیکن> <مقدار>");
                return;
            }

            string action = args.Parameters[0].ToLower();
            string targetName = args.Parameters[1];

            if (!long.TryParse(args.Parameters[2], out long amount) || amount < 0)
            {
                args.Player.SendErrorMessage("مقدار نامعتبر است.");
                return;
            }

            switch (action)
            {
                case "give":
                    _economy.AddBalance(targetName, amount);
                    args.Player.SendSuccessMessage($"{_economy.FormatCurrency(amount)} به {targetName} اضافه شد.");
                    break;
                case "take":
                    _economy.SubtractBalance(targetName, amount);
                    args.Player.SendSuccessMessage($"{_economy.FormatCurrency(amount)} از {targetName} کسر شد.");
                    break;
                case "set":
                    _economy.SetBalance(targetName, amount);
                    args.Player.SendSuccessMessage($"موجودی {targetName} روی {_economy.FormatCurrency(amount)} تنظیم شد.");
                    break;
                default:
                    args.Player.SendErrorMessage("عملیات نامعتبر. از give, take یا set استفاده کنید.");
                    break;
            }
        }
    }
}
