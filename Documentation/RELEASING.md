# Releasing and updates

## Make a release
1. Describe changes under `[Unreleased]` in `CHANGELOG.md`, through a normal pull request.
2. GitHub > Actions > **Prepare release** > choose patch, minor or major. It opens a pull request with the new version.
3. Review and merge it. That is the approval. **Release** then runs all tests, builds Windows and Mac, uploads the zips and checksums to a draft, and publishes it. If anything fails, nothing is published. Old releases stay.

## Set up once
- Settings > Secrets and variables > Actions: add `UNITY_LICENSE` (the contents of your `.ulf` file), `UNITY_EMAIL` and `UNITY_PASSWORD`, as described at https://game.ci/docs/github/activation. A free Personal licence is meant to work.
- Add the secret `LEDGEFALL_SIGNING_KEY` with the contents of the private key file. This gives GitHub the power to sign, so skip it and release from Unity if you prefer the key to exist in one place only.
- Then set the repository *variable* `UNITY_READY` to `true`. Until then the Release workflow runs the tests and skips building.
- For the Mac build, set `UNITY_IMAGE_MAC` to an image with Mac support if GameCI's own does not work.
- GameCI may not have an image for Unity 6000.7.1f1 yet. If the build step cannot find one, build your own image, push it to a registry, and set the repository variable `UNITY_IMAGE`.
- Settings > Actions > General: allow Actions to create pull requests.
- Settings > Branches: protect `main`, require a pull request and the `tests` check. On private repositories this may need a paid GitHub plan.
- Pull requests opened by the release workflow do not trigger other workflows. Close and reopen the pull request to run its checks.

## Without GitHub Actions
Once per project, choose **Ledgefall > Create Signing Key** in Unity and back up the private file it names.

For each release choose **Ledgefall > Build Release Package**, run `python3 Tools/qa/gate.py --release --package Builds/Release`, and only if it says APPROVED attach all four files from `Builds/Release` to a GitHub release tagged `vX.Y.Z`:
- `Ledgefall-Windows-x64-vX.Y.Z.zip`
- `Ledgefall-macOS-vX.Y.Z.zip`
- `SHA256SUMS.txt`, which covers both zips
- `SHA256SUMS.txt.sig`

**Every release has a Mac download.** The build stops and the gate fails without one. It needs Unity's "Mac Build Support (Mono)" module (Unity Hub > Installs > Manage > Manage modules).

## The Mac app
Built on Windows as one app for Apple silicon and Intel. `MacPackage` writes the zip, because Windows tools drop the mark that lets macOS start a program. `Tools/qa/mac_app.py` checks the code signature page by page. The app is not signed with an Apple Developer ID or notarised (a paid Apple account), so players must allow it once in Privacy & Security. Never open the zip and zip it again. The app does not replace itself: it opens the release page when there is a new version.

## How updating works for players
1. At launch the game asks GitHub for the latest stable release. This can be turned off in Settings.
2. If it is newer, the player can update, skip that version, or carry on.
3. The checksum list must be signed with the project's key, the download must match it, and every file inside must match its own hash.
4. The new version starts, waits for the old one to close, copies itself beside the old files, swaps them by renaming, and starts the game. If a step fails the old files go back.

Only files listed in `ledgefall-files.txt` are replaced. Saves live elsewhere. The game never installs an older version; to go back, download an earlier release by hand. The previous version is also kept in the update folder in the user's profile. The program is unsigned, so Windows SmartScreen may warn on first launch.
