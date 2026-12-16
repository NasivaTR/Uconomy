using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Rocket.API;
using Rocket.Core.Utils;
using Rocket.Unturned.Player;
using Steamworks;
using Logger = Rocket.Core.Logging.Logger;

namespace Uconomy.Commands
{
    public class SendMoneyCommand : IRocketCommand
    {
        public AllowedCaller AllowedCaller => AllowedCaller.Both;
        public string Name => "sendmoney";
        public string Help => "Transfers money from your wallet to another player.";
        public string Syntax => "<player|steamId> <amount>";
        public List<string> Aliases => new List<string>();
        public List<string> Permissions => new List<string> { "uconomy.sendmoney" };

        public void Execute(IRocketPlayer caller, string[] command)
        {
            UconomyPlugin plugin = UconomyPlugin.Instance;
            if (plugin?.Database == null)
            {
                return;
            }

            if (command.Length != 2)
            {
                plugin.SendRichMessage(caller, "sendmoney_usage");
                return;
            }

            ulong targetId;
            string targetName;
            UnturnedPlayer onlineTarget = UnturnedPlayer.FromName(command[0]);

            if (onlineTarget != null)
            {
                targetId = onlineTarget.CSteamID.m_SteamID;
                targetName = onlineTarget.CharacterName;
            }
            else if (command[0].Length == 17 && ulong.TryParse(command[0], out ulong parsedId))
            {
                targetId = parsedId;
                targetName = parsedId.ToString();
            }
            else
            {
                plugin.SendRichMessage(caller, "player_not_found");
                return;
            }

            if (caller is not ConsolePlayer && caller.Id == targetId.ToString())
            {
                plugin.SendRichMessage(caller, "sendmoney_self");
                return;
            }

            if (!decimal.TryParse(command[1], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out decimal amount) || decimal.Round(amount, 2) <= 0m)
            {
                plugin.SendRichMessage(caller, "invalid_amount");
                return;
            }

            amount = decimal.Round(amount, 2);
            string currency = plugin.Configuration.Instance.CurrencyName;

            if (caller is ConsolePlayer)
            {
                Task.Run(async () =>
                {
                    try
                    {
                        await plugin.Database.AddBalanceAsync(targetId, amount).ConfigureAwait(false);
                        TaskDispatcher.QueueOnMainThread(() =>
                        {
                            Logger.Log($"[Uconomy] Console granted {amount:N2} {currency} to {targetName}.");
                            UnturnedPlayer receiver = UnturnedPlayer.FromCSteamID(new CSteamID(targetId));
                            if (receiver?.Player != null)
                            {
                                plugin.SendRichMessage(receiver, "sendmoney_system", amount.ToString("N2"), currency);
                            }
                        });
                    }
                    catch
                    {
                        TaskDispatcher.QueueOnMainThread(() => plugin.SendRichMessage(caller, "database_error"));
                    }
                });
                return;
            }

            if (!ulong.TryParse(caller.Id, out ulong senderId))
            {
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    (bool success, decimal senderNew, decimal receiverNew) = await plugin.Database.TryTransferAsync(senderId, targetId, amount).ConfigureAwait(false);
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        if (!success)
                        {
                            plugin.SendRichMessage(caller, "insufficient_funds");
                            return;
                        }

                        if (plugin.Configuration.Instance.SyncExperience)
                        {
                            if (caller is UnturnedPlayer senderPlayer && senderPlayer.Player != null)
                            {
                                plugin.ExperienceSync?.SetPlayerExperienceSilently(
                                    senderPlayer.Player,
                                    Services.ExperienceSyncService.ClampExperience(senderNew));
                            }
                        }

                        plugin.SendRichMessage(caller, "sendmoney_sent", amount.ToString("N2"), currency, targetName);
                        UnturnedPlayer receiver = UnturnedPlayer.FromCSteamID(new CSteamID(targetId));
                        if (receiver?.Player != null)
                        {
                            if (plugin.Configuration.Instance.SyncExperience)
                            {
                                plugin.ExperienceSync?.SetPlayerExperienceSilently(
                                    receiver.Player,
                                    Services.ExperienceSyncService.ClampExperience(receiverNew));
                            }
                            plugin.SendRichMessage(receiver, "sendmoney_received", caller.DisplayName, amount.ToString("N2"), currency);
                        }
                    });
                }
                catch
                {
                    TaskDispatcher.QueueOnMainThread(() => plugin.SendRichMessage(caller, "database_error"));
                }
            });
        }
    }
}
