using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Rocket.API.Serialisation;
using Rocket.Core;
using Rocket.Core.Utils;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Uconomy.Models;
using Logger = Rocket.Core.Logging.Logger;

namespace Uconomy.Services
{
    public sealed class SalaryBatchService
    {
        private readonly UconomyPlugin _plugin;
        private bool _isRunning;

        public SalaryBatchService(UconomyPlugin plugin)
        {
            _plugin = plugin;
        }

        public void ProcessSalaries()
        {
            if (_isRunning || _plugin.Database == null || !_plugin.Configuration.Instance.EnableSalaries)
            {
                return;
            }

            List<SalaryTier> tiers = _plugin.Configuration.Instance.SalaryTiers;
            if (tiers == null || tiers.Count == 0)
            {
                return;
            }

            var orderedTiers = tiers
                .Where(t => t != null && !string.IsNullOrWhiteSpace(t.GroupId) && t.Amount > 0m)
                .OrderByDescending(t => t.Amount)
                .ToList();

            if (orderedTiers.Count == 0)
            {
                return;
            }

            var payouts = new List<KeyValuePair<ulong, decimal>>();
            var notifications = new List<(UnturnedPlayer Player, decimal Amount, string GroupName)>();

            foreach (SteamPlayer steamPlayer in Provider.clients)
            {
                if (steamPlayer?.player == null)
                {
                    continue;
                }

                UnturnedPlayer uPlayer = UnturnedPlayer.FromSteamPlayer(steamPlayer);
                List<RocketPermissionsGroup> groups = R.Permissions.GetGroups(uPlayer, true);
                if (groups == null || groups.Count == 0)
                {
                    continue;
                }

                foreach (SalaryTier tier in orderedTiers)
                {
                    RocketPermissionsGroup match = groups.FirstOrDefault(g =>
                        string.Equals(g.Id, tier.GroupId, StringComparison.OrdinalIgnoreCase));

                    if (match != null)
                    {
                        payouts.Add(new KeyValuePair<ulong, decimal>(uPlayer.CSteamID.m_SteamID, tier.Amount));
                        notifications.Add((uPlayer, tier.Amount, match.DisplayName));
                        break;
                    }
                }
            }

            if (payouts.Count == 0)
            {
                return;
            }

            _isRunning = true;
            Task.Run(async () =>
            {
                try
                {
                    await _plugin.Database.BatchAddBalanceAsync(payouts).ConfigureAwait(false);
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        string currency = _plugin.Configuration.Instance.CurrencyName;
                        foreach ((UnturnedPlayer player, decimal amount, string groupName) in notifications)
                        {
                            if (player?.Player != null)
                            {
                                _plugin.SendRichMessage(player, "salary_received", amount.ToString("N2"), currency, groupName);
                            }
                        }
                    });
                }
                catch (Exception ex)
                {
                    Logger.LogError($"[Uconomy] Batch salary payout failed: {ex.Message}");
                }
                finally
                {
                    _isRunning = false;
                }
            });
        }
    }
}
