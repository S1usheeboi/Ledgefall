# Changelog

Versions follow [semantic versioning](https://semver.org). Add changes under Unreleased; the release workflow moves them.

## [Unreleased]

## [0.2.0] - 2027-01-01
- **New look:** fighters, stages, projectiles and scenery are now lit 3D shapes with real depth. The fight itself stays on a flat plane, so hits and timing did not change.
- **Ten new fighters:** Maren, Cobb, Juno, Thistle, Moth, Oko, Digby, Glace, Rivet and Quill, each with four signature moves and four colours.
- **Fighter Hub:** win matches to earn points, then recruit new fighters. Anyone can be tried in training first. The original six stay free.
- **Controllers:** the left stick is now the default for moving and always beats the D-pad, which still works. Old settings move over by themselves.
- Fixed a controller losing its fighter after a short wireless dropout, when Windows lists controllers nobody is holding, or when the window loses focus for a moment.
- Fixed running stopping when the stick was held slightly downward.
- CPU fighters only shoot when the shot can reach, and swing from their own range.
- Fighters cast a shadow where they will land.
- **Mac download:** every release now has one, for Apple silicon and Intel Macs. Windows and Mac players can play together. On a Mac the game announces new versions and opens the download page.
- Online play needs version 0.2.0 on both sides.
- Removed Art Packs, which only worked with the old flat drawings.

## [0.1.2] - 2026-12-31
- Security audit: updates must be signed, the server survives floods and broken clients, a bad server can no longer crash the game, and room codes resist guessing. See Documentation/Security.
- Changed game files are noticed at startup. Performance display in graphics settings.
- The game now checks this repository for updates.
- Unity menu: Build Release Package.

## [0.1.1] - 2026-12-31
- The version number shows in the bottom right corner of every screen, including matches.
- Unity menu: Build and Copy to Desktop.

## [0.1.0] - 2026-12-31
- Six original fighters, each with ground, air, heavy and special moves, a grab, and four colours.
- Four fighting stages and a practice room.
- Stock, timed and team matches with adjustable rules, for up to four players on one PC with CPU fighters.
- Co-op and solo survival, and six challenges including a boss.
- Online rooms with codes, quick match, rollback, and reconnection. Host from the game or on a dedicated server.
- Training mode, tutorial, controller remapping, and an update checker.
