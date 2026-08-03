# Security policy

## Security and trust

The No One Survived module executes C# with the current user's Windows permissions and starts the vendor server executable. WindowsGSH cannot guarantee arbitrary third-party modules. Review source, manifest, dependencies, and download origins before use.

## Download modules safely

Use the official WindowsGSH repository or another source you trust. Review repository/release provenance, avoid repackaged binaries, and obtain server files through Steam app `2329680` or another legitimate vendor source.

## Protect credentials and server data

The game INI stores join and administrator passwords in plaintext. Restrict access to the server folder and backups, use strong unique credentials, and redact configs, process command lines, logs, screenshots, and support bundles. Rotate exposed values immediately.

## Report a vulnerability

Use the [private repository advisory page](https://github.com/WindowsGSH/WindowsGSH.NoOneSurvived/security/advisories/new). Do not publish exploits, Steam credentials, server passwords, private saves, or unredacted diagnostics.

## Include in a report

Include module and WindowsGSH versions, affected workflow, reproduction steps, impact, and the smallest redacted diagnostic sample required.

## Supported versions

Security fixes target the latest module release and current WindowsGSH module API unless stated otherwise.
