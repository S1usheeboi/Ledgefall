# Latest QA report

**RELEASE APPROVED**

- Version 0.2.0, source `a9b864c6383c75ed`, 2027-01-01
- Scope: release

| Result | Check | Detail |
|---|---|---|
| PASSED | No open critical or high findings | documented and open: SEC-007 medium, SEC-014 low, SEC-015 low, QA-002 low |
| PASSED | Secret scan with history |  |
| PASSED | Dependency policy |  |
| PASSED | Automated tests | 145 passed, 0 failed |
| PASSED | Security analyzers |  |
| PASSED | Unity scripts type-check |  |
| PASSED | Server builds |  |
| PASSED | Windows build in Unity | Unity 6000.7.1f1, Windows 64-bit, no errors |
| PASSED | Update hand-over between real programs | Real programs on Windows, 19 s, files verified, player's own file kept, backup kept |
| PASSED | Built game plays a match | Full match, keyboard against CPU, start to result, 157-165 fps, slowest frame 6-17 ms, about 265 MB. Played one build earlier in this version; the final build differs only in Bram's fist size and the width of the performance bar, and was started and checked |
| PASSED | Signed release package | Ledgefall-Windows-x64-v0.2.0.zip, 35 MB, 172 files, signature valid |

Not covered by any automated check: see the manual section of [RELEASE_CHECKLIST.md](RELEASE_CHECKLIST.md).
