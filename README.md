# 💰 Uconomy

**Fast MySQL economy with cached balances, safe transfers and role salaries.**

![RocketMod](https://img.shields.io/badge/RocketMod-LDM-2563eb?style=for-the-badge) [![Release](https://img.shields.io/github/v/release/NasivaTR/Uconomy?style=for-the-badge&color=16a34a)](https://github.com/NasivaTR/Uconomy/releases/latest) [![License](https://img.shields.io/badge/License-MIT-64748b?style=for-the-badge)](https://github.com/NasivaTR/Uconomy/blob/main/LICENSE)

[**⬇️ Download**](https://github.com/NasivaTR/Uconomy/releases/latest) · [OpenMod version](https://github.com/NasivaTR/Uconomy.OpenMod)

## ✨ Features

- Pooled async MySQL with an in-memory balance cache.
- Atomic transfers that can never go negative.
- Batched salaries by role and optional experience sync.

## ⚡ Setup

1. Download the zip from [Releases](https://github.com/NasivaTR/Uconomy/releases/latest).
2. Copy `Uconomy.dll` to `U3DS/Servers/<Server>/Rocket/Plugins/`. Copy the `Libraries/` folder into `Rocket/Libraries/`.
3. Restart the server, edit the files in `Plugins/Uconomy/`, then run `/rocket reload Uconomy`.

## 🎮 Commands

| Command | Permission | What it does |
| --- | --- | --- |
| `/wallet [player\|steamId]` | `uconomy.wallet` | Shows a balance. |
| `/sendmoney <player\|steamId> <amount>` | `uconomy.sendmoney` | Sends money. |
| `/setmoney <player\|steamId> <amount>` | `uconomy.setmoney` | Sets a balance. |
| *(permission)* | `uconomy.wallet.other` | Checks other players' balances. |

Permission example:

```xml
<!-- Players -->
<Permission Cooldown="0">uconomy.wallet</Permission>
<Permission Cooldown="0">uconomy.sendmoney</Permission>

<!-- Staff only -->
<Permission Cooldown="0">uconomy.setmoney</Permission>
```

## ⚙️ Configuration

`Uconomy.configuration.xml`

```xml
<?xml version="1.0" encoding="utf-8"?>
<UconomyConfiguration>
  <!-- Print startup and database logs -->
  <DebugMode>false</DebugMode>
  <!-- MySQL server -->
  <DatabaseHost>localhost</DatabaseHost>
  <!-- MySQL port -->
  <DatabasePort>3306</DatabasePort>
  <!-- Database -->
  <DatabaseName>unturned</DatabaseName>
  <!-- User -->
  <DatabaseUsername>unturned</DatabaseUsername>
  <!-- Change this -->
  <DatabasePassword>password</DatabasePassword>
  <!-- Table name -->
  <DatabaseTable>economy_accounts</DatabaseTable>
  <!-- Pooled connections -->
  <MaxPoolSize>20</MaxPoolSize>
  <!-- Connection timeout -->
  <ConnectionTimeoutSeconds>5</ConnectionTimeoutSeconds>
  <!-- Starting balance -->
  <InitialBalance>100</InitialBalance>
  <!-- Currency name -->
  <CurrencyName>Credits</CurrencyName>
  <!-- Currency symbol -->
  <CurrencySymbol>$</CurrencySymbol>
  <!-- Mirror experience as money -->
  <SyncExperience>false</SyncExperience>
  <!-- Sync interval -->
  <ExperienceSyncIntervalSeconds>10</ExperienceSyncIntervalSeconds>
  <!-- Pay salaries -->
  <EnableSalaries>false</EnableSalaries>
  <!-- Pay interval -->
  <SalaryIntervalSeconds>900</SalaryIntervalSeconds>
  <!-- Highest matching role wins -->
  <SalaryTiers>
    <Tier>
      <GroupId>default</GroupId>
      <Amount>15</Amount>
    </Tier>
    <Tier>
      <GroupId>vip</GroupId>
      <Amount>40</Amount>
    </Tier>
    <Tier>
      <GroupId>moderator</GroupId>
      <Amount>60</Amount>
    </Tier>
  </SalaryTiers>
  <!-- Fallback chat colour -->
  <MessageColor>#4ade80</MessageColor>
  <!-- Chat icon -->
  <ChatIconUrl>https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/72x72/1fa99.png</ChatIconUrl>
</UconomyConfiguration>
```

## 💬 Translations

`Uconomy.en.translation.xml`

```xml
<?xml version="1.0" encoding="utf-8"?>
<Translations>
  <Translation Id="wallet_self" Value="&lt;color=#4ade80&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Your wallet balance is&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0} {1}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="wallet_other" Value="&lt;color=#38bdf8&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0}&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;currently holds&lt;/color&gt; &lt;color=#4ade80&gt;&lt;b&gt;{1} {2}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="wallet_no_permission" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;You do not have permission to inspect another player's wallet.&lt;/color&gt;" />
  <Translation Id="player_not_found" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Player not found. Try an exact name or SteamID64.&lt;/color&gt;" />
  <Translation Id="sendmoney_usage" Value="&lt;color=#facc15&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Usage:&lt;/color&gt; &lt;color=#38bdf8&gt;/sendmoney &amp;lt;player|steamId&amp;gt; &amp;lt;amount&amp;gt;&lt;/color&gt;" />
  <Translation Id="sendmoney_self" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;You cannot transfer funds to yourself.&lt;/color&gt;" />
  <Translation Id="invalid_amount" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Please enter a valid positive amount.&lt;/color&gt;" />
  <Translation Id="insufficient_funds" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Insufficient balance for this transfer.&lt;/color&gt;" />
  <Translation Id="sendmoney_sent" Value="&lt;color=#4ade80&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Sent&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0} {1}&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;to&lt;/color&gt; &lt;color=#38bdf8&gt;&lt;b&gt;{2}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="sendmoney_received" Value="&lt;color=#4ade80&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#38bdf8&gt;&lt;b&gt;{0}&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;sent you&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{1} {2}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="sendmoney_system" Value="&lt;color=#4ade80&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;You received&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0} {1}&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;from the server.&lt;/color&gt;" />
  <Translation Id="setmoney_usage" Value="&lt;color=#a855f7&gt;&lt;b&gt;[Uconomy Admin]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Usage:&lt;/color&gt; &lt;color=#38bdf8&gt;/setmoney &amp;lt;player|steamId&amp;gt; &amp;lt;amount&amp;gt;&lt;/color&gt;" />
  <Translation Id="setmoney_invalid_amount" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy Admin]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Balance must be 0 or greater.&lt;/color&gt;" />
  <Translation Id="setmoney_updated" Value="&lt;color=#a855f7&gt;&lt;b&gt;[Uconomy Admin]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Set&lt;/color&gt; &lt;color=#38bdf8&gt;&lt;b&gt;{0}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;'s balance to&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{1} {2}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="setmoney_target" Value="&lt;color=#a855f7&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Your wallet balance was set to&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0} {1}&lt;/b&gt;&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="salary_received" Value="&lt;color=#4ade80&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Payday! Earned&lt;/color&gt; &lt;color=#facc15&gt;&lt;b&gt;{0} {1}&lt;/b&gt;&lt;/color&gt; &lt;color=#94a3b8&gt;({2})&lt;/color&gt;&lt;color=#e2e8f0&gt;.&lt;/color&gt;" />
  <Translation Id="database_error" Value="&lt;color=#f87171&gt;&lt;b&gt;[Uconomy]&lt;/b&gt;&lt;/color&gt; &lt;color=#e2e8f0&gt;Economy database is temporarily unavailable.&lt;/color&gt;" />
</Translations>
```

## 📌 Good to Know

- Needs a reachable MySQL or MariaDB server. The table is created automatically.

## 🤝 Support & Contact

Discord: `nasiva` · [Report an issue](https://github.com/NasivaTR/Uconomy/issues)

MIT licensed, provided "as is" without warranty. Default chat icons are [Twemoji](https://github.com/twitter/twemoji) graphics, CC-BY 4.0. Bundles `MySqlConnector` (MIT). Adapted and rewritten from [RestoreMonarchyPlugins/Uconomy](https://github.com/RestoreMonarchyPlugins/Uconomy), originally by `fr34kyn01535`.
