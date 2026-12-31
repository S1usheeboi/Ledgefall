# Security baseline

Audited at version 0.1.2, 2026-12-31. For later work read this, then `git diff` from the audited commit (the one that last changed this file).

## Inventory
| System | Where | Trust |
|---|---|---|
| Match rules, all content | `Assets/Ledgefall/Simulation` | Runs identically on server and clients. The server's copy decides |
| Protocol, client | `Assets/Ledgefall/Netcode` | Everything from the server is validated before use |
| Lobby and matches | `Server/Runtime` | Everything from clients is hostile |
| Saves | `Client/SaveData.cs` | Local only, never sent anywhere. Values are clamped |
| Updates | `Client/Updates`, `UnityHost/UpdateRunner.cs` | GitHub over HTTPS, trusted only when signed |
| Release signing | `Editor/SigningKey.cs` | Private key in the owner's user folder. Public key in `ReleaseKey.cs` |
| Pipeline | `.github`, `Tools/qa/gate.py` | Actions pinned to commits, read-only token except for releases |

Not present: accounts, passwords, payments, inventory, rewards, rankings, personal data beyond a display name, telemetry, third-party packages. One empty scene, no prefabs. The one ScriptableObject type holds artwork.

## Controls
- **Server authority.** Clients send only stick and buttons. No message exists for damage, position, percent or results.
- **Late or rewritten inputs are ignored.** The CPU takeover bit can only be set by the server.
- **Limits:** 32 KB per message, 300 messages a second, 4 reads per connection per loop, 8 connections and 30 new ones per 10 s per address, 20 wrong codes then a wait, 400 connections, 15 min idle lobby, 30 s reconnect.
- **Session tokens and room codes** come from the system's secure generator.
- **One error costs one connection or one match,** never the server.
- **Fingerprint** of gameplay data must match to play online.
- **Updates:** RSA-3072 signature over the checksum list, exact name for the version, hash for the zip and every file, no unlisted files, size limits, copy first and rename last, automatic roll-back.
- **Integrity:** the installed game compares its files with the shipped list and marks itself "modified" on screen. This informs honest players about damage. It is not a barrier to cheaters.
