# Architecture

| Folder | Job | May use |
|---|---|---|
| `Assets/Ledgefall/Simulation` | The match: movement, combat, rules, AI, all content | nothing |
| `Assets/Ledgefall/Netcode` | Sessions, rollback, protocol, client | Simulation |
| `Server/Runtime` | Lobbies and authoritative matches | Simulation, Netcode |
| `Assets/Ledgefall/Client` | Screens, drawing, animation, audio, input mapping, saves, updates | Simulation, Netcode |
| `Assets/Ledgefall/UnityHost` | Draws shapes, reads devices, plays sound | everything, plus Unity |

Everything but `UnityHost` and `Editor` is plain C# with engine references switched off, so it compiles, tests and renders outside Unity.

## Decisions
1. **Integer simulation at a fixed 60 Hz.** Rollback needs every machine to get exactly the same result, which Unity physics and floating point do not promise. Distances are thousandths of a unit and angles use a lookup table.
2. **Rollback with an authoritative input server.** Clients send only inputs. The server fixes each frame's inputs, runs the real match and decides the result, so a modified client cannot invent damage or wins. Players feel two frames of input delay whatever their ping.
3. **Own networking on plain sockets.** Compared with the alternatives:
   - *Netcode for GameObjects, Mirror, FishNet:* free, but built around syncing objects. They have no deterministic rollback, which this genre needs.
   - *Photon Quantum/Fusion:* suited to the job, but tied to a paid service beyond a free tier.
   - *LiteNetLib:* a good free transport. Our traffic is one small repeating packet plus a lobby, so it would save little. It can replace the socket code in `NetClient` and `GameServer` later.
4. **AI lives inside the simulation.** CPU fighters cost no bandwidth, and a player who drops is handed to the AI by a single input bit until they return.
5. **The game draws a list of shapes.** Screens output a `DrawList` of flat shapes, text and lit solids. Unity shows it with sprites, text and one small shader. Solids get their perspective in `Solids.cs`, where depth 0 lands exactly on the flat picture, so visuals always match hitboxes. Tests can render real screens without Unity.
6. **Built-in render pipeline.** Unity supports it through the whole 6.7 LTS but removes it in Unity 7. Only default sprite and font materials are used, so moving to URP should need little work.
7. **ScriptableObjects hold art, not rules.** Gameplay data is C# because the server and tests must read it without Unity.

## Save data
`%USERPROFILE%\AppData\LocalLow\Ledgefall\Ledgefall\save.txt`, written to a temporary file and swapped, with one backup. Updates never touch it. Changing the company or product name would move it, so do not.
