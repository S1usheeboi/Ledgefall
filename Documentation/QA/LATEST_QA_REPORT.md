# Latest QA report

**BLOCKED: ADDITIONAL TESTING REQUIRED**

- Version 0.2.0, source `38badcb4665d697f`, 2027-01-01
- Scope: release

| Result | Check | Detail |
|---|---|---|
| PASSED | No open critical or high findings | documented and open: SEC-007 medium, SEC-014 low, SEC-015 low, SEC-018 low, QA-002 low |
| PASSED | Secret scan with history |  |
| PASSED | Dependency policy |  |
| PASSED | Automated tests | 148 passed, 0 failed |
| PASSED | Security analyzers |  |
| PASSED | Unity scripts type-check |  |
| PASSED | Server builds |  |
| PASSED | Windows build in Unity | Unity 6000.7.1f1, Windows 64-bit, no errors; started and reached the title screen |
| PASSED | Mac build in Unity | Unity 6000.7.1f1 on Windows, Apple silicon and Intel, no errors; not yet started on a real Mac |
| PASSED | Update hand-over between real programs | Real programs on Windows, 21 s, files verified, player's own file kept, backup kept |
| BLOCKED | Built game plays a match | not recorded |
| PASSED | Signed release package | Ledgefall-Windows-x64-v0.2.0.zip, 35 MB, 172 files, signature valid |
| PASSED | Mac download | Ledgefall-macOS-v0.2.0.zip, 44 MB, 163 files, Apple silicon and Intel, code signature intact |

Not covered by any automated check: see the manual section of [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md).
