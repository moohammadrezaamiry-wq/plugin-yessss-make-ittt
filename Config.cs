using System;
using System.IO;
using Newtonsoft.Json;

namespace TEconomy
{
    public class Config
    {
        // نوع دیتابیس: "sqlite" یا "mysql"
        public string StorageType { get; set; } = "sqlite";

        // تنظیمات MySQL (فقط وقتی StorageType = mysql استفاده می‌شود)
        public string MySqlHost { get; set; } = "localhost:3306";
        public string MySqlDbName { get; set; } = "teconomy";
        public string MySqlUsername { get; set; } = "root";
        public string MySqlPassword { get; set; } = "";

        // نام واحد پول که در چت نمایش داده می‌شود
        public string CurrencyName { get; set; } = "Terra Coin";
        public string CurrencySymbol { get; set; } = "TC";

        public static Config Load(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    var def = new Config();
                    def.Save(path);
                    return def;
                }

                return JsonConvert.DeserializeObject<Config>(File.ReadAllText(path)) ?? new Config();
            }
            catch (Exception ex)
            {
                TShockAPI.TShock.Log.ConsoleError($"[TEconomy] خطا در خواندن Config.json: {ex.Message}");
                return new Config();
            }
        }

        public void Save(string path)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, JsonConvert.SerializeObject(this, Formatting.Indented));
            }
            catch (Exception ex)
            {
                TShockAPI.TShock.Log.ConsoleError($"[TEconomy] خطا در ذخیره Config.json: {ex.Message}");
            }
        }
    }
}
