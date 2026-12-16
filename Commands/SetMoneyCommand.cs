using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Rocket.API;
using Rocket.Core.Utils;
using Rocket.Unturned.Player;
using Steamworks;

namespace Uconomy.Commands
{
    public class SetMoneyCommand : IRocketCommand
    {
        public AllowedCaller AllowedCaller => AllowedCaller.Both;
        public string Name => "setmoney";
        public string Help => "Sets a player's wallet balance directly.";
        public string Syntax => "<player|steamId> <amount>";
        public List<string> Aliases => new List<string>();
        public List<string> Permissions => new List<string> { "uconomy.setmoney" };

        public void Execute(IRocketPlayer caller, string[] command)
        {
            UconomyPlugin plugin = UconomyPlugin.Instance;
            if (plugin?.Database == null)
            {
                return;
            }

            if (command.Length != 2)
            {
                plugin.SendRichMessage(caller, "setmoney_usage");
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

            if (!decimal.TryParse(command[1], NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out decimal amount) || amount < 0m)
            {
                plugin.SendRichMessage(caller, "setmoney_invalid_amount");
                return;
            }

            amount = decimal.Round(amount, 2);
            string currency = plugin.Configuration.Instance.CurrencyName;

            Task.Run(async () =>
            {
                try
                {
                    decimal newBalance = await plugin.Database.SetBalanceAsync(targetId, amount).ConfigureAwait(false);
                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        plugin.SendRichMessage(caller, "setmoney_updated", targetName, newBalance.ToString("N2"), currency);
                        UnturnedPlayer receiver = UnturnedPlayer.FromCSteamID(new CSteamID(targetId));
                        if (receiver?.Player != null && caller.Id != targetId.ToString())
                        {
                            plugin.SendRichMessage(receiver, "setmoney_target", newBalance.ToString("N2"), currency);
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
