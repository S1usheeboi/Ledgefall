# Online play

Every player connects to one server, over TCP for the lobby and UDP for matches, both on port 7777. If UDP is blocked the match moves to TCP by itself.

## Ways to host
**From the game, same network.** Online > Host on this PC. Others enter the address it shows under Server. To play over the internet, forward port 7777 (TCP and UDP) on your router and give friends your public address.

**Dedicated server.** On any Linux or Windows machine:

    dotnet run -c Release --project Server -- --port 7777
    # or
    docker build -f Server/Dockerfile -t ledgefall-server .
    docker run -d --restart unless-stopped -p 7777:7777/tcp -p 7777:7777/udp ledgefall-server

Open port 7777 for TCP and UDP. Options: `--port`, `--max-connections` (400), `--max-per-address` (8), `--max-connects` per address in ten seconds (30).

**What it costs.** The software is free, hosting may not be. A home PC or an existing server costs nothing extra. Some cloud companies have free tiers whose limits change, so check that UDP is allowed before relying on one. Ledgefall does not ship with a public server address.

## How a match works
1. Each client plays about half a ping ahead of the server and guesses the others' inputs.
2. The server waits up to 150 ms for a late input, then fixes the frame and sends it out.
3. If a guess was wrong the client rewinds and replays, usually within one displayed frame.
4. Every half second the server sends a checksum. A client that disagrees asks for the full state.

**Dropped players** keep their seat for 30 seconds. The AI plays for them after 1.5 seconds, and they rejoin mid-match.

**Versions.** Client and server compare a fingerprint of all gameplay data and a short reference match. A cosmetic update keeps old and new players together; a balance change needs everyone, and the server, on the same version.

**Security.** See [the baseline](Security/SECURITY_BASELINE.md). The server validates and size-limits every message, limits request rates and connections per address, and never trusts client results. Traffic is not encrypted: it carries only a display name, inputs and a temporary session key.
