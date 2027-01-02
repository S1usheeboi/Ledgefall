# Findings register

`Tools/qa/gate.py` reads this table: any CRITICAL or HIGH row whose status does not start with "Fixed" blocks releases.

| ID | Severity | System | Status | Summary |
|---|---|---|---|---|
| SEC-001 | HIGH | Server | Fixed, retested | One client could freeze the whole server |
| SEC-002 | HIGH | Updates | Fixed, retested | Updates were not signed |
| SEC-003 | MEDIUM | Client networking | Fixed, retested | A hostile server could crash players' games |
| SEC-004 | MEDIUM | Server | Fixed, retested | An unexpected error could stop the server |
| SEC-005 | MEDIUM | Lobby | Fixed, retested | Room codes could be guessed quickly |
| SEC-006 | LOW | Lobby | Fixed, retested | Players could copy another player's name |
| SEC-007 | MEDIUM | Transport | Open, documented | Online traffic is not encrypted |
| SEC-008 | MEDIUM | Dependencies | Fixed, retested | Server targeted .NET 8, out of support since November 2026 |
| SEC-009 | MEDIUM | Updates | Fixed, retested | Packages could hold unlisted files or an older version |
| SEC-010 | MEDIUM | Updates | Fixed, retested | Power loss while installing could break the game |
| SEC-011 | LOW | Pipeline | Fixed, retested | Workflow actions were not pinned to commits |
| SEC-012 | LOW | File integrity | Fixed, retested | Changed game files went unnoticed |
| SEC-013 | INFORMATIONAL | Client | Accepted | Offline play can be modified locally |
| SEC-014 | LOW | Distribution | Open, documented | The program has no Windows code-signing certificate |
| SEC-015 | LOW | Moderation | Open, documented | No kick, report or ban tools |
| SEC-016 | HIGH | Release signing | Fixed, retested | The key tool made breakable 1024-bit keys |
| QA-001 | MEDIUM | Input | Fixed, retested | Quick taps were lost on screens faster than 60 Hz |
| QA-003 | LOW | Interface | Fixed, retested | Performance display covered the footer; tall fighters covered their name on the title screen |
| SEC-017 | INFORMATIONAL | Fighter Hub | Accepted | Points and unlocks are in the local save and can be edited; they give no advantage over others, have no money value and are not ranked |
| SEC-018 | LOW | Distribution | Open, documented | The Mac app has no Apple Developer ID and is not notarised, so macOS warns players; checksums and their signature are published beside it |
| QA-004 | HIGH | Input | Fixed, retested | A controller could stop moving its fighter after a dropout, a focus change, or beside a ghost device |
| QA-002 | LOW | Balance | Open, documented | Win rates in CPU matches: 39-60% at level 9, 27-74% at level 4 |

## Details
**SEC-001.** *Found by* `AttackTests.OneFloodingClientCannotStarveOthers`, which never finished. *Reproduce:* log in, then send pings without pause; the server's read loop never ended, so nobody else was served. *Impact:* anyone could take a server offline with one connection. *Fix:* bounded reads per loop, 300 messages a second, then disconnect.

**SEC-002.** *Found by* reviewing the update path. The checksum sat beside the download, so whoever controlled the GitHub account could replace both and run code on every updating PC. No released version had updates enabled. *Fix:* signature checked against a public key built into the game. *Tests:* `ReleaseSignedByAStrangerIsRejected`, `MissingSignatureIsNotInstallable`. *Remaining:* losing the private key means players must reinstall by hand once, so back it up.

**SEC-003.** *Found by* `HostileServerCannotCrashTheClient`: random changes to a match snapshot crashed the game. *Fix:* snapshots, seats, names and texts are validated before use, and a bad server only ends the connection.

**SEC-004.** *Found by* code review: only two kinds of error were caught, and an error while accepting a connection or running one match ended the process. *Fix:* errors are contained per connection and per match, and logged. *Tests:* `MalformedMessages...`, `MutatedValidMessages...`, `ConnectAndResetFlood...`.

**SEC-005.** *Found by* `RoomCodesCannotBeGuessedQuickly`: 480 guesses in 0.6 s by reconnecting. *Impact:* uninvited guests, though 28 million codes make a hit unlikely. *Fix:* wrong codes and new connections are counted per address.

**SEC-006.** *Found by* `NamesCannotBeImpersonatedInARoom`. *Fix:* a second "Ana" becomes "Ana 2".

**SEC-007.** *Found by* design review. Someone on the same Wi-Fi or network path could read a player's name and session token and take over their seat in that match. There are no accounts, passwords or payments to steal. *Solution:* TLS for the lobby and keyed match packets, which needs certificates for self-hosted servers. **Must be fixed before accounts, chat, purchases or rankings are added.**

**SEC-008.** *Fix:* moved to .NET 10, supported until November 2028. The gate fails when support ends.

**SEC-009.** *Found by* review. *Fix and tests:* exact file name per version (`OldPackageUnderANewTag...`), every file listed and hashed (`UnlistedFilesInAPackage...`), size limits.

**SEC-010.** *Found by* review: files were copied straight over the old game. *Fix:* new files are copied beside it first, then swapped by renaming. A power cut during the renames themselves, a fraction of a second, could still need a fresh download. *Tests:* `InterruptedInstall...`, `FailedInstallRestores...`.

**SEC-011, SEC-012.** *Fixes:* pinned commits, enforced by the gate; startup check against shipped hashes (`ChangedGameFilesAreDetected`).

**SEC-014.** Windows SmartScreen may warn on first launch. Certificates cost money, which the project rules out for now.

**SEC-016.** *Found by* measuring the first key made in Unity, which ignored the requested size. *Impact:* someone with large resources could forge updates. The key was never used for a release. *Fix:* size set another way and checked; the game and the gate refuse keys under 2048 bits. *Test:* `ShortSigningKeysAreRejected`.

**QA-001.** *Found by* playing in Unity. *Test:* `TapsBetweenTicksAreNotLost`.
