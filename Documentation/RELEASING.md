# Releasing and updates

## Make a release
1. Describe changes under `[Unreleased]` in `CHANGELOG.md`, through a normal pull request.
2. GitHub > Actions > **Prepare release** > choose patch, minor or major. It opens a pull request with the new version.
3. Review and merge it. That is the approval. **Release** then runs all tests, builds Windows, uploads the zip and checksums to a draft, and publishes it. If anything fails, nothing is published. Old releases stay.

## Set up once
- Settings > Secrets and variables > Actions: add `UNITY_LICENSE` (the contents of your `.ulf` file), `UNITY_EMAIL` and `UNITY_PASSWORD`, as described at https://game.ci/docs/github/activation. A free Personal licence is meant to work.
- Then set the repository *variable* `UNITY_READY` to `true`. Until then the Release workflow runs the tests and skips building.
- GameCI may not have an image for Unity 6000.7.1f1 yet. If the build step cannot find one, build your own image, push it to a registry, and set the repository variable `UNITY_IMAGE`.
- Settings > Actions > General: allow Actions to create pull requests.
- Settings > Branches: protect `main`, require a pull request and the `tests` check. On private repositories this may need a paid GitHub plan.
- Pull requests opened by the release workflow do not trigger other workflows. Close and reopen the pull request to run its checks.

## Without GitHub Actions
Build in Unity, zip the *contents* of `Builds/Windows` as `Ledgefall-Windows-x64-vX.Y.Z.zip`, create `SHA256SUMS.txt` with a line `<sha256>  <zip name>`, and attach both to a release tagged `vX.Y.Z`.

## How updating works for players
1. At launch the game asks GitHub for the latest stable release. This can be turned off in Settings.
2. If it is newer, the player can update, skip that version, or carry on.
3. The download must match the release's SHA-256, and is unpacked to the user's profile.
4. The new version starts, waits for the old one to close, moves the old files aside, copies itself in, and starts the game. If a step fails the old files go back.

Only files listed in `ledgefall-files.txt` are replaced. Saves live elsewhere. The checksum catches damaged downloads; it does not protect against someone who controls the GitHub account, so use two-factor sign-in there. The program is unsigned, so Windows SmartScreen may warn on first launch.
