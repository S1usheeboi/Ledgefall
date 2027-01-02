# Release checklist

**Mandatory, enforced by `gate.py --release`:** no open critical or high findings; all automated tests; secret scan with history; dependency policy; security analyzers; server and Unity scripts build; Windows build; update hand-over; built game plays a match; signed package verifies; Mac build; Mac download verifies (both processors, file modes, code signature).

**Owner reads before saying yes:** open medium and low findings in SECURITY_FINDINGS.md.

**Manual, reported as tested or not tested:**
- [ ] Xbox controller, PlayStation controller, generic controller, two at once, unplug and replug
- [ ] Online match and co-op between two PCs on different networks; reconnect; host from the game
- [ ] Update from the previous public version on a normal PC
- [ ] Mac: download, allow, start, play a match; controller; online against Windows
- [ ] One hour of play: frame rate and memory with Settings > Graphics > Performance display

**After publishing:** download the release from GitHub and start it.
