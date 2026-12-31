using System;
using System.Threading;
using Ledgefall.Netcode;
using Ledgefall.Server;

var options = new ServerOptions { Log = m => Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss} {m}") };
if (int.TryParse(Environment.GetEnvironmentVariable("LEDGEFALL_PORT"), out int envPort)) options.Port = envPort;
for (int i = 0; i + 1 < args.Length; i += 2)
{
    if (!int.TryParse(args[i + 1], out int value)) { Console.Error.WriteLine($"{args[i]} needs a number."); return 1; }
    switch (args[i])
    {
        case "--port": options.Port = value; break;
        case "--max-connections": options.MaxConnections = value; break;
        case "--max-connects": options.MaxConnectsPerWindow = value; break;
        case "--max-per-address": options.MaxPerAddress = value; break;
        default: Console.Error.WriteLine($"Unknown option {args[i]}. Options: --port, --max-connections, --max-per-address, --max-connects"); return 1;
    }
}

using var server = new GameServer(options);
Console.WriteLine($"Ledgefall server on port {server.Port} (TCP and UDP). Protocol {Protocol.Version}, gameplay {Protocol.Fingerprint:X8}. Ctrl+C stops it.");
var stop = new ManualResetEventSlim();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; stop.Set(); };
AppDomain.CurrentDomain.ProcessExit += (_, _) => stop.Set();
while (!stop.IsSet)
{
    server.Poll();
    Thread.Sleep(1);
}
return 0;
