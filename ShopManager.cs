using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using TShockAPI;

namespace TEconomy
{
    public class ShopItem
    {
        // شماره‌ای که بازیکن‌ها موقع خرید با /buy وارد می‌کنند (خودکار بر اساس ترتیب فایل تعیین می‌شود)
        [JsonIgnore]
        public int Slot;

        public string Name { get; set; } = "آیتم جدید";
        public int ItemID { get; set; }
        public int Stack { get; set; } = 1;
        public long Price { get; set; }

        // اختیاری: پیشوند/جنس آیتم (مثلا برای زره‌های Legendary و ...)، اگر لازم نداشتید 0 بگذارید
        public int Prefix { get; set; } = 0;
    }

    public class ShopManager
    {
        private readonly string _shopPath;
        private readonly EconomyManager _economy;
        private List<ShopItem> _items = new();
        private readonly object _lock = new();

        public ShopManager(string shopPath, EconomyManager economy)
        {
            _shopPath = shopPath;
            _economy = economy;
            Load();
        }

        // فایل shop.json را از دیسک می‌خواند. اگر وجود نداشته باشد، یک نمونه پیش‌فرض می‌سازد
        public void Load()
        {
            lock (_lock)
            {
                try
                {
                    if (!File.Exists(_shopPath))
                    {
                        CreateDefaultFile();
                    }

                    string json = File.ReadAllText(_shopPath);
                    var items = JsonConvert.DeserializeObject<List<ShopItem>>(json) ?? new List<ShopItem>();

                    for (int i = 0; i < items.Count; i++)
                        items[i].Slot = i + 1; // شماره‌ی نمایشی از ۱ شروع می‌شود

                    _items = items;
                }
                catch (Exception ex)
                {
                    TShock.Log.ConsoleError($"[TEconomy] خطا در خواندن shop.json: {ex.Message}");
                    if (_items == null) _items = new List<ShopItem>();
                }
            }
        }

        private void CreateDefaultFile()
        {
            var defaultItems = new List<ShopItem>
            {
                new ShopItem { Name = "معجون شفا", ItemID = 28, Stack = 5, Price = 200 },
                new ShopItem { Name = "شمشیر آتشین", ItemID = 3070, Stack = 1, Price = 5000 },
                new ShopItem { Name = "بمب دینامیت", ItemID = 47, Stack = 10, Price = 1000 },
            };

            Directory.CreateDirectory(Path.GetDirectoryName(_shopPath)!);
            File.WriteAllText(_shopPath, JsonConvert.SerializeObject(defaultItems, Formatting.Indented));
        }

        public List<ShopItem> ListItems()
        {
            lock (_lock)
            {
                return _items.ToList();
            }
        }

        public ShopItem GetItem(int slot)
        {
            lock (_lock)
            {
                return _items.FirstOrDefault(i => i.Slot == slot);
            }
        }

        public (bool success, string message) BuyItem(TSPlayer player, int slot)
        {
            var item = GetItem(slot);
            if (item == null)
                return (false, "این شماره آیتم در فروشگاه وجود ندارد.");

            long balance = _economy.GetBalance(player.Account.Name);
            if (balance < item.Price)
                return (false, $"موجودی کافی نیست. قیمت: {_economy.FormatCurrency(item.Price)}، موجودی شما: {_economy.FormatCurrency(balance)}");

            if (!_economy.SubtractBalance(player.Account.Name, item.Price))
                return (false, "خطا در کسر موجودی. دوباره تلاش کنید.");

            player.GiveItem(item.ItemID, item.Stack, prefix: (byte)item.Prefix);
            return (true, $"شما {item.Stack}x {item.Name} را به قیمت {_economy.FormatCurrency(item.Price)} خریدید.");
        }
    }
}
