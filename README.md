# No One Survived Dedicated Server

[![WindowsGSH](.github/assets/windowsgsh-badge.svg)](https://windowsgsh.com)
[![Status](https://img.shields.io/badge/status-beta_candidate-22C55E)](#status)
[![Module version](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FWindowsGSH%2FWindowsGSH.NoOneSurvived%2Fmain%2FNoOneSurvived.mod%2Fmodule.json&query=%24.version&prefix=v&label=module&color=0F766E)](NoOneSurvived.mod/module.json)
[![Requires WindowsGSH](https://img.shields.io/badge/dynamic/json?url=https%3A%2F%2Fraw.githubusercontent.com%2FWindowsGSH%2FWindowsGSH.NoOneSurvived%2Fmain%2FNoOneSurvived.mod%2Fmodule.json%3Fbadge%3Dminimum&query=%24.minimumWindowsGshVersion&prefix=v&label=requires%20WindowsGSH&color=2563EB)](NoOneSurvived.mod/module.json)
[![Licence](https://img.shields.io/badge/licence-MIT-64748B)](LICENSE.md)

This native WindowsGSH module installs, configures, imports, starts, monitors, queries, and backs up a No One Survived dedicated server.

## Status

**BETA CANDIDATE.** The native config/import/query paths are implemented, and Readiness Check validates the executable, managed config, and password-protection settings. A current live build must still prove A2S reliability, both UDP declarations, regional settings, clean shutdown, and backup/restore before broader beta use.

## Installation

The module installs Steam dedicated-server app `2329680` with validation. Anonymous login is not supported by the declared install plan, so configure an entitled Steam account in WindowsGSH and complete Steam Guard when requested. The expected root executable is `WRSHServer.exe`.

For an existing server, select either the direct install root or a WindowsGSM root containing `serverfiles\WRSHServer.exe`. Import preview reads supported values from the real INI without modifying the source.

## Configuration

WindowsGSH manages `WRSH\Saved\Config\WindowsServer\Game.ini`. It consumes the server/save name, map, optional join password, player limit, region, admin password, zombie/world/rules settings, and additional launch arguments. Game and query ports are applied as `-Port` and `-QueryPort`.

The INI reader/writer retains unknown parsed sections and keys while replacing module-owned values. Comments, blank-line placement, duplicate keys, and original formatting are not preserved. Join/admin passwords are required in plaintext by the game; protect the INI and redact it from diagnostics.

## Networking

| Purpose | Default | Protocol | Exposure |
|---|---:|---|---|
| Game traffic | 7777 | UDP | Public; eligible for manual forwarding or opt-in UPnP |
| Steam query | 27015 | UDP | Public while the query/browser endpoint is required; eligible for manual forwarding or opt-in UPnP |

Both ports are static declarations. A current live socket and remote-join capture must confirm that each is required externally before the forwarding model is considered final. UPnP remains disabled unless the user selects an automatic policy.

## Query, console, and administration

The module implements Source A2S against loopback on `network.queryPort` and reports online/max players plus usable map/version metadata. This still requires current-build validation; if A2S is unreliable, the module should fall back to process-only status.

The server is launched without embedded console redirection, and WindowsGSH exposes no console-command or RCON client. Stop requests `CloseMainWindow`, waits five seconds, and permits a bounded process-tree kill only for an ordinary Stop. The graceful-only app/session-ending path never kills, but live proof is required that the headless server actually handles the close request and flushes saves.

## Files and backups

- Executable: `WRSHServer.exe`
- Configuration: `WRSH\Saved\Config\WindowsServer\Game.ini`
- Saves: `WRSH\Saved\SaveGames`
- Logs: `WRSH\Saved\Logs`
- Backup targets: the configuration directory, saves directory, and logs directory

Test restore using a disposable copy before depending on scheduled backups. Logs are useful diagnostics but may not need restoration.

## Known limitations

- A2S/player counts and the two-port model await a current live test.
- No RCON or interactive console integration is implemented.
- Save-safe window-close behavior is unproven.
- INI comments and original formatting are not preserved.
- Steam account authentication and Steam Guard may require user interaction.
- Copy/Adopt import and imported-server lifecycle still need real-data testing.

Operator reference: [official Windows dedicated-server deployment announcement](https://store.steampowered.com/news/app/1963370/view/3714965613435374564).

## Beta verification checklist

- [ ] Install/update app `2329680` with an entitled account and confirm `WRSHServer.exe`.
- [ ] Round-trip every exposed INI setting, preserve unknown keys, and verify passwords/region/save name without disclosure.
- [ ] Start, attach the correct PID/card, restart WindowsGSH, reattach, and prove ordinary/app-exit/session-ending save-safe Stop.
- [ ] Capture listeners, remote join, browser visibility, A2S/player count, both UDP ports, manual forwarding, and opt-in UPnP.
- [ ] Test Verify Files, crash handling, direct/WindowsGSM Copy and Adopt, backup, restore, and Server Doctor.

## Support

Report module defects at <https://github.com/WindowsGSH/WindowsGSH.NoOneSurvived>. Include module/WindowsGSH versions, a sanitized INI shape, relevant logs, listener evidence, and reproduction steps. Never attach passwords.

## Support development

If you like the work I do and would like to support continued WindowsGSH and module development, you can contribute here:

- [Ko-fi](https://ko-fi.com/shenniko)
- [PayPal](https://paypal.me/shenniko)

## Trust and source

C# modules execute with WindowsGSH's Windows permissions. Review [NoOneSurvivedModule.cs](NoOneSurvived.mod/NoOneSurvivedModule.cs), [module.json](NoOneSurvived.mod/module.json), dependencies, and download origins. Obtain server files from legitimate Steam sources and follow [SECURITY.md](SECURITY.md).
