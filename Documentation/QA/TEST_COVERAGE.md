# Test coverage

**Covered automatically:** every move of every fighter; jumps, dodges, shields, parries, grabs, counters, armor, launch and influence; ledges and recovery for all fighters; stock, timed, sudden death, team, survival and challenge rules; every challenge can be beaten; determinism on all stages; two and four player local control; unplugged and swapped controllers; remapping; keyboard-only and controller-only menus; results and rematch; saves; updates; online duels up to 190 ms with 10% loss, four players, co-op, reconnection, leaving, TCP fallback; 13 kinds of attack; 60 random fights, 12 random menu sessions, 25 matches in a row; frame time budget.

**Checked on a real PC:** see `release-evidence.json`.

**Not covered**
| Area | Why | Risk |
|---|---|---|
| Physical Xbox, PlayStation and generic controllers | No hardware in testing | Medium: labels or odd layouts |
| Online between two homes | Needs two networks | Medium: routers, Windows Firewall prompts |
| Low-end PCs, long sessions in the built game | One PC available | Low to medium |
| GPU use, load time | No automated measure | Low |
| Full GitHub Windows build | Needs the owner's Unity secrets | Low: local builds work |
| Unity Play Mode tests | Not written. The game's logic runs in Edit Mode and headless tests | Low |
