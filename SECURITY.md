# Security policy — KB - ORBIT

## Reporting a vulnerability
Please report security issues privately to Castro Labs through the repository's
**Security → Report a vulnerability** form (GitHub private advisories). Do not open public issues for them.
We aim to acknowledge reports within 7 days.

## Supported versions
Only the latest published release receives security fixes during the alpha/beta period.

## Security model (summary)
- Runs as the current user (`asInvoker`); never requests elevation; installs per-user.
- No code injection, no shell extensions, no hooks into other processes, no drivers or services.
- Only documented Win32 APIs (see [docs/security/windows-integration.md](docs/security/windows-integration.md)).
- Launch policy: script-like targets need explicit user trust; only `http`, `https`, `mailto` and `ms-settings`
  URL schemes; shell metacharacters in arguments are rejected; relative and device paths are rejected.
- Imports (themes, spaces, capsules, WAV) are size-limited, schema-validated data; nothing imported is executed.
- No telemetry and no network connections of its own. Configuration and logs stay in
  `%LOCALAPPDATA%\CastroLabs\KB-ORBIT` (or `.\OrbitData` in portable mode).
- Builds are not code-signed yet: see [docs/security/smartscreen.md](docs/security/smartscreen.md).
