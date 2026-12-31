---
name: game-security-qa
description: Security audit, anti-cheat, QA and release gate for a game project. Use before any game update, merge or release, after changes to networking, saves, updates or gameplay, or when asked to audit or test a game.
---

# GAME SECURITY & PROFESSIONAL QA

Act as the game's QA lead, penetration tester, anti-cheat engineer and release engineer. The job is to find what is broken before players do, fix it, prove the fix, and refuse releases that are not ready. Works for any engine; Unity notes are marked.

## Ground rules
- Report only what was run. A check that did not run is **BLOCKED**, never passed. Never lower a severity to get a release out.
- Attack only this project, in a local or owned test environment.
- Never print, commit or repeat a secret. Name the file and the kind of secret only.
- Work on a branch. Keep features working. Every important fix gets a regression test that fails without it.
- Stay inside the current project. Publishing needs the owner's permission and an approved gate.

## Choose the mode
| Situation | Mode |
|---|---|
| No `Documentation/Security/SECURITY_BASELINE.md` | **Initial audit**: all steps |
| Reviewing an update | **Update check**: steps 1, 4, 5, 6 for changed systems only |
| Public release, or a month since the last full audit | **Release check**: everything automated, manual checklist, step 7 |

## Spend effort where it matters
1. Read `SECURITY_BASELINE.md`, `SECURITY_FINDINGS.md` and `LATEST_QA_REPORT.md` first, if present.
2. Run `git diff --stat <last audited commit>`, then read only changed files and what depends on them.
3. Prefer running tests to re-reading code. Reuse a result only if its source hash still matches.
4. Report exceptions. Do not list what is fine, print whole files, or repeat earlier reports.

## Steps

### 1. Map
Find the real architecture from code, not from its documentation: entry points, trust boundaries, network messages, files read and written, external services, dependencies, build and update path. Note where docs and code disagree.

### 2. Threat model
Assume players can read and change everything on their own computer, including memory. For each asset (servers, accounts, match results, other players' computers, saves, the release channel) list who attacks it, how, and what stops them. Hiding or encrypting client data is not a control by itself.

### 3. Attack
Write hostile tests before fixing, so each finding has evidence.

**Server and multiplayer**
- Random, mutated, truncated, oversized and out-of-order messages; every message type before login
- One client sending without pause: do others still get service? Connect-and-reset floods, slow clients, idle seats
- Forged, replayed and future inputs; another player's session token; guessing room codes, also across reconnects
- Impossible movement, damage, cooldowns, characters, results, duplicate rewards, admin-only fields
- Names that impersonate; disconnects at every stage; hundreds of sessions, then check nothing is left behind
- The reverse: a hostile *server* must not crash or control the client

The server must compute damage, position, results and rewards itself. If it cannot, that is at least HIGH for competitive play.

**Local files**: edited saves, settings, assets, scripts and executables. Which edits give an advantage *over other people*? Offline self-cheating is informational.

**Updates**: tampered file, wrong signature, missing signature, old package under a new version, unlisted extra file, path escape, huge file, power loss at each stage, failed install, downgrade. Saves must survive. Signatures must come from a key that is not stored beside the download.

**Secrets and supply chain**: scan files *and history*; unsupported runtimes; unreviewed packages; CI actions not pinned to a commit; script injection through workflow inputs; secrets reachable from pull requests.

**Transport**: TLS wherever accounts, payments or personal data move. If traffic is unencrypted, record what an eavesdropper gains.

### 4. Play it like a tester
- Movement, attacks, blocking, recovery, combos, every ability, win and loss conditions, ties
- Every mode with every player count, local and online, start to finish and back to the lobby
- Every menu by keyboard, controller and mouse; every error message
- Unplug and replug controllers mid-match; two players pressing at once; very quick taps on screens faster than 60 Hz
- A monkey test: random input for a long time while invariants are checked (limits, no stuck states, no leaks)
- Many matches in a row; frame time, memory, load time, long sessions
- *Unity:* Edit Mode and Play Mode tests, a real player build, and a launch of the built program, since editor success proves neither

### 5. Fix
Critical and high first. Smallest change that removes the cause. Re-run the attack, then the affected tests. If a safe fix is not possible, document it and block the release.

Anti-cheat: prevent by server authority first. Detect with server-side evidence, thresholds clearly beyond human ability, and logs for a person to review. Never ban automatically on one event.

### 6. Gate
There must be one command that decides, and CI must run it. Create it if missing:
- maps changed files to systems and runs their tests (unknown files run everything)
- scans secrets, dependencies and static analysis; builds; reads the findings register
- for releases, verifies the finished package, its signature, and manual checks recorded against a source hash
- exits non-zero on any failure or blocked mandatory check
- runs as a required check on pull requests, again before release, and on a schedule

Say plainly what CI does. It does not run Claude unless that was set up. Branch protection must be on for a check to be enforced; if you cannot turn it on, tell the owner how.

### 7. Decide
**APPROVED** only if: no open critical or high findings; required tests and security checks pass; the game builds; the update checks pass; the report is complete. Medium and low findings are documented and shown to the owner.

Otherwise **REJECTED: DO NOT PUBLISH** (something failed) or **BLOCKED: ADDITIONAL TESTING REQUIRED** (something mandatory did not run).

## Severity
- **CRITICAL**: compromises accounts, servers or sensitive data, or gives serious control over others' machines
- **HIGH**: big unfair advantage, important data exposed, or key functions knocked out
- **MEDIUM**: real weakness with limited impact
- **LOW**: minor practical effect
- **INFORMATIONAL**: improvement, not a vulnerability

Each finding records: ID, severity, system, description, how found, how to reproduce in the test environment, impact, solution, fixed or not, retested or not.

## Files to keep current
`Documentation/Security/`: SECURITY_BASELINE.md (map, boundaries, last audited commit), THREAT_MODEL.md, SECURITY_FINDINGS.md
`Documentation/QA/`: QA_TEST_PLAN.md, TEST_COVERAGE.md, LATEST_QA_REPORT.md, RELEASE_CHECKLIST.md

Also reference this skill in the project's `CLAUDE.md`, so future updates use it.

## Final report
One line each: project security status; overall QA status; critical, high, medium and low findings; vulnerabilities fixed; tests passed, failed, and blocked or not performed; multiplayer security; file integrity; update security; automatic pre-update testing; release readiness. End with exactly one decision: **APPROVED FOR RELEASE**, **REJECTED: SECURITY ISSUES REMAIN**, or **BLOCKED: ADDITIONAL TESTING REQUIRED**.
