using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Rocket.Core.Utils;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using Logger = Rocket.Core.Logging.Logger;

namespace Uconomy.Services
{
    public sealed class ExperienceSyncService
    {
        private readonly UconomyPlugin _plugin;
        private bool _attached;
        private bool _isSyncing;

        public ExperienceSyncService(UconomyPlugin plugin)
        {
            _plugin = plugin;
        }

        public void Attach()
        {
            if (_attached)
            {
                return;
            }

            _attached = true;
            if (Provider.modeConfigData?.Players != null)
            {
                Provider.modeConfigData.Players.Lose_Experience_PvP = 1f;
                Provider.modeConfigData.Players.Lose_Experience_PvE = 1f;
            }
            PlayerSkills.OnExperienceChanged_Global += OnExperienceChanged;
        }

        public void Detach()
        {
            if (!_attached)
            {
                return;
            }

            _attached = false;
            PlayerSkills.OnExperienceChanged_Global -= OnExperienceChanged;
        }

        public void SyncPlayerOnJoin(ulong steamId)
        {
            if (!_attached || _plugin.Database == null)
            {
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    decimal balance = await _plugin.Database.GetBalanceAsync(steamId).ConfigureAwait(false);
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        Player target = PlayerTool.getPlayer(new CSteamID(steamId));
                        if (target != null)
                        {
                            SetPlayerExperienceSilently(target, ClampExperience(balance));
                        }
                    });
                }
                catch (Exception ex)
                {
                    _plugin.LogDebug($"Experience join sync failed for {steamId}: {ex.Message}");
                }
            });
        }

        public void SyncAllOnlinePlayers()
        {
            if (!_attached || _isSyncing || _plugin.Database == null)
            {
                return;
            }

            var steamIds = new List<ulong>();
            foreach (SteamPlayer client in Provider.clients)
            {
                if (client?.playerID is not null) // SteamPlayerID.operator== throws on null
                {
                    steamIds.Add(client.playerID.steamID.m_SteamID);
                }
            }

            if (steamIds.Count == 0)
            {
                return;
            }

            _isSyncing = true;
            Task.Run(async () =>
            {
                try
                {
                    Dictionary<ulong, decimal> balances = await _plugin.Database.GetBalancesBatchAsync(steamIds).ConfigureAwait(false);
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        PlayerSkills.OnExperienceChanged_Global -= OnExperienceChanged;
                        try
                        {
                            foreach (KeyValuePair<ulong, decimal> pair in balances)
                            {
                                Player target = PlayerTool.getPlayer(new CSteamID(pair.Key));
                                if (target?.skills == null)
                                {
                                    continue;
                                }

                                uint expected = ClampExperience(pair.Value);
                                if (target.skills.experience != expected)
                                {
                                    target.skills.ServerSetExperience(expected);
                                }
                            }
                        }
                        finally
                        {
                            if (_attached)
                            {
                                PlayerSkills.OnExperienceChanged_Global += OnExperienceChanged;
                            }
                            _isSyncing = false;
                        }
                    });
                }
                catch (Exception ex)
                {
                    _isSyncing = false;
                    _plugin.LogDebug($"Batch experience sync failed: {ex.Message}");
                }
            });
        }

        public void SetPlayerExperienceSilently(Player player, uint experience)
        {
            if (player?.skills == null)
            {
                return;
            }

            PlayerSkills.OnExperienceChanged_Global -= OnExperienceChanged;
            try
            {
                player.skills.ServerSetExperience(experience);
            }
            finally
            {
                if (_attached)
                {
                    PlayerSkills.OnExperienceChanged_Global += OnExperienceChanged;
                }
            }
        }

        private void OnExperienceChanged(PlayerSkills skills, uint previousExperience)
        {
            try
            {
                if (skills?.player?.channel?.owner?.playerID is null || _plugin.Database == null)
                {
                    return;
                }

                long delta = (long)skills.experience - previousExperience;
                if (delta == 0)
                {
                    return;
                }

                ulong steamId = skills.player.channel.owner.playerID.steamID.m_SteamID;
                Task.Run(async () =>
                {
                    try
                    {
                        await _plugin.Database.AddBalanceAsync(steamId, delta).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        _plugin.LogDebug($"OnExperienceChanged DB update failed: {ex.Message}");
                    }
                });
            }
            catch (Exception ex)
            {
                Logger.LogError($"[Uconomy] OnExperienceChanged error: {ex.Message}");
            }
        }

        public static uint ClampExperience(decimal balance)
        {
            if (balance <= 0m)
            {
                return 0u;
            }

            if (balance >= uint.MaxValue)
            {
                return uint.MaxValue;
            }

            return (uint)balance;
        }
    }
}
