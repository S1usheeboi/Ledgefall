# Threat model

Assumption: a player can read and change every file and all memory on their own computer.

| Attacker | Wants | What they can still do | What stops the rest |
|---|---|---|---|
| Cheater online | Win unfairly | Automate their own button presses | Server runs the match. Speed, damage, jumps, cooldowns and results cannot be sent. Macro signs are logged for review |
| Cheater offline | Easy records | Change anything locally | Nothing, by choice: it affects nobody else |
| Griefer | Ruin a room | Join with a leaked code, play badly, disconnect | AI replaces leavers; private codes; unique names |
| Lag-switch user | Advantage from delay | Make others predict up to 150 ms more | Late inputs are replaced; others' inputs are not revealed until a frame is final |
| Server attacker | Take it offline | Fill the network line (needs protection from the host) | Limits, isolation of errors, no unbounded work |
| Someone on the same network path | Take a seat | Read the session token, since traffic is not encrypted (SEC-007) | Seat only: no accounts or data to steal |
| Malicious server owner | Harm players | Run unfair matches | Client validates everything it receives |
| Release attacker | Run code on players' PCs | Nothing with the GitHub account alone | Signature from a key that is not on GitHub |

## Anti-cheat design
1. **Prevent:** authority on the server. This covers speed, damage, invulnerability, infinite jump, cooldown, stat, memory and result cheats.
2. **Notice:** `InputAudit` logs machine-speed pressing (25+ a second for 10 s), near-perfect parrying, and heavy lateness.
3. **Review:** a person reads the notes. No automatic bans.
4. **Later, if a ranked mode or accounts appear:** stored replays (seed plus inputs already reproduce any match exactly), reports, and account-level history.
