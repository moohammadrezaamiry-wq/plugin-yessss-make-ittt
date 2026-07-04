using System;
using System.IO;
using Terraria;
using TerrariaApi.Server;
using TShockAPI;

namespace TEconomy
{
    [ApiVersion(2, 1)]
    public class TEconomyPlugin : TerrariaPlugin
    {
        public override string Name => "TEconomy";
        public override string Author => "Claude";
        public override string Description => "سیستم اقتصاد: تبدیل دستی سکه به موجودی با /add، فروشگاه و انتقال پول";
        public override Version Version => new Version(1, 0, 0);

        private Config _config;
        private Database _db;
        private EconomyManager _economy;
        private ShopManager _shop;
        private MarketManager _market;
        private Commands _commands;

        public TEconomyPlugin(Main game) : base(game) { }

        public override void Initialize()
        {
            string configPath = Path.Combine(TShock.SavePath, "TEconomy", "Config.json");
            _config = Config.Load(configPath);

            _db = new Database(_config);
            _economy = new EconomyManager(_db, _config);

            string shopPath = Path.Combine(TShock.SavePath, "TEconomy", "shop.json");
            _shop = new ShopManager(shopPath, _economy);

            _market = new MarketManager(_db, _economy);

            _commands = new Commands(_economy, _shop, _market);

            RegisterCommands();

            TShock.Log.ConsoleInfo("[TEconomy] پلاگین با موفقیت بارگذاری شد.");
        }

        private void RegisterCommands()
        {
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Balance, "balance", "bal"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Add, "add"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Pay, "pay"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Shop, "sshop"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Buy, "buy"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Sell, "sell"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.use", _commands.Market, "market"));

            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.admin", _commands.ShopReload, "shopreload"));
            TShockAPI.Commands.ChatCommands.Add(new Command("teconomy.admin", _commands.EconomyAdmin, "economy", "eco"));
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
        }
    }
}
