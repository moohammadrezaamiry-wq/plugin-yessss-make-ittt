using System;
using System.Data;
using System.IO;
using MySql.Data.MySqlClient;
using System.Data.SQLite;
using TShockAPI;
using TShockAPI.DB;

namespace TEconomy
{
    public class Database
    {
        public IDbConnection Connection { get; private set; }
        private readonly Config _config;

        public Database(Config config)
        {
            _config = config;

            if (config.StorageType.Equals("mysql", StringComparison.OrdinalIgnoreCase))
            {
                Connection = new MySqlConnection(string.Format(
                    "Server={0};Database={1};Uid={2};Pwd={3};",
                    config.MySqlHost.Split(':')[0],
                    config.MySqlDbName,
                    config.MySqlUsername,
                    config.MySqlPassword));
            }
            else
            {
                string dbPath = Path.Combine(TShock.SavePath, "teconomy.sqlite");
                Connection = new SQLiteConnection($"Data Source={dbPath};Version=3;");
            }

            CreateTables();
        }

        private void CreateTables()
        {
            var creator = new SqlTableCreator(Connection,
                Connection.GetSqlType() == SqlType.Sqlite
                    ? (IQueryBuilder)new SqliteQueryCreator()
                    : new MysqlQueryCreator());

            var economyTable = new SqlTable("TEconomy_Balances",
                new SqlColumn("Username", MySqlDbType.VarChar, 128) { Primary = true },
                new SqlColumn("Balance", MySqlDbType.Int64) { DefaultValue = "0" }
            );

            var marketTable = new SqlTable("TEconomy_Market",
                new SqlColumn("ID", MySqlDbType.Int32) { AutoIncrement = true, Primary = true },
                new SqlColumn("SellerAccount", MySqlDbType.VarChar, 128),
                new SqlColumn("SellerName", MySqlDbType.VarChar, 128),
                new SqlColumn("ItemID", MySqlDbType.Int32),
                new SqlColumn("ItemName", MySqlDbType.VarChar, 128),
                new SqlColumn("Stack", MySqlDbType.Int32),
                new SqlColumn("Prefix", MySqlDbType.Int32) { DefaultValue = "0" },
                new SqlColumn("Price", MySqlDbType.Int64),
                new SqlColumn("ListedAt", MySqlDbType.DateTime)
            );

            var logTable = new SqlTable("TEconomy_Log",
                new SqlColumn("ID", MySqlDbType.Int32) { AutoIncrement = true, Primary = true },
                new SqlColumn("Username", MySqlDbType.VarChar, 128),
                new SqlColumn("Action", MySqlDbType.VarChar, 32),
                new SqlColumn("Amount", MySqlDbType.Int64),
                new SqlColumn("Detail", MySqlDbType.VarChar, 255),
                new SqlColumn("Time", MySqlDbType.DateTime)
            );

            creator.EnsureTableStructure(economyTable);
            creator.EnsureTableStructure(marketTable);
            creator.EnsureTableStructure(logTable);
        }
    }
}
