using System;
using System.Collections.Generic;
using System.Data;
using TShockAPI;
using TShockAPI.DB;

namespace TEconomy
{
    public class MarketListing
    {
        public int ID;
        public string SellerAccount; // نام اکانت فروشنده (برای واریز پول)
        public string SellerName;    // نام نمایشی فروشنده (برای نمایش در چت)
        public int ItemID;
        public string ItemName;
        public int Stack;
        public byte Prefix;
        public long Price;
        public DateTime ListedAt;
    }

    public class MarketManager
    {
        private readonly Database _db;
        private readonly EconomyManager _economy;

        public MarketManager(Database db, EconomyManager economy)
        {
            _db = db;
            _economy = economy;
        }

        // ثبت یک آگهی جدید در بازار، آی‌دی آگهی جدید را برمی‌گرداند (یا -1 در صورت خطا)
        public int CreateListing(string sellerAccount, string sellerDisplayName, int itemId, string itemName, int stack, int prefix, long price)
        {
            try
            {
                _db.Connection.Query(
                    "INSERT INTO TEconomy_Market (SellerAccount, SellerName, ItemID, ItemName, Stack, Prefix, Price, ListedAt) VALUES (@0, @1, @2, @3, @4, @5, @6, @7)",
                    sellerAccount, sellerDisplayName, itemId, itemName, stack, prefix, price, DateTime.UtcNow);

                string idQuery = _db.Connection.GetSqlType() == SqlType.Sqlite
                    ? "SELECT last_insert_rowid() AS ID"
                    : "SELECT LAST_INSERT_ID() AS ID";

                using var reader = _db.Connection.QueryReader(idQuery);
                if (reader.Read()) return reader.Get<int>("ID");
                return -1;
            }
            catch (Exception ex)
            {
                TShock.Log.ConsoleError($"[TEconomy] خطا در ثبت آگهی بازار: {ex.Message}");
                return -1;
            }
        }

        public List<MarketListing> ListActive()
        {
            var result = new List<MarketListing>();
            using var reader = _db.Connection.QueryReader("SELECT * FROM TEconomy_Market ORDER BY ID");
            while (reader.Read())
                result.Add(ReadListing(reader));
            return result;
        }

        public List<MarketListing> ListBySeller(string sellerAccount)
        {
            var result = new List<MarketListing>();
            using var reader = _db.Connection.QueryReader(
                "SELECT * FROM TEconomy_Market WHERE SellerAccount = @0 ORDER BY ID", sellerAccount);
            while (reader.Read())
                result.Add(ReadListing(reader));
            return result;
        }

        public MarketListing GetListing(int id)
        {
            using var reader = _db.Connection.QueryReader("SELECT * FROM TEconomy_Market WHERE ID = @0", id);
            if (!reader.Read()) return null;
            return ReadListing(reader);
        }

        private bool RemoveListing(int id)
        {
            int affected = _db.Connection.Query("DELETE FROM TEconomy_Market WHERE ID = @0", id);
            return affected > 0;
        }

        private MarketListing ReadListing(IDataReader reader)
        {
            return new MarketListing
            {
                ID = reader.Get<int>("ID"),
                SellerAccount = reader.Get<string>("SellerAccount"),
                SellerName = reader.Get<string>("SellerName"),
                ItemID = reader.Get<int>("ItemID"),
                ItemName = reader.Get<string>("ItemName"),
                Stack = reader.Get<int>("Stack"),
                Prefix = (byte)reader.Get<int>("Prefix"),
                Price = reader.Get<long>("Price"),
                ListedAt = reader.Get<DateTime>("ListedAt")
            };
        }

        // خرید یک آگهی از بازار توسط بازیکن دیگر
        public (bool success, string message) BuyListing(TSPlayer buyer, int listingId)
        {
            var listing = GetListing(listingId);
            if (listing == null)
                return (false, "این آگهی دیگر در بازار وجود ندارد (شاید قبلاً فروخته شده).");

            if (listing.SellerAccount.Equals(buyer.Account.Name, StringComparison.OrdinalIgnoreCase))
                return (false, "نمی‌توانید آیتم خودتان را بخرید. برای لغو آگهی از /market cancel <شماره> استفاده کنید.");

            long balance = _economy.GetBalance(buyer.Account.Name);
            if (balance < listing.Price)
                return (false, $"موجودی کافی نیست. قیمت: {_economy.FormatCurrency(listing.Price)}، موجودی شما: {_economy.FormatCurrency(balance)}");

            if (!_economy.SubtractBalance(buyer.Account.Name, listing.Price))
                return (false, "خطا در کسر موجودی. دوباره تلاش کنید.");

            // پول به حساب فروشنده واریز می‌شود، حتی اگر آنلاین نباشد (مستقیم در دیتابیس)
            _economy.AddBalance(listing.SellerAccount, listing.Price);

            // آگهی از بازار حذف می‌شود
            RemoveListing(listingId);

            // آیتم را به خریدار بده
            buyer.GiveItem(listing.ItemID, listing.Stack, prefix: listing.Prefix);

            return (true, $"شما {listing.Stack}x {listing.ItemName} را از {listing.SellerName} به قیمت {_economy.FormatCurrency(listing.Price)} خریدید.");
        }

        // لغو آگهی توسط خود فروشنده - آیتم به اینونتوری‌اش برمی‌گردد
        public (bool success, string message) CancelListing(TSPlayer player, int listingId)
        {
            var listing = GetListing(listingId);
            if (listing == null)
                return (false, "این آگهی وجود ندارد.");

            if (!listing.SellerAccount.Equals(player.Account.Name, StringComparison.OrdinalIgnoreCase)
                && !player.HasPermission("teconomy.admin"))
                return (false, "این آگهی متعلق به شما نیست.");

            RemoveListing(listingId);
            player.GiveItem(listing.ItemID, listing.Stack, prefix: listing.Prefix);

            return (true, $"آگهی #{listingId} لغو شد و {listing.Stack}x {listing.ItemName} به اینونتوری شما برگشت.");
        }
    }
}
