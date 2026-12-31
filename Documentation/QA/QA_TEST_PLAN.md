# QA test plan

| When | What runs | How |
|---|---|---|
| Every pull request | Checks chosen from the changed files | `gate.py --base origin/main`, required CI check |
| Every push to main, and weekly | Everything automated, plus secrets in history; CodeQL | `gate.py --full` |
| Every release | All of that, signed package, Unity checks for this exact source | `gate.py --release --package ...` |

The file-to-system map is `SYSTEMS` at the top of `Tools/qa/gate.py`. Files it does not know run every test.

| Changed | Tests |
|---|---|
| Fighters, combat, rules | Combat, movement, recovery, rules, determinism, rollback, random fights |
| Networking, server | Online, attacks, rollback, determinism |
| Updates, build tools | Signing, tampering, interruption, roll-back |
| Saves | Round trip, damage, unknown keys |
| Input, screens, art, sound | Controllers, menus, random menu use |
| Dependencies, pipeline, tests | Everything |

**In Unity, before a release:** build Windows, Ledgefall > QA > Test Update Hand-over, launch the built game and play a match. Record results in `release-evidence.json` with `gate.py --source-hash`.

**By hand:** the manual list in RELEASE_CHECKLIST.md.
