using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MySqlConnector;
using Rocket.Core.Utils;
using Logger = Rocket.Core.Logging.Logger;

namespace Uconomy.Services
{
    public sealed class EconomyDatabaseService : IDisposable
    {
        private static readonly Regex SafeIdentifierRegex = new Regex("^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        private readonly UconomyPlugin _plugin;
        private readonly string _connectionString;
        private readonly string _tableName;
        private readonly ConcurrentDictionary<ulong, decimal> _cache = new ConcurrentDictionary<ulong, decimal>();
        private readonly CancellationTokenSource _shutdownCts = new CancellationTokenSource();

        public bool IsSchemaReady { get; private set; }

        public EconomyDatabaseService(UconomyPlugin plugin, UconomyConfiguration config)
        {
            _plugin = plugin;
            _tableName = !string.IsNullOrWhiteSpace(config.DatabaseTable) && SafeIdentifierRegex.IsMatch(config.DatabaseTable.Trim())
                ? config.DatabaseTable.Trim()
                : "economy_accounts";

            var builder = new MySqlConnectionStringBuilder
            {
                Server = config.DatabaseHost,
                Port = config.DatabasePort == 0 ? 3306u : config.DatabasePort,
                Database = config.DatabaseName,
                UserID = config.DatabaseUsername,
                Password = config.DatabasePassword,
                Pooling = true,
                MinimumPoolSize = 1,
                MaximumPoolSize = config.MaxPoolSize == 0 ? 20u : config.MaxPoolSize,
                ConnectionTimeout = config.ConnectionTimeoutSeconds == 0 ? 5u : config.ConnectionTimeoutSeconds,
                DefaultCommandTimeout = 10
            };

            _connectionString = builder.ConnectionString;
        }

        public async Task InitializeSchemaAsync()
        {
            string sql = $@"
                CREATE TABLE IF NOT EXISTS `{_tableName}` (
                    `steam_id` BIGINT UNSIGNED NOT NULL,
                    `balance` DECIMAL(15,2) NOT NULL DEFAULT 0.00,
                    `updated_at` TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP ON UPDATE CURRENT_TIMESTAMP,
                    PRIMARY KEY (`steam_id`)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;";

            CancellationToken token = _shutdownCts.Token;
            bool logged = false;
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var conn = new MySqlConnection(_connectionString);
                    await conn.OpenAsync(token).ConfigureAwait(false);
                    using var cmd = new MySqlCommand(sql, conn);
                    await cmd.ExecuteNonQueryAsync(token).ConfigureAwait(false);
                    IsSchemaReady = true;
                    return;
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    if (!logged)
                    {
                        logged = true;
                        Logger.LogError($"[Uconomy] MySQL initialization failed, retrying every 10 seconds: {ex.Message}");
                    }
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
            }
        }

        public async Task EnsureAccountAsync(ulong steamId)
        {
            if (steamId == 0)
            {
                return;
            }

            try
            {
                string sql = $@"
                    INSERT IGNORE INTO `{_tableName}` (`steam_id`, `balance`)
                    VALUES (@steamId, @initialBalance);
                    SELECT `balance` FROM `{_tableName}` WHERE `steam_id` = @steamId;";

                using var conn = new MySqlConnection(_connectionString);
                await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
                using var cmd = new MySqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@steamId", steamId);
                cmd.Parameters.AddWithValue("@initialBalance", _plugin.Configuration.Instance.InitialBalance);

                object result = await cmd.ExecuteScalarAsync(_shutdownCts.Token).ConfigureAwait(false);
                if (result != null && result != DBNull.Value)
                {
                    _cache[steamId] = Convert.ToDecimal(result);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                _plugin.LogDebug($"EnsureAccountAsync error for {steamId}: {ex.Message}");
            }
        }

        public bool TryGetCachedBalance(ulong steamId, out decimal balance) => _cache.TryGetValue(steamId, out balance);

        public async Task<decimal> GetBalanceAsync(ulong steamId)
        {
            if (steamId == 0)
            {
                return 0m;
            }

            string sql = $"SELECT `balance` FROM `{_tableName}` WHERE `steam_id` = @steamId;";
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@steamId", steamId);

            object result = await cmd.ExecuteScalarAsync(_shutdownCts.Token).ConfigureAwait(false);
            decimal balance;
            if (result == null || result == DBNull.Value)
            {
                await EnsureAccountAsync(steamId).ConfigureAwait(false);
                balance = _cache.TryGetValue(steamId, out decimal cached)
                    ? cached
                    : _plugin.Configuration.Instance.InitialBalance;
            }
            else
            {
                balance = Convert.ToDecimal(result);
                _cache[steamId] = balance;
            }

            TaskDispatcher.QueueOnMainThread(() => _plugin.RaiseBalanceQueried(steamId, balance));
            return balance;
        }

        public async Task<decimal> AddBalanceAsync(ulong steamId, decimal delta)
        {
            if (steamId == 0)
            {
                return 0m;
            }

            string sql = $@"
                INSERT INTO `{_tableName}` (`steam_id`, `balance`)
                VALUES (@steamId, GREATEST(0, @initialBalance + @delta))
                ON DUPLICATE KEY UPDATE `balance` = GREATEST(0, `balance` + @delta);
                SELECT `balance` FROM `{_tableName}` WHERE `steam_id` = @steamId;";

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@steamId", steamId);
            cmd.Parameters.AddWithValue("@initialBalance", _plugin.Configuration.Instance.InitialBalance);
            cmd.Parameters.AddWithValue("@delta", delta);

            object result = await cmd.ExecuteScalarAsync(_shutdownCts.Token).ConfigureAwait(false);
            decimal newBalance = result != null && result != DBNull.Value ? Convert.ToDecimal(result) : 0m;
            _cache[steamId] = newBalance;

            TaskDispatcher.QueueOnMainThread(() => _plugin.RaiseBalanceChanged(steamId, delta, newBalance));
            return newBalance;
        }

        public async Task<(bool Success, decimal NewBalance)> TryWithdrawAsync(ulong steamId, decimal amount)
        {
            if (steamId == 0 || amount < 0m)
            {
                return (false, 0m);
            }

            if (amount == 0m)
            {
                decimal current = await GetBalanceAsync(steamId).ConfigureAwait(false);
                return (true, current);
            }

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);

            if (!_cache.ContainsKey(steamId))
            {
                string ensureSql = $"INSERT IGNORE INTO `{_tableName}` (`steam_id`, `balance`) VALUES (@steamId, @initialBalance);";
                using var ensureCmd = new MySqlCommand(ensureSql, conn);
                ensureCmd.Parameters.AddWithValue("@steamId", steamId);
                ensureCmd.Parameters.AddWithValue("@initialBalance", _plugin.Configuration.Instance.InitialBalance);
                await ensureCmd.ExecuteNonQueryAsync(_shutdownCts.Token).ConfigureAwait(false);
            }

            string sql = $@"
                UPDATE `{_tableName}`
                SET `balance` = `balance` - @amount
                WHERE `steam_id` = @steamId AND `balance` >= @amount;
                SELECT ROW_COUNT(), `balance` FROM `{_tableName}` WHERE `steam_id` = @steamId;";

            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@steamId", steamId);
            cmd.Parameters.AddWithValue("@amount", amount);

            int affected = 0;
            decimal updated = 0m;
            using (var reader = await cmd.ExecuteReaderAsync(_shutdownCts.Token).ConfigureAwait(false))
            {
                if (await reader.ReadAsync(_shutdownCts.Token).ConfigureAwait(false))
                {
                    affected = reader.GetInt32(0);
                    updated = reader.GetDecimal(1);
                }
            }

            _cache[steamId] = updated;
            if (affected == 0)
            {
                return (false, updated);
            }

            TaskDispatcher.QueueOnMainThread(() => _plugin.RaiseBalanceChanged(steamId, -amount, updated));
            return (true, updated);
        }

        public async Task<decimal> SetBalanceAsync(ulong steamId, decimal balance)
        {
            if (steamId == 0)
            {
                return 0m;
            }

            decimal clamped = Math.Max(0m, balance);
            _cache.TryGetValue(steamId, out decimal previous);

            string sql = $@"
                INSERT INTO `{_tableName}` (`steam_id`, `balance`)
                VALUES (@steamId, @balance)
                ON DUPLICATE KEY UPDATE `balance` = @balance;";

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@steamId", steamId);
            cmd.Parameters.AddWithValue("@balance", clamped);
            await cmd.ExecuteNonQueryAsync(_shutdownCts.Token).ConfigureAwait(false);

            _cache[steamId] = clamped;
            TaskDispatcher.QueueOnMainThread(() => _plugin.RaiseBalanceChanged(steamId, clamped - previous, clamped));
            return clamped;
        }

        public async Task<(bool Success, decimal SenderBalance, decimal ReceiverBalance)> TryTransferAsync(ulong senderId, ulong receiverId, decimal amount)
        {
            if (senderId == 0 || receiverId == 0 || senderId == receiverId || amount <= 0m)
            {
                return (false, 0m, 0m);
            }

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var tx = await conn.BeginTransactionAsync(_shutdownCts.Token).ConfigureAwait(false);

            try
            {
                string deductSql = $@"
                    UPDATE `{_tableName}`
                    SET `balance` = `balance` - @amount
                    WHERE `steam_id` = @senderId AND `balance` >= @amount;";

                using (var deductCmd = new MySqlCommand(deductSql, conn, tx))
                {
                    deductCmd.Parameters.AddWithValue("@senderId", senderId);
                    deductCmd.Parameters.AddWithValue("@amount", amount);
                    int rows = await deductCmd.ExecuteNonQueryAsync(_shutdownCts.Token).ConfigureAwait(false);
                    if (rows == 0)
                    {
                        await tx.RollbackAsync(_shutdownCts.Token).ConfigureAwait(false);
                        decimal current = await GetBalanceInternalAsync(conn, senderId).ConfigureAwait(false);
                        _cache[senderId] = current;
                        return (false, current, 0m);
                    }
                }

                string creditSql = $@"
                    INSERT INTO `{_tableName}` (`steam_id`, `balance`)
                    VALUES (@receiverId, @initialBalance + @amount)
                    ON DUPLICATE KEY UPDATE `balance` = `balance` + @amount;";

                using (var creditCmd = new MySqlCommand(creditSql, conn, tx))
                {
                    creditCmd.Parameters.AddWithValue("@receiverId", receiverId);
                    creditCmd.Parameters.AddWithValue("@initialBalance", _plugin.Configuration.Instance.InitialBalance);
                    creditCmd.Parameters.AddWithValue("@amount", amount);
                    await creditCmd.ExecuteNonQueryAsync(_shutdownCts.Token).ConfigureAwait(false);
                }

                decimal senderBal = await GetBalanceInternalAsync(conn, senderId, tx).ConfigureAwait(false);
                decimal receiverBal = await GetBalanceInternalAsync(conn, receiverId, tx).ConfigureAwait(false);

                await tx.CommitAsync(_shutdownCts.Token).ConfigureAwait(false);

                _cache[senderId] = senderBal;
                _cache[receiverId] = receiverBal;

                TaskDispatcher.QueueOnMainThread(() =>
                {
                    _plugin.RaiseBalanceChanged(senderId, -amount, senderBal);
                    _plugin.RaiseBalanceChanged(receiverId, amount, receiverBal);
                    _plugin.RaisePlayerTransfer(senderId, receiverId, amount);
                });

                return (true, senderBal, receiverBal);
            }
            catch
            {
                try
                {
                    await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                }
                throw;
            }
        }

        public async Task<Dictionary<ulong, decimal>> GetBalancesBatchAsync(IReadOnlyList<ulong> steamIds)
        {
            var result = new Dictionary<ulong, decimal>();
            if (steamIds == null || steamIds.Count == 0)
            {
                return result;
            }

            var paramNames = new string[steamIds.Count];
            for (int i = 0; i < steamIds.Count; i++)
            {
                paramNames[i] = $"@p{i}";
            }

            string sql = $"SELECT `steam_id`, `balance` FROM `{_tableName}` WHERE `steam_id` IN ({string.Join(",", paramNames)});";
            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var cmd = new MySqlCommand(sql, conn);
            for (int i = 0; i < steamIds.Count; i++)
            {
                cmd.Parameters.AddWithValue(paramNames[i], steamIds[i]);
            }

            using var reader = await cmd.ExecuteReaderAsync(_shutdownCts.Token).ConfigureAwait(false);
            while (await reader.ReadAsync(_shutdownCts.Token).ConfigureAwait(false))
            {
                ulong id = reader.GetUInt64(0);
                decimal bal = reader.GetDecimal(1);
                result[id] = bal;
                _cache[id] = bal;
            }

            return result;
        }

        public async Task BatchAddBalanceAsync(IReadOnlyList<KeyValuePair<ulong, decimal>> payouts)
        {
            if (payouts == null || payouts.Count == 0)
            {
                return;
            }

            using var conn = new MySqlConnection(_connectionString);
            await conn.OpenAsync(_shutdownCts.Token).ConfigureAwait(false);
            using var tx = await conn.BeginTransactionAsync(_shutdownCts.Token).ConfigureAwait(false);

            try
            {
                string sql = $@"
                    INSERT INTO `{_tableName}` (`steam_id`, `balance`)
                    VALUES (@steamId, GREATEST(0, @initialBalance + @delta))
                    ON DUPLICATE KEY UPDATE `balance` = GREATEST(0, `balance` + @delta);";

                using var cmd = new MySqlCommand(sql, conn, tx);
                var pSteamId = cmd.Parameters.Add("@steamId", MySqlDbType.UInt64);
                var pInitial = cmd.Parameters.Add("@initialBalance", MySqlDbType.Decimal);
                var pDelta = cmd.Parameters.Add("@delta", MySqlDbType.Decimal);
                pInitial.Value = _plugin.Configuration.Instance.InitialBalance;

                foreach (KeyValuePair<ulong, decimal> entry in payouts)
                {
                    pSteamId.Value = entry.Key;
                    pDelta.Value = entry.Value;
                    await cmd.ExecuteNonQueryAsync(_shutdownCts.Token).ConfigureAwait(false);
                }

                await tx.CommitAsync(_shutdownCts.Token).ConfigureAwait(false);

                Dictionary<ulong, decimal> refreshed = await GetBalancesBatchAsync(payouts.Select(p => p.Key).ToList()).ConfigureAwait(false);
                TaskDispatcher.QueueOnMainThread(() =>
                {
                    foreach (KeyValuePair<ulong, decimal> entry in payouts)
                    {
                        decimal bal = refreshed.TryGetValue(entry.Key, out decimal v) ? v : 0m;
                        _plugin.RaiseBalanceChanged(entry.Key, entry.Value, bal);
                    }
                });
            }
            catch
            {
                try
                {
                    await tx.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch
                {
                }
                throw;
            }
        }

        public decimal GetBalance(string steamId) =>
            ulong.TryParse(steamId, out ulong id) ? GetBalanceAsync(id).GetAwaiter().GetResult() : 0m;

        public decimal IncreaseBalance(string steamId, decimal amount) =>
            ulong.TryParse(steamId, out ulong id) ? AddBalanceAsync(id, amount).GetAwaiter().GetResult() : 0m;

        public bool TryWithdraw(string steamId, decimal amount) =>
            ulong.TryParse(steamId, out ulong id) && TryWithdrawAsync(id, amount).GetAwaiter().GetResult().Success;

        public void EvictCache(ulong steamId) => _cache.TryRemove(steamId, out _);

        private async Task<decimal> GetBalanceInternalAsync(MySqlConnection conn, ulong steamId, MySqlTransaction tx = null)
        {
            string sql = $"SELECT `balance` FROM `{_tableName}` WHERE `steam_id` = @steamId;";
            using var cmd = new MySqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("@steamId", steamId);
            object res = await cmd.ExecuteScalarAsync().ConfigureAwait(false);
            return res != null && res != DBNull.Value ? Convert.ToDecimal(res) : 0m;
        }

        public void Dispose()
        {
            _shutdownCts.Cancel();
            _shutdownCts.Dispose();
            _cache.Clear();
        }
    }
}
