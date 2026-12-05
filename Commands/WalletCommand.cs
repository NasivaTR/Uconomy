using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Rocket.API;
using Rocket.Core.Utils;
using Rocket.Unturned.Player;

namespace Uconomy.Commands
{
    public class WalletCommand : IRocketCommand
    {
        public AllowedCaller AllowedCaller => AllowedCaller.Both;
        public string Name => "wallet";
        public string Help => "Displays your wallet balance or another player's balance.";
        public string Syntax => "[player|steamId]";
        public List<string> Aliases => new List<string>();
        public List<string> Permissions => new List<string> { "uconomy.wallet" };

        public void Execute(IRocketPlayer caller, string[] command)
        {
            UconomyPlugin plugin = UconomyPlugin.Instance;
            if (plugin?.Database == null)
            {
                return;
            }

            ulong targetId;
            string displayName;

            if (command.Length == 0)
            {
                if (caller is ConsolePlayer || !ulong.TryParse(caller.Id, out targetId))
                {
                    plugin.SendRichMessage(caller, "player_not_found");
                    return;
                }

                displayName = caller.DisplayName;
            }
            else
            {
                if (caller is not ConsolePlayer && !caller.HasPermission("uconomy.wallet.other"))
                {
                    plugin.SendRichMessage(caller, "wallet_no_permission");
                    return;
                }

                if (command[0].Length == 17 && ulong.TryParse(command[0], out ulong parsedId))
                {
                    targetId = parsedId;
                    UnturnedPlayer online = UnturnedPlayer.FromCSteamID(new Steamworks.CSteamID(parsedId));
                    displayName = online?.CharacterName ?? parsedId.ToString();
                }
                else
                {
                    UnturnedPlayer target = UnturnedPlayer.FromName(command[0]);
                    if (target == null)
                    {
                        plugin.SendRichMessage(caller, "player_not_found");
                        return;
                    }

                    targetId = target.CSteamID.m_SteamID;
                    displayName = target.CharacterName;
                }
            }

            bool isSelf = caller.Id == targetId.ToString();
            Task.Run(async () =>
            {
                try
                {
                    decimal balance = await plugin.Database.GetBalanceAsync(targetId).ConfigureAwait(false);
                    string currency = plugin.Configuration.Instance.CurrencyName;
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        if (isSelf)
                        {
                            plugin.SendRichMessage(caller, "wallet_self", balance.ToString("N2"), currency);
                        }
                        else
                        {
                            plugin.SendRichMessage(caller, "wallet_other", displayName, balance.ToString("N2"), currency);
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
