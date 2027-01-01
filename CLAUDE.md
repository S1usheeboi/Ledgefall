# Ledgefall: working rules

- **Before any merge, update or release, use the skill `.claude/skills/game-security-qa/SKILL.md`** and run the gate:
  - update: `python3 Tools/qa/gate.py --base origin/main`
  - release: `python3 Tools/qa/gate.py --release --package Builds/Release`
- Never publish unless the gate prints APPROVED. Never edit the gate, tests or findings register to make a release pass.
- Every release ships Windows **and** Mac downloads, built together by Ledgefall > Build Release Package. Attach all four files from `Builds/Release`.
- Changes go through a branch and pull request. Describe them under `[Unreleased]` in CHANGELOG.md.
- Gameplay code (`Simulation`, `Netcode`, `Client`, `Server/Runtime`) must stay free of Unity references, and `Simulation` free of floating point.
- After changing game source, the Unity checks in `Documentation/QA/release-evidence.json` expire. Repeat them; never just update the hash.
- The private signing key lives only on the owner's computer. Never read, print, copy or commit it.
- Start from `Documentation/Security/SECURITY_BASELINE.md` and `Documentation/ARCHITECTURE.md` rather than reading everything.
