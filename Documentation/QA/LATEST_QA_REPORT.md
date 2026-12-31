# Latest QA report

**RELEASE APPROVED**

- Version 0.1.2, source `ff37fb8efd188a94`, 2026-12-31
- Scope: release

| Result | Check | Detail |
|---|---|---|
| PASSED | No open critical or high findings | documented and open: SEC-007 medium, SEC-014 low, SEC-015 low, QA-002 low |
| PASSED | Secret scan with history |  |
| PASSED | Dependency policy |  |
| PASSED | Automated tests | 128 passed, 0 failed |
| PASSED | Security analyzers |  |
| PASSED | Unity scripts type-check |  |
| PASSED | Server builds |  |
| PASSED | Windows build in Unity | Unity 6000.7.1f1, Windows 64-bit, no errors |
| PASSED | Update hand-over between real programs | Real programs on Windows, 20 s, files verified, player's own file kept, backup kept |
| PASSED | Built game plays a match | Installed copy, keyboard against CPU, start to result; 165 fps, slowest frame 6 ms, about 240 MB measured on the previous build of this version |
| PASSED | Signed release package | Ledgefall-Windows-x64-v0.1.2.zip, 35 MB, 172 files, signature valid |

Not covered by any automated check: see the manual section of [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md).
