using System.Collections.Generic;
using System.Xml.Serialization;
using Rocket.API;
using Uconomy.Models;

namespace Uconomy
{
    public class UconomyConfiguration : IRocketPluginConfiguration
    {
        public bool DebugMode { get; set; } = false;

        public string DatabaseHost { get; set; } = "localhost";
        public uint DatabasePort { get; set; } = 3306;
        public string DatabaseName { get; set; } = "unturned";
        public string DatabaseUsername { get; set; } = "unturned";
        public string DatabasePassword { get; set; } = "password";
        public string DatabaseTable { get; set; } = "economy_accounts";
        public uint MaxPoolSize { get; set; } = 20;
        public uint ConnectionTimeoutSeconds { get; set; } = 5;

        public decimal InitialBalance { get; set; } = 100m;
        public string CurrencyName { get; set; } = "Credits";
        public string CurrencySymbol { get; set; } = "$";

        public bool SyncExperience { get; set; } = false;
        public float ExperienceSyncIntervalSeconds { get; set; } = 10f;

        public bool EnableSalaries { get; set; } = false;
        public float SalaryIntervalSeconds { get; set; } = 900f;

        [XmlArrayItem("Tier")]
        public List<SalaryTier> SalaryTiers { get; set; }

        public string MessageColor { get; set; } = "#4ade80";
        public string ChatIconUrl { get; set; } = "https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/72x72/1fa99.png";

        public void LoadDefaults()
        {
            DebugMode = false;

            DatabaseHost = "localhost";
            DatabasePort = 3306;
            DatabaseName = "unturned";
            DatabaseUsername = "unturned";
            DatabasePassword = "password";
            DatabaseTable = "economy_accounts";
            MaxPoolSize = 20;
            ConnectionTimeoutSeconds = 5;

            InitialBalance = 100m;
            CurrencyName = "Credits";
            CurrencySymbol = "$";

            SyncExperience = false;
            ExperienceSyncIntervalSeconds = 10f;

            EnableSalaries = false;
            SalaryIntervalSeconds = 900f;
            SalaryTiers = new List<SalaryTier>
            {
                new SalaryTier("default", 15m),
                new SalaryTier("vip", 40m),
                new SalaryTier("moderator", 60m)
            };

            MessageColor = "#4ade80";
            ChatIconUrl = "https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/72x72/1fa99.png";
        }
    }
}
