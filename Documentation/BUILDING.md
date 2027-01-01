# Building

**Game.** Unity 6000.7.1f1 with Windows build support. Open the project, then **Ledgefall > Build Windows**. The result is in `Builds/Windows`. From a command line:

    Unity.exe -batchmode -quit -projectPath . -executeMethod Ledgefall.Editor.BuildTools.BuildWindows

A fork should change `DefaultRepository` in `BuildTools.cs`, or set `LEDGEFALL_REPOSITORY=owner/name`, so it looks for its own updates.

**Server.** .NET 10 SDK: `dotnet run -c Release --project Server -- --port 7777`

**Tests.** `dotnet run -c Release --project Tools/HeadlessTests` runs everything. In Unity, Window > General > Test Runner > EditMode runs all but the server tests.

**Balance.** `dotnet run -c Release --project Tools/BalanceLab -- 20 7` plays 20 matches per pairing at CPU level 7 and prints win rates.

**Screenshots without Unity.** `dotnet run -c Release --project Tools/HeadlessTests -- --preview out && python3 Tools/render_preview.py out`

## Changing things
- Moves, fighters, stages, challenges: `Assets/Ledgefall/Simulation/Content.cs`, and `Recruits.cs` for the fighters sold in the Fighter Hub
- Looks: `Client/Rendering/Skins.cs` and `FighterArt.cs`
- How solids are lit: `UnityHost/Resources/LedgefallSolid.shader`, with the same arithmetic in `DrawList.Light` for previews
- Points and prices: `Client/Wallet.cs` and `Price` in `Simulation/Recruits.cs`
- Recorded sound: `Assets/Resources/Audio/HitHeavy.wav` replaces the generated sound of that name; `MusicBattle.ogg` replaces music
