# Ledgefall

A free 2.5D platform fighter for Windows and Mac: 3D looks, 2D fighting. Launch rivals off the stage alone, on the couch or online. Working title.

- **Fight:** sixteen original fighters, four stages, stock and timed matches, up to four players on one PC.
- **Team up:** co-op survival, team battles and six challenges, locally or online.
- **Recruit:** win points and spend them on ten more fighters in the Fighter Hub. No real money, ever.
- **Practise:** training room with hitbox view, and a tutorial for every fighter.
- **Play your way:** Xbox, PlayStation and generic controllers, or two people on one keyboard. Everything can be remapped.

## Play
Download the newest `Ledgefall-Windows-x64` zip from Releases, unzip it anywhere you can write to, and run `Ledgefall.exe`. The game tells you when there is a new version.

**Mac (macOS 12 or newer):** download the `Ledgefall-macOS` zip and open it, then move `Ledgefall` to Applications. The first time, macOS blocks it because Apple has not checked the game. Open it once and close the warning, then go to System Settings > Privacy & Security, scroll down and choose **Open Anyway**.

| | Controller | Keyboard, left hand | Keyboard, right hand |
|---|---|---|---|
| Move | Left stick / D-pad | W A S D | Arrows |
| Jump | A / Cross | Space | Num 0 |
| Light, heavy, special | X, Y, B | F, G, H | Num 1, 2, 3 |
| Shield, dodge | Right shoulder or triggers | Left shift | Num Enter |
| Grab | Left shoulder | R | Num . |
| Pause | Menu | Esc | Num + |

The right stick throws aimed heavy attacks.

## Develop
Open the folder in Unity Hub with **Unity 6000.7.1f1** and press Play in any scene. See [building](Documentation/BUILDING.md), [architecture](Documentation/ARCHITECTURE.md), [online play](Documentation/ONLINE.md), [releasing](Documentation/RELEASING.md) and [known issues](Documentation/KNOWN_ISSUES.md).

Every change passes a [quality and security gate](Documentation/QA/QA_TEST_PLAN.md). Found a security problem? Please report it privately through GitHub's Security tab.

Run every test without Unity: `dotnet run -c Release --project Tools/HeadlessTests`
