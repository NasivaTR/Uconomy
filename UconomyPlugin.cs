using System;
using System.Threading.Tasks;
using Rocket.API;
using Rocket.API.Collections;
using Rocket.Core.Plugins;
using Rocket.Unturned;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using Uconomy.Services;
using UnityEngine;
using Logger = Rocket.Core.Logging.Logger;

namespace Uconomy
{
    public class UconomyPlugin : RocketPlugin<UconomyConfiguration>
    {
        public static UconomyPlugin Instance { get; private set; }
        public EconomyDatabaseService Database { get; private set; }
        public SalaryBatchService Salaries { get; private set; }
        public ExperienceSyncService ExperienceSync { get; private set; }
        public Color MessageColor { get; private set; }

        public event Action<ulong, decimal, decimal> OnBalanceChanged;
        public event Action<ulong, decimal> OnBalanceQueried;
        public event Action<ulong, ulong, decimal> OnPlayerTransfer;

        public override TranslationList DefaultTranslations => new TranslationList
        {
            { "wallet_self", "<color=#4ade80><b>[Uconomy]</b></color> <color=#e2e8f0>Your wallet balance is</color> <color=#facc15><b>{0} {1}</b></color><color=#e2e8f0>.</color>" },
            { "wallet_other", "<color=#38bdf8><b>[Uconomy]</b></color> <color=#facc15><b>{0}</b></color> <color=#e2e8f0>currently holds</color> <color=#4ade80><b>{1} {2}</b></color><color=#e2e8f0>.</color>" },
            { "wallet_no_permission", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>You do not have permission to inspect another player's wallet.</color>" },
            { "player_not_found", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>Player not found. Try an exact name or SteamID64.</color>" },
            { "sendmoney_usage", "<color=#facc15><b>[Uconomy]</b></color> <color=#e2e8f0>Usage:</color> <color=#38bdf8>/sendmoney &lt;player|steamId&gt; &lt;amount&gt;</color>" },
            { "sendmoney_self", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>You cannot transfer funds to yourself.</color>" },
            { "invalid_amount", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>Please enter a valid positive amount.</color>" },
            { "insufficient_funds", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>Insufficient balance for this transfer.</color>" },
            { "sendmoney_sent", "<color=#4ade80><b>[Uconomy]</b></color> <color=#e2e8f0>Sent</color> <color=#facc15><b>{0} {1}</b></color> <color=#e2e8f0>to</color> <color=#38bdf8><b>{2}</b></color><color=#e2e8f0>.</color>" },
            { "sendmoney_received", "<color=#4ade80><b>[Uconomy]</b></color> <color=#38bdf8><b>{0}</b></color> <color=#e2e8f0>sent you</color> <color=#facc15><b>{1} {2}</b></color><color=#e2e8f0>.</color>" },
            { "sendmoney_system", "<color=#4ade80><b>[Uconomy]</b></color> <color=#e2e8f0>You received</color> <color=#facc15><b>{0} {1}</b></color> <color=#e2e8f0>from the server.</color>" },
            { "setmoney_usage", "<color=#a855f7><b>[Uconomy Admin]</b></color> <color=#e2e8f0>Usage:</color> <color=#38bdf8>/setmoney &lt;player|steamId&gt; &lt;amount&gt;</color>" },
            { "setmoney_invalid_amount", "<color=#f87171><b>[Uconomy Admin]</b></color> <color=#e2e8f0>Balance must be 0 or greater.</color>" },
            { "setmoney_updated", "<color=#a855f7><b>[Uconomy Admin]</b></color> <color=#e2e8f0>Set</color> <color=#38bdf8><b>{0}</b></color><color=#e2e8f0>'s balance to</color> <color=#facc15><b>{1} {2}</b></color><color=#e2e8f0>.</color>" },
            { "setmoney_target", "<color=#a855f7><b>[Uconomy]</b></color> <color=#e2e8f0>Your wallet balance was set to</color> <color=#facc15><b>{0} {1}</b></color><color=#e2e8f0>.</color>" },
            { "salary_received", "<color=#4ade80><b>[Uconomy]</b></color> <color=#e2e8f0>Payday! Earned</color> <color=#facc15><b>{0} {1}</b></color> <color=#94a3b8>({2})</color><color=#e2e8f0>.</color>" },
            { "database_error", "<color=#f87171><b>[Uconomy]</b></color> <color=#e2e8f0>Economy database is temporarily unavailable.</color>" }
        };

        protected override void Load()
        {
            Instance = this;
            MessageColor = UnturnedChat.GetColorFromName(Configuration.Instance.MessageColor, Color.green);

            Database = new EconomyDatabaseService(this, Configuration.Instance);
            Task.Run(() => Database.InitializeSchemaAsync());

            Salaries = new SalaryBatchService(this);
            ExperienceSync = new ExperienceSyncService(this);

            if (Configuration.Instance.SyncExperience)
            {
                ExperienceSync.Attach();
                float syncInterval = Math.Max(1f, Configuration.Instance.ExperienceSyncIntervalSeconds);
                InvokeRepeating(nameof(RunExperienceSyncTick), syncInterval, syncInterval);
            }

            if (Configuration.Instance.EnableSalaries)
            {
                float salaryInterval = Math.Max(10f, Configuration.Instance.SalaryIntervalSeconds);
                InvokeRepeating(nameof(RunSalaryTick), salaryInterval, salaryInterval);
            }

            U.Events.OnPlayerConnected += OnPlayerConnected;
            U.Events.OnPlayerDisconnected += OnPlayerDisconnected;

            if (Configuration.Instance.DebugMode)
            {
                Logger.Log($"[Uconomy] v{Assembly.GetName().Version} loaded.", ConsoleColor.Green);
            }
        }

        protected override void Unload()
        {
            CancelInvoke(nameof(RunExperienceSyncTick));
            CancelInvoke(nameof(RunSalaryTick));

            U.Events.OnPlayerConnected -= OnPlayerConnected;
            U.Events.OnPlayerDisconnected -= OnPlayerDisconnected;

            ExperienceSync?.Detach();
            ExperienceSync = null;
            Salaries = null;

            Database?.Dispose();
            Database = null;

            OnBalanceChanged = null;
            OnBalanceQueried = null;
            OnPlayerTransfer = null;

            Instance = null;

            if (Configuration.Instance.DebugMode)
            {
                Logger.Log("[Uconomy] Unloaded.", ConsoleColor.Yellow);
            }
        }

        private void OnPlayerConnected(UnturnedPlayer player)
        {
            if (player == null || Database == null)
            {
                return;
            }

            ulong steamId = player.CSteamID.m_SteamID;
            Task.Run(async () =>
            {
                await Database.EnsureAccountAsync(steamId).ConfigureAwait(false);
                if (Configuration.Instance.SyncExperience)
                {
                    ExperienceSync?.SyncPlayerOnJoin(steamId);
                }
            });
        }

        private void OnPlayerDisconnected(UnturnedPlayer player)
        {
            if (player != null)
            {
                Database?.EvictCache(player.CSteamID.m_SteamID);
            }
        }

        private void RunSalaryTick() => Salaries?.ProcessSalaries();

        private void RunExperienceSyncTick() => ExperienceSync?.SyncAllOnlinePlayers();

        internal void RaiseBalanceChanged(ulong steamId, decimal delta, decimal newBalance) =>
            OnBalanceChanged?.Invoke(steamId, delta, newBalance);

        internal void RaiseBalanceQueried(ulong steamId, decimal balance) =>
            OnBalanceQueried?.Invoke(steamId, balance);

        internal void RaisePlayerTransfer(ulong senderId, ulong receiverId, decimal amount) =>
            OnPlayerTransfer?.Invoke(senderId, receiverId, amount);

        internal void LogDebug(string message)
        {
            if (Configuration.Instance.DebugMode)
            {
                Logger.Log($"[Uconomy Debug] {message}");
            }
        }

        internal void SendRichMessage(IRocketPlayer target, string translationKey, params object[] args)
        {
            if (target == null)
            {
                return;
            }

            string text = Translate(translationKey, args);
            if (target is ConsolePlayer)
            {
                Logger.Log(StripRichText(text));
                return;
            }

            if (target is UnturnedPlayer uPlayer && uPlayer.Player != null)
            {
                string icon = string.IsNullOrWhiteSpace(Configuration.Instance.ChatIconUrl)
                    ? null
                    : Configuration.Instance.ChatIconUrl.Trim();
                ChatManager.serverSendMessage(text, MessageColor, null, uPlayer.SteamPlayer(), EChatMode.SAY, icon, true);
            }
        }

        private static string StripRichText(string input)
        {
            return System.Text.RegularExpressions.Regex.Replace(input, "<.*?>", string.Empty);
        }
    }
}
