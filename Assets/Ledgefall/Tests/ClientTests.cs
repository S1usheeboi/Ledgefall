using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Ledgefall.Client;
using Ledgefall.Simulation;
using NUnit.Framework;

namespace Ledgefall.Tests
{
    public class ControllerTests
    {
        private static (InputHub, List<DeviceState>) Hub(params DeviceKind[] kinds)
        {
            var list = kinds.Select((k, i) => new DeviceState { Id = i + 1, Kind = k }).ToList();
            var hub = new InputHub(new Bindings());
            hub.Update(list);
            return (hub, list);
        }

        [Test] public void PadButtonsMapToActions()
        {
            var (hub, d) = Hub(DeviceKind.Pad);
            foreach (var (code, button) in new[] { (Code.PadSouth, Buttons.Jump), (Code.PadWest, Buttons.Light), (Code.PadNorth, Buttons.Heavy), (Code.PadEast, Buttons.Special), (Code.PadR1, Buttons.Shield), (Code.PadR2, Buttons.Shield), (Code.PadL1, Buttons.Grab) })
            {
                Array.Clear(d[0].Down, 0, d[0].Down.Length);
                d[0].Down[(int)code] = true;
                Assert.AreEqual(button, hub.Game(1).Buttons, code.ToString());
            }
        }

        [Test] public void StickHasDeadZoneAndFullRange()
        {
            var (hub, d) = Hub(DeviceKind.Pad);
            d[0].LX = 0.15f;
            Assert.AreEqual((sbyte)0, hub.Game(1).X);
            d[0].LX = 0.95f;
            Assert.AreEqual((sbyte)100, hub.Game(1).X);
            d[0].LX = 0.5f;
            Assert.Greater((int)hub.Game(1).X, 20);
            Assert.Less((int)hub.Game(1).X, 60);
        }

        [Test] public void RightStickThrowsAimedHeavies()
        {
            var (hub, d) = Hub(DeviceKind.Pad);
            d[0].RY = 1;
            Assert.IsTrue(hub.Game(1).Has(Buttons.Heavy));
            Assert.AreEqual((sbyte)100, hub.Game(1).Y);
        }

        [Test] public void RebindingSwapsInsteadOfLosingActions()
        {
            var b = new Bindings();
            b.Set(DeviceKind.Pad, GameAction.Jump, Code.PadWest);
            Assert.AreEqual(Code.PadWest, b.Get(DeviceKind.Pad, GameAction.Jump));
            Assert.AreEqual(Code.PadSouth, b.Get(DeviceKind.Pad, GameAction.Light));
        }

        [Test] public void DevicesStayIndependent()
        {
            var (hub, d) = Hub(DeviceKind.Pad, DeviceKind.Pad, DeviceKind.KeysLeft, DeviceKind.KeysRight);
            d[1].Down[(int)Code.PadSouth] = true;
            d[2].Down[(int)Code.F] = d[3].Down[(int)Code.F] = true;
            Assert.AreEqual(Buttons.None, hub.Game(1).Buttons);
            Assert.AreEqual(Buttons.Jump, hub.Game(2).Buttons);
            Assert.AreEqual(Buttons.Light, hub.Game(3).Buttons);
            Assert.AreEqual(Buttons.None, hub.Game(4).Buttons);
        }

        [Test] public void HotPluggingWhileHoldingAButtonDoesNothing()
        {
            var (hub, d) = Hub();
            var pad = new DeviceState { Id = 9, Kind = DeviceKind.Pad };
            pad.Down[(int)Code.PadSouth] = true;
            d.Add(pad);
            hub.Update(d);
            Assert.AreEqual(0, hub.Navs.Count);
            d.Clear();
            hub.Update(d);
            Assert.IsFalse(hub.Connected(9));
            Assert.AreEqual(Buttons.None, hub.Game(9).Buttons);
        }

        [Test] public void TapsBetweenTicksAreNotLost()
        {
            var d = new DeviceState { Id = 1, Kind = DeviceKind.Pad };
            d.Sample(Code.PadSouth, true, true);   // Pressed on one rendered frame...
            d.Sample(Code.PadSouth, false, false); // ...and released on the next, before any tick.
            d.Commit();
            Assert.IsTrue(d.Down[(int)Code.PadSouth]);
            d.Commit();
            Assert.IsFalse(d.Down[(int)Code.PadSouth]);
        }

        [Test] public void LabelsFollowTheController()
        {
            Assert.AreEqual("A", Bindings.Label(Code.PadSouth, "xbox"));
            Assert.AreEqual("Cross", Bindings.Label(Code.PadSouth, "playstation"));
        }
    }

    /// <summary>The ways a controller used to stop moving its fighter.</summary>
    public class ControllerRecoveryTests
    {
        private static InputHub Hub(params DeviceState[] d) { var h = new InputHub(new Bindings()); h.Update(d.ToList()); return h; }
        private static DeviceState Pad(int id) => new DeviceState { Id = id, Kind = DeviceKind.Pad };

        private static MatchScreen Versus(AppDriver a, params int[] devices)
        {
            var s = new MatchSetup { Stage = 1, Cpus = devices.Length == 1 ? 1 : 0, CpuLevel = 1 };
            for (int i = 0; i < devices.Length; i++) s.Seats[i] = new Seat { Device = devices[i], Fighter = i, Team = i };
            var m = new MatchScreen(s);
            a.App.Push(m);
            a.Run(World.IntroFrames + 5);
            return m;
        }

        [Test] public void TheStickIsTheDefaultAndBeatsTheDpad()
        {
            var b = new Bindings();
            Assert.AreEqual(Code.StickLeft, b.Get(DeviceKind.Pad, GameAction.Left));
            var p = Pad(1);
            var hub = Hub(p);
            p.Down[(int)Code.PadUp] = true; // A worn or misread D-pad used to silence the stick.
            p.LX = -1;
            Assert.AreEqual((sbyte)-100, hub.Game(1).X);
            Assert.AreEqual((sbyte)0, hub.Game(1).Y);
            p.LX = 0;
            Assert.AreEqual((sbyte)100, hub.Game(1).Y, "the D-pad still works by itself");
        }

        [Test] public void AGhostControllerCannotTakeOver()
        {
            var ghost = Pad(1); var real = Pad(2);
            ghost.LX = -1; ghost.LY = -1; ghost.Down[(int)Code.PadWest] = true; // Reported for ever by some adapters.
            var hub = Hub(ghost, real);
            for (int i = 0; i < 90; i++) hub.Update(new List<DeviceState> { ghost, real });
            Assert.AreEqual(default(InputFrame), hub.Game(1));
            Assert.AreEqual(0, hub.Navs.Count);
            real.LX = 1;
            hub.Update(new List<DeviceState> { ghost, real });
            Assert.AreEqual((sbyte)100, hub.Game(2).X);
            Assert.AreEqual(2, hub.LastDevice);
        }

        [Test] public void AStickHeldWhilePluggingInWorksOnceItMoves()
        {
            var p = Pad(1); p.LX = 0.9f;
            var hub = Hub(p);
            p.LX = 0.5f;
            hub.Update(new List<DeviceState> { p });
            Assert.Greater((int)hub.Game(1).X, 20);
        }

        [Test] public void AShortDropoutNeverGivesTheSeatAway()
        {
            using (var a = new AppDriver(3, false))
            {
                var m = Versus(a, 10, 11); // Pad 12 is listed, but nobody holds it.
                var mine = a.Dev(11);
                a.Devices.Remove(mine);
                a.Run(5);
                Assert.IsTrue(a.App.Top is UnpluggedScreen);
                a.Devices.Add(mine);
                a.Run(3);
                Assert.IsTrue(a.App.Top is MatchScreen);
                int x = m.World.Fighters[1].X;
                mine.LX = -1;
                a.Run(40);
                Assert.Less(m.World.Fighters[1].X, x - 1500);
            }
        }

        [Test] public void AControllerThatReturnsUnderANewNumberIsRecognised()
        {
            using (var a = new AppDriver(2, false))
            {
                var m = Versus(a, 10, 11);
                a.Devices.Remove(a.Dev(11));
                a.Run(5);
                var back = a.AddPad(77);
                a.Run(3);
                Assert.IsTrue(a.App.Top is MatchScreen);
                int x = m.World.Fighters[1].X;
                back.LX = -1;
                a.Run(40);
                Assert.Less(m.World.Fighters[1].X, x - 1500);
            }
        }

        [Test] public void OnePlayerCanSwitchDevicesAtAnyMoment()
        {
            using (var a = new AppDriver(2))
            {
                var m = Versus(a, 1); // Joined with the keyboard, then picked up a controller.
                int x = m.World.Fighters[0].X;
                a.Dev(11).LX = -1;
                a.Run(20);
                Assert.Less(m.World.Fighters[0].X, x - 500);
                a.Devices.RemoveAll(d => d.Id == 11);
                a.Run(5);
                Assert.IsTrue(a.App.Top is MatchScreen);
            }
        }

        [Test] public void AnHourOfStickMovementNeverStops()
        {
            using (var a = new AppDriver(1, false))
            {
                var s = new MatchSetup { Kind = SetupKind.Training, Cpus = 1, Stage = 4 };
                s.Seats[0] = new Seat { Device = 10, Fighter = 0 };
                var m = new MatchScreen(s);
                a.App.Push(m);
                a.Run(World.IntroFrames + 5);
                var random = new Random(3);
                var p = a.Dev(10);
                for (int round = 0; round < 1200; round++)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        p.LX = (float)random.NextDouble() * 2 - 1; p.LY = (float)random.NextDouble() * 2 - 1;
                        p.Down[(int)Code.PadSouth] = random.Next(3) == 0; p.Down[(int)Code.PadWest] = random.Next(3) == 0; p.Down[(int)Code.PadR2] = random.Next(6) == 0; p.Down[(int)Code.PadEast] = random.Next(8) == 0;
                        a.Run(30);
                    }
                    Array.Clear(p.Down, 0, p.Down.Length);
                    p.LX = p.LY = 0;
                    var f = m.World.Fighters[0];
                    for (int i = 0; i < 600 && !(f.State == FState.Ground && f.VX == 0); i++) { a.Run(1); if (f.State == FState.Ledge) p.LY = 1; else p.LY = 0; }
                    p.LY = 0;
                    int dir = f.X > 0 ? -1 : 1, from = f.X;
                    p.LX = dir;
                    a.Run(25);
                    Assert.Greater((f.X - from) * dir, 400, "round " + round + " state " + f.State);
                    p.LX = 0;
                    a.Run(20);
                }
            }
        }

        [Test] public void ADiagonalStickStillRuns()
        {
            var w = new World(new MatchConfig { Stage = 1, Slots = { [0] = new SlotConfig { Active = true }, [1] = new SlotConfig { Active = true, Team = 1 } } });
            var idle = new InputFrame[4];
            for (int i = 0; i < World.IntroFrames + 2; i++) w.Step(idle);
            idle[0] = new InputFrame(82, -56, Buttons.None);
            int x = w.Fighters[0].X;
            for (int i = 0; i < 30; i++) w.Step(idle);
            Assert.Greater(w.Fighters[0].X, x + 2000);
        }
    }

    public class FighterHubTests
    {
        private static World Finished(MatchMode mode, int winner, bool cpuFoe, int level = 4, int me = 0)
        {
            var c = new MatchConfig { Mode = mode };
            c.Slots[0] = new SlotConfig { Active = true, Team = 0 };
            c.Slots[1] = new SlotConfig { Active = true, Cpu = cpuFoe, CpuLevel = level, Team = 1 };
            return new World(c) { Phase = Phase.Finished, WinnerTeam = winner };
        }

        [Test] public void OnlyWinningEarnsPoints()
        {
            Assert.AreEqual(50 + 15 * 4, Wallet.Reward(Finished(MatchMode.Stock, 0, true), -1, false));
            Assert.AreEqual(50 + 15 * 9, Wallet.Reward(Finished(MatchMode.Stock, 0, true, 9), -1, false));
            Assert.AreEqual(0, Wallet.Reward(Finished(MatchMode.Stock, 1, true), -1, false));
            Assert.AreEqual(0, Wallet.Reward(Finished(MatchMode.Stock, -1, true), -1, false));
            Assert.AreEqual(0, Wallet.Reward(Finished(MatchMode.Training, 0, true), -1, false));
            Assert.AreEqual(Wallet.OnlineWin, Wallet.Reward(Finished(MatchMode.Stock, 1, false), 1, false));
            Assert.AreEqual(0, Wallet.Reward(Finished(MatchMode.Stock, 1, false), 0, false), "the loser online gets nothing");
        }

        [Test] public void BuyingTakesPointsOnceAndNeverGoesNegative()
        {
            var s = new SaveData();
            int maren = Content.FighterIndex("maren"), price = Content.Fighters[maren].Price;
            Assert.IsTrue(Wallet.Owns(s, 0) && !Wallet.Owns(s, maren));
            s.Points = price - 1;
            Assert.IsFalse(Wallet.Buy(s, maren));
            s.Points = price + 5;
            Assert.IsTrue(Wallet.Buy(s, maren));
            Assert.IsFalse(Wallet.Buy(s, maren));
            Assert.AreEqual(5, s.Points);
            var t = SaveData.Parse(s.Serialize());
            Assert.AreEqual(5, t.Points);
            Assert.IsTrue(Wallet.Owns(t, maren));
        }

        [Test] public void OddSaveValuesAreHarmless()
        {
            var s = SaveData.Parse("format=2\npoints=-50\nowned.nobody=1\n");
            Assert.AreEqual(0, s.Points);
            Assert.IsTrue(s.Serialize().Contains("owned.nobody=1"));
            Assert.AreEqual(Wallet.Most, SaveData.Parse("points=2000000000").Points);
            Assert.AreEqual(0, SaveData.Parse("points=99999999999999").Points);
        }

        [Test] public void OldSavesMoveFromTheDpadToTheStick()
        {
            var old = SaveData.Parse("format=1\nbind.Pad.Up=PadUp\nbind.Pad.Down=PadDown\nbind.Pad.Left=PadLeft\nbind.Pad.Right=PadRight\nbind.Pad.Jump=PadNorth\n");
            Assert.AreEqual(Code.StickUp, old.Bindings.Get(DeviceKind.Pad, GameAction.Up));
            Assert.AreEqual(Code.StickRight, old.Bindings.Get(DeviceKind.Pad, GameAction.Right));
            Assert.AreEqual(Code.PadNorth, old.Bindings.Get(DeviceKind.Pad, GameAction.Jump));
            var chosen = SaveData.Parse("format=2\nbind.Pad.Up=PadUp\nbind.Pad.Down=PadDown\nbind.Pad.Left=PadLeft\nbind.Pad.Right=PadRight\n");
            Assert.AreEqual(Code.PadUp, chosen.Bindings.Get(DeviceKind.Pad, GameAction.Up), "a later choice is respected");
        }

        [Test] public void RecruitingThroughTheMenuUnlocksTheFighter()
        {
            using (var a = new AppDriver(1))
            {
                a.App.Save.Points = 350;
                a.Tap(10, Code.PadDown, Code.PadSouth);
                var hub = a.App.Top as HubScreen;
                Assert.IsNotNull(hub);
                int who = hub.Selected;
                Assert.AreEqual("maren", Content.Fighters[who].Id);
                a.Tap(10, Code.PadSouth, Code.PadSouth);
                Assert.IsTrue(Wallet.Owns(a.App.Save, who));
                Assert.AreEqual(50, a.App.Save.Points);
                Assert.IsTrue(Wallet.Owns(SaveData.Load(Path.Combine(a.Platform.UserFolder, "save.txt")), who), "saved at once");
                a.Tap(10, Code.PadRight, Code.PadSouth);
                Assert.IsTrue(a.App.Top is HubScreen, "too expensive");
                a.Tap(10, Code.PadWest);
                Assert.IsTrue(a.App.Top is MatchScreen m && m.World.Config.Mode == MatchMode.Training, "anyone can be tried");
            }
        }

        [Test] public void LockedFightersCannotBePicked()
        {
            using (var a = new AppDriver(1, false))
            {
                var s = new MatchSetup { Cpus = 1 };
                a.App.Push(new CharacterScreen(s));
                a.Tap(10, Code.PadSouth, Code.PadDown, Code.PadSouth);
                Assert.IsFalse(Wallet.Owns(a.App.Save, s.Seats[0].Fighter));
                Assert.IsFalse(s.Seats[0].Ready);
                a.Tap(10, Code.PadUp, Code.PadSouth);
                Assert.IsTrue(s.Seats[0].Ready);
            }
        }

        [Test] public void WinningAMatchPaysOutOnTheResultsScreen()
        {
            using (var a = new AppDriver(1))
            {
                var s = new MatchSetup { Stage = 1, Cpus = 1, CpuLevel = 3 };
                s.Rules.Stocks = 1;
                s.Seats[0] = new Seat { Device = 10 };
                var m = new MatchScreen(s);
                a.App.Push(m);
                a.Run(World.IntroFrames + 5);
                m.World.Fighters[1].Y = m.World.Stage.BlastBottom - 500; m.World.Fighters[1].OnPlatform = -1; m.World.Fighters[1].State = FState.Air;
                a.Run(200);
                Assert.IsTrue(a.App.Top is ResultsScreen);
                Assert.AreEqual(50 + 15 * 3, a.App.Save.Points);
                Assert.IsTrue(a.Shows("+95"));
            }
        }
    }

    public class SolidTests
    {
        [Test] public void EveryFighterMakesCleanMeshesInEveryPose()
        {
            var d = new DrawList();
            for (int i = 0; i < Content.Fighters.Count; i++)
                foreach (FState state in Enum.GetValues(typeof(FState)))
                {
                    d.Clear();
                    var f = new Fighter(0) { DefId = i, State = state, StateFrame = 9, OnPlatform = 0 };
                    FighterArt.Draw(d, i, i % 4, Pose.For(f, 3.3f, out _), 50, -80, 300, i % 2 == 0 ? 1 : -1, 3.3f, 0.2f, 2);
                    d.Build();
                    Check(d, Content.Fighters[i].Id + " " + state);
                }
        }

        [Test] public void EveryStageMakesCleanMeshes()
        {
            for (int stage = 0; stage < Content.Stages.Count; stage++)
                using (var a = new AppDriver(1))
                {
                    var s = new MatchSetup { Stage = stage, Cpus = 3, CpuLevel = 9 };
                    s.Seats[0] = new Seat { Device = 10 };
                    a.App.Push(new MatchScreen(s));
                    for (int i = 0; i < 20; i++) { a.Run(40); Check(a.Draw(), "stage " + stage); }
                }
        }

        private static void Check(DrawList d, string what)
        {
            int verts = 0, indices = 0;
            foreach (var c in d.Commands.Where(c => c.Shape == Shape.Mesh))
            {
                Assert.AreEqual(verts, c.VertStart, what); Assert.AreEqual(indices, c.IndexStart, what);
                verts += c.VertCount; indices += c.IndexCount;
                for (int i = c.IndexStart; i < c.IndexStart + c.IndexCount; i++) if (d.Indices[i] < 0 || d.Indices[i] >= c.VertCount) Assert.Fail("index out of range: " + what);
            }
            Assert.AreEqual(d.VertCount, verts, what); Assert.AreEqual(d.IndexCount, indices, what);
            for (int i = 0; i < verts; i++)
            {
                var v = d.Verts[i];
                float sum = v.X + v.Y + v.Z + v.NX + v.NY + v.NZ + v.R + v.G + v.B + v.A;
                if (float.IsNaN(sum) || float.IsInfinity(sum) || v.Z < 0 || v.Z > 1) Assert.Fail("bad corner in " + what);
            }
        }
    }

    public class SaveTests
    {
        [Test] public void SettingsSurviveARoundTrip()
        {
            var s = new SaveData { PlayerName = "Ana", MusicVolume = 5, BestWaveCoop = 12, Fullscreen = false };
            s.Cleared.Add("coop3");
            s.Bindings.Set(DeviceKind.Pad, GameAction.Jump, Code.PadNorth);
            var t = SaveData.Parse(s.Serialize());
            Assert.AreEqual("Ana", t.PlayerName);
            Assert.AreEqual(5, t.MusicVolume);
            Assert.AreEqual(12, t.BestWaveCoop);
            Assert.IsFalse(t.Fullscreen);
            Assert.IsTrue(t.Cleared.Contains("coop3"));
            Assert.AreEqual(Code.PadNorth, t.Bindings.Get(DeviceKind.Pad, GameAction.Jump));
        }

        [Test] public void UnknownKeysAreKeptAndBadValuesIgnored()
        {
            var s = SaveData.Parse("format=1\nfuture.setting=hello\nvolume.music=loud\nport=99999999\nbind.Pad.Jump=Banana\n");
            Assert.IsTrue(s.Serialize().Contains("future.setting=hello"));
            Assert.AreEqual(60, s.MusicVolume);
            Assert.AreEqual(Code.PadSouth, s.Bindings.Get(DeviceKind.Pad, GameAction.Jump));
        }

        [Test] public void DamagedSaveFallsBackToBackup()
        {
            using (var p = new FakePlatform())
            {
                string path = Path.Combine(p.UserFolder, "save.txt");
                new SaveData { PlayerName = "First" }.Save(path);
                new SaveData { PlayerName = "Second" }.Save(path);
                File.WriteAllText(path, "");
                Assert.AreEqual("First", SaveData.Load(path).PlayerName);
            }
        }
    }

    public class UpdateTests
    {
        [TestCase("1.0.0", "1.0.1", -1)] [TestCase("1.9.0", "1.10.0", -1)] [TestCase("v2.0.0", "1.99.99", 1)] [TestCase("1.2.0-beta", "1.2.0", -1)] [TestCase("1.2.3", "v1.2.3", 0)]
        public void VersionsCompare(string a, string b, int expected)
        {
            SemVer x, y;
            Assert.IsTrue(SemVer.TryParse(a, out x) && SemVer.TryParse(b, out y) && Math.Sign(x.CompareTo(y)) == expected);
        }

        private sealed class FakeGitHub : HttpMessageHandler
        {
            public readonly Dictionary<string, byte[]> Files = new Dictionary<string, byte[]>();
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) =>
                Task.FromResult(Files.TryGetValue(r.RequestUri.ToString(), out var b) ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(b) } : new HttpResponseMessage(HttpStatusCode.NotFound));
        }

        private sealed class Lab : IDisposable
        {
            public readonly string Root = Path.Combine(Path.GetTempPath(), "ledgefall-upd-" + Guid.NewGuid().ToString("N"));
            public readonly FakeGitHub Web = new FakeGitHub();
            public string Install => Path.Combine(Root, "install");
            public UpdateService Service;
            private static readonly RSA Key = RSA.Create(2048), Stranger = RSA.Create(2048);

            public Lab(string version, bool damage = false, string extraEntry = null, bool forged = false, string packageVersion = null)
            {
                Build(Install, "old", "Ledgefall.exe", "Data/old.dat");
                File.WriteAllText(Path.Combine(Install, "my-notes.txt"), "mine");
                string fresh = Path.Combine(Root, "fresh"), zip = Path.Combine(Root, "r.zip"), name = UpdateService.AssetPrefix + "v" + (packageVersion ?? version) + ".zip";
                Build(fresh, "new", "Ledgefall.exe", "Data/new.dat");
                ZipFile.CreateFromDirectory(fresh, zip);
                if (extraEntry != null) using (var z = ZipFile.Open(zip, ZipArchiveMode.Update)) using (var w = new StreamWriter(z.CreateEntry(extraEntry).Open())) w.Write("evil");
                string hash = UpdateInstaller.Sha256(zip), dl = "https://github.com/me/game/releases/download/v" + version + "/";
                var bytes = File.ReadAllBytes(zip);
                if (damage) bytes[bytes.Length / 2] ^= 1;
                Web.Files[dl + name] = bytes;
                var sums = System.Text.Encoding.UTF8.GetBytes(hash + "  " + name + "\n");
                Web.Files[dl + UpdateService.SumsAsset] = sums;
                Web.Files[dl + UpdateService.SignatureAsset] = System.Text.Encoding.UTF8.GetBytes(ReleaseSignature.Sign(sums, (forged ? Stranger : Key).ExportParameters(true)));
                Web.Files["https://api.github.com/repos/me/game/releases/latest"] = System.Text.Encoding.UTF8.GetBytes(
                    "{\"tag_name\":\"v" + version + "\",\"draft\":false,\"prerelease\":false,\"html_url\":\"https://github.com/me/game/releases/v\",\"body\":\"Line one\\nLine \\u0032\",\"assets\":[{\"name\":\"" + name + "\",\"browser_download_url\":\"" + dl + name + "\"},{\"name\":\"" + UpdateService.SumsAsset + "\",\"browser_download_url\":\"" + dl + UpdateService.SumsAsset + "\"},{\"name\":\"" + UpdateService.SignatureAsset + "\",\"browser_download_url\":\"" + dl + UpdateService.SignatureAsset + "\"}]}");
                Service = new UpdateService("me/game", "1.0.0", Path.Combine(Root, "updates"), Web, Convert.ToBase64String(Key.ExportParameters(false).Modulus), Convert.ToBase64String(Key.ExportParameters(false).Exponent));
            }

            private static void Build(string folder, string text, params string[] files)
            {
                foreach (string f in files) { string p = Path.Combine(folder, f); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, text); }
                UpdateInstaller.WriteManifest(folder);
            }

            public void Dispose() => Directory.Delete(Root, true);
        }

        [Test] public void UpdateDownloadsVerifiesAndInstalls()
        {
            using (var lab = new Lab("1.1.0"))
            {
                lab.Service.CheckAsync().Wait();
                Assert.AreEqual(UpdateState.Available, lab.Service.State);
                Assert.AreEqual("Line one\nLine 2", lab.Service.Notes);
                lab.Service.DownloadAsync().Wait();
                Assert.AreEqual(UpdateState.Ready, lab.Service.State, lab.Service.Message);
                UpdateInstaller.Swap(lab.Service.StagedFolder, lab.Install, lab.Service.BackupFolder);
                Assert.AreEqual("new", File.ReadAllText(Path.Combine(lab.Install, "Ledgefall.exe")));
                Assert.IsFalse(File.Exists(Path.Combine(lab.Install, "Data/old.dat")), "files dropped by the new version should go");
                Assert.AreEqual("mine", File.ReadAllText(Path.Combine(lab.Install, "my-notes.txt")));
            }
        }

        [Test] public void AMacIsSentToTheReleasePage()
        {
            using (var lab = new Lab("1.1.0"))
            {
                lab.Service.SelfInstall = false;
                lab.Service.CheckAsync().Wait();
                Assert.AreEqual(UpdateState.Available, lab.Service.State);
                Assert.IsFalse(lab.Service.CanInstall, "a Mac must never be offered the Windows program");
                Assert.AreEqual("https://github.com/me/game/releases/latest", lab.Service.PageUrl);
            }
        }

        [Test] public void AMacDownloadBesideTheWindowsOneIsIgnoredByWindows()
        {
            string win = UpdateService.AssetPrefix + "v2.0.0.zip", mac = UpdateService.MacAssetPrefix + "v2.0.0.zip", one = new string('a', 64), two = new string('b', 64);
            Assert.AreEqual(one, UpdateInstaller.FindHash(one + "  " + win + "\n" + two + "  " + mac + "\n", win));
            Assert.AreEqual(two, UpdateInstaller.FindHash(one + "  " + win + "\n" + two + "  " + mac + "\n", mac));
        }

        [Test] public void TheMacZipMarksProgramsAsPrograms()
        {
            string root = Path.Combine(Path.GetTempPath(), "ledgefall-mac-" + Guid.NewGuid().ToString("N")), app = Path.Combine(root, "Ledgefall.app"), zip = Path.Combine(root, "m.zip");
            try
            {
                Directory.CreateDirectory(Path.Combine(app, "Contents/MacOS"));
                File.WriteAllBytes(Path.Combine(app, "Contents/MacOS/Ledgefall"), new byte[] { 0xCA, 0xFE, 0xBA, 0xBE, 0, 0, 0, 2 });
                File.WriteAllText(Path.Combine(app, "Contents/Info.plist"), "<plist/>");
                MacPackage.Zip(app, zip);
                using (var z = ZipFile.OpenRead(zip))
                {
                    Assert.AreEqual(2, z.Entries.Count);
                    Assert.AreEqual(0x81ED, z.GetEntry("Ledgefall.app/Contents/MacOS/Ledgefall").ExternalAttributes >> 16 & 0xFFFF);
                    Assert.AreEqual(0x81A4, z.GetEntry("Ledgefall.app/Contents/Info.plist").ExternalAttributes >> 16 & 0xFFFF);
                }
                var raw = File.ReadAllBytes(zip);
                int at = (int)BitConverter.ToUInt32(raw, raw.Length - 6);
                Assert.AreEqual((byte)3, raw[at + 5], "must say it was made on Unix, or macOS ignores the marks");
            }
            finally { Directory.Delete(root, true); }
        }

        [Test] public void DamagedDownloadIsRejected()
        {
            using (var lab = new Lab("1.1.0", damage: true))
            {
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                Assert.AreEqual(UpdateState.Failed, lab.Service.State);
                Assert.IsFalse(Directory.Exists(lab.Service.StagedFolder));
            }
        }

        [Test] public void ReleaseSignedByAStrangerIsRejected()
        {
            using (var lab = new Lab("1.1.0", forged: true))
            {
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                Assert.AreEqual(UpdateState.Failed, lab.Service.State);
                Assert.IsTrue(lab.Service.Message.Contains("not signed"));
                Assert.IsFalse(Directory.Exists(lab.Service.StagedFolder));
            }
        }

        [Test] public void ShortSigningKeysAreRejected()
        {
            var data = new byte[] { 1, 2, 3 };
            foreach (int bits in new[] { 1024, 2048 })
                using (var rsa = new RSACryptoServiceProvider(bits))
                {
                    var k = rsa.ExportParameters(true);
                    Assert.AreEqual(bits, k.Modulus.Length * 8);
                    bool accepted = ReleaseSignature.Verify(data, ReleaseSignature.Sign(data, k), Convert.ToBase64String(k.Modulus), Convert.ToBase64String(k.Exponent));
                    Assert.AreEqual(bits >= ReleaseSignature.MinimumBits, accepted);
                }
        }

        [Test] public void OldPackageUnderANewTagIsNotInstallable()
        {
            using (var lab = new Lab("1.1.0", packageVersion: "0.5.0"))
            {
                lab.Service.CheckAsync().Wait();
                Assert.IsFalse(lab.Service.CanInstall);
            }
        }

        [Test] public void MissingSignatureIsNotInstallable()
        {
            using (var lab = new Lab("1.1.0"))
            {
                string api = "https://api.github.com/repos/me/game/releases/latest";
                lab.Web.Files[api] = System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(lab.Web.Files[api]).Replace(".txt.sig", ".txt.old"));
                lab.Service.CheckAsync().Wait();
                Assert.IsFalse(lab.Service.CanInstall);
            }
        }

        [Test] public void UnlistedFilesInAPackageAreRefused()
        {
            using (var lab = new Lab("1.1.0", extraEntry: "Data/surprise.dll"))
            {
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                Assert.AreEqual(UpdateState.Failed, lab.Service.State);
                Assert.IsFalse(Directory.Exists(lab.Service.StagedFolder));
            }
        }

        [Test] public void InterruptedInstallLeavesTheOldGameWorking()
        {
            using (var lab = new Lab("1.1.0"))
            {
                // Power loss during the slow copy: half of the new files sit in the side folder.
                string side = Path.Combine(lab.Install, UpdateInstaller.NewFolder);
                Directory.CreateDirectory(side);
                File.WriteAllText(Path.Combine(side, "Ledgefall.exe"), "half");
                Assert.AreEqual(0, UpdateInstaller.Verify(lab.Install).Count);
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                UpdateInstaller.Swap(lab.Service.StagedFolder, lab.Install, lab.Service.BackupFolder);
                Assert.AreEqual(0, UpdateInstaller.Verify(lab.Install).Count);
                Assert.IsFalse(Directory.Exists(side));
            }
        }

        [Test] public void ChangedGameFilesAreDetected()
        {
            using (var lab = new Lab("1.1.0"))
            {
                Assert.AreEqual(0, UpdateInstaller.Verify(lab.Install).Count);
                File.AppendAllText(Path.Combine(lab.Install, "Data/old.dat"), "x");
                File.Delete(Path.Combine(lab.Install, "Ledgefall.exe"));
                Assert.AreEqual(2, UpdateInstaller.Verify(lab.Install).Count);
            }
        }

        [Test] public void ArchiveCannotWriteOutsideItsFolder()
        {
            using (var lab = new Lab("1.1.0", extraEntry: "../../escaped.txt"))
            {
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                Assert.AreEqual(UpdateState.Failed, lab.Service.State);
                Assert.IsFalse(File.Exists(Path.Combine(lab.Root, "escaped.txt")));
            }
        }

        [Test] public void FailedInstallRestoresTheOldVersion()
        {
            using (var lab = new Lab("1.1.0"))
            {
                lab.Service.CheckAsync().Wait();
                lab.Service.DownloadAsync().Wait();
                // A folder sitting where a new file must go makes the copy fail half way.
                Directory.CreateDirectory(Path.Combine(lab.Install, "Data/new.dat"));
                bool threw = false;
                try { UpdateInstaller.Swap(lab.Service.StagedFolder, lab.Install, lab.Service.BackupFolder); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { threw = true; }
                Assert.IsTrue(threw);
                Assert.AreEqual("old", File.ReadAllText(Path.Combine(lab.Install, "Ledgefall.exe")));
                Assert.AreEqual("old", File.ReadAllText(Path.Combine(lab.Install, "Data/old.dat")));
            }
        }

        [TestCase("1.0.0")] [TestCase("0.9.0")]
        public void SameOrOlderVersionsAreIgnored(string version)
        {
            using (var lab = new Lab(version)) { lab.Service.CheckAsync().Wait(); Assert.AreEqual(UpdateState.UpToDate, lab.Service.State); }
        }

        [Test] public void NoRepositoryMeansNoRequests()
        {
            var u = new UpdateService("", "1.0.0", Path.GetTempPath());
            u.CheckAsync().Wait();
            Assert.AreEqual(UpdateState.Off, u.State);
        }
    }

    public class ScreenTests
    {
        [Test] public void ControllerReachesAMatchAndBack()
        {
            using (var a = new AppDriver(2))
            {
                a.Tap(10, Code.PadSouth); // Play
                Assert.IsTrue(a.App.Top is PlayScreen);
                a.Tap(10, Code.PadSouth, Code.PadSouth); // Versus, choose fighters
                Assert.IsTrue(a.App.Top is CharacterScreen);
                a.Tap(10, Code.PadSouth); a.Tap(11, Code.PadSouth); // Both join
                a.Tap(10, Code.PadSouth); a.Tap(11, Code.PadSouth); // Both pick
                a.Tap(10, Code.PadSouth);
                Assert.IsTrue(a.App.Top is StageScreen);
                a.Tap(10, Code.PadSouth);
                var m = a.App.Top as MatchScreen;
                Assert.IsNotNull(m);
                a.Run(200);
                Assert.AreEqual(Phase.Play, m.World.Phase);
                a.Tap(11, Code.PadStart);
                Assert.IsTrue(a.App.Top is PauseScreen);
                int frame = m.World.Frame;
                a.Run(30);
                Assert.AreEqual(frame, m.World.Frame, "local pause must stop time");
                a.Tap(11, Code.PadEast);
                a.Run(5);
                Assert.Greater(m.World.Frame, frame);
            }
        }

        [Test] public void KeyboardAloneReachesTraining()
        {
            using (var a = new AppDriver(0))
            {
                a.Tap(1, Code.Space, Code.S, Code.S, Code.S, Code.S, Code.Space);
                Assert.IsTrue(a.App.Top is CharacterScreen);
                a.Tap(1, Code.D, Code.Space);
                var m = a.App.Top as MatchScreen;
                Assert.IsNotNull(m);
                Assert.AreEqual(MatchMode.Training, m.World.Config.Mode);
                Assert.AreEqual("bram", m.World.Fighters[0].Def.Id);
            }
        }

        [TestCase(2)] [TestCase(4)]
        public void EveryLocalPlayerControlsTheirOwnFighter(int players)
        {
            using (var a = new AppDriver(players, false))
            {
                var s = new MatchSetup { Stage = 1 };
                for (int i = 0; i < players; i++) s.Seats[i] = new Seat { Device = 10 + i, Fighter = i, Team = i };
                var m = new MatchScreen(s);
                a.App.Push(m);
                a.Run(World.IntroFrames + 5);
                for (int p = 0; p < players; p++)
                {
                    a.Dev(10 + p).Down[(int)Code.PadSouth] = true;
                    a.Run(8);
                    for (int o = 0; o < players; o++) Assert.AreEqual(o != p, m.World.Fighters[o].Grounded, "player " + p + " moved fighter " + o);
                    a.Dev(10 + p).Down[(int)Code.PadSouth] = false;
                    a.Run(80);
                }
            }
        }

        [Test] public void UnpluggedControllerPausesAndAnotherTakesOver()
        {
            using (var a = new AppDriver(2, false))
            {
                var s = new MatchSetup { Stage = 1 };
                for (int i = 0; i < 2; i++) s.Seats[i] = new Seat { Device = 10 + i, Fighter = i, Team = i };
                a.App.Push(new MatchScreen(s));
                a.Run(200);
                a.Devices.RemoveAt(1);
                a.Run(2);
                Assert.IsTrue(a.App.Top is UnpluggedScreen);
                a.AddPad(30);
                a.Run(2);
                a.Tap(30, Code.PadSouth);
                Assert.IsTrue(a.App.Top is MatchScreen);
                Assert.AreEqual(30, s.Seats[1].Device);
            }
        }

        [Test] public void RemappingThroughTheMenuWorks()
        {
            using (var a = new AppDriver(1))
            {
                a.App.Push(new ControlsScreen(DeviceKind.Pad));
                a.Tap(10, Code.PadDown, Code.PadDown, Code.PadDown, Code.PadDown, Code.PadDown, Code.PadSouth); // Jump row
                a.Run(10);
                a.Tap(10, Code.PadL2);
                Assert.AreEqual(Code.PadL2, a.App.Save.Bindings.Get(DeviceKind.Pad, GameAction.Jump));
            }
        }

        [Test] public void TutorialCanBeFinished()
        {
            using (var a = new AppDriver(1))
            {
                var t = new Tutorial(0, _ => "X");
                Assert.AreEqual(15, t.Steps.Count);
                var s = new MatchSetup { Kind = SetupKind.Tutorial, Cpus = 1, Stage = 4 };
                s.Seats[0] = new Seat { Device = 10 };
                a.App.Push(new MatchScreen(s));
                a.Run(World.IntroFrames);
                Assert.IsTrue(a.Shows("RUN"));
                a.Dev(10).LX = 1;
                a.Run(60);
                a.Dev(10).LX = 0;
                Assert.IsTrue(a.Shows("JUMP"));
            }
        }

        [Test] public void MatchEndsInResultsAndRematch()
        {
            using (var a = new AppDriver(1))
            {
                var s = new MatchSetup { Stage = 1, Cpus = 1, CpuLevel = 9 };
                s.Rules.Stocks = 1;
                s.Seats[0] = new Seat { Device = 10 };
                a.App.Push(new MatchScreen(s));
                for (int i = 0; i < 60 * 60 * 3 && a.App.Top is MatchScreen; i++) a.Run(1);
                Assert.IsTrue(a.App.Top is ResultsScreen);
                Assert.IsTrue(a.Shows("WINS"));
                a.Tap(10, Code.PadSouth);
                Assert.IsTrue(a.App.Top is MatchScreen);
            }
        }

        [Test] public void VersionShowsInMenusAndMatches()
        {
            using (var a = new AppDriver(1))
            {
                Assert.IsTrue(a.Shows("v1.0.0"));
                var s = new MatchSetup { Stage = 0, Cpus = 1 };
                s.Seats[0] = new Seat { Device = 10 };
                a.App.Push(new MatchScreen(s));
                a.Run(200);
                Assert.IsTrue(a.Shows("v1.0.0"));
                var c = a.Draw().Commands.Last(x => x.Text == "v1.0.0");
                Assert.IsTrue(c.X > 900 && c.Y < -500, "bottom right corner");
            }
        }

        [Test] public void EveryScreenDraws()
        {
            var setup = new MatchSetup();
            foreach (var make in new Func<Screen>[] { () => new PlayScreen(), () => new HubScreen(), () => new CoopScreen(true), () => new CoopScreen(false), () => new RulesScreen(setup), () => new CharacterScreen(setup), () => new StageScreen(setup), () => new OnlineScreen(), () => new SettingsScreen(), () => new AudioScreen(), () => new GraphicsScreen(), () => new ControlsScreen(DeviceKind.KeysLeft), () => new CreditsScreen(), () => new UpdateScreen(), () => new TextScreen("T", "h", "", 5, true, _ => { }) })
                using (var a = new AppDriver())
                {
                    var screen = make();
                    a.App.Push(screen);
                    a.Run(20);
                    Assert.Greater(a.Draw().Commands.Count, 5, screen.GetType().Name);
                    a.Tap(10, Code.PadDown, Code.PadUp, Code.PadRight);
                    a.Draw();
                }
        }
    }

    public class AudioTests
    {
        [Test] public void EverySoundIsAudibleAndUnclipped()
        {
            for (var s = Sfx.Move; s < Sfx.Total; s++) Check(Synth.Render(s), s.ToString());
            foreach (Music m in Enum.GetValues(typeof(Music))) Check(Synth.Render(m), m.ToString());
        }

        private static void Check(float[] data, string name)
        {
            float peak = 0;
            foreach (float v in data) { Assert.IsFalse(float.IsNaN(v), name); peak = Math.Max(peak, Math.Abs(v)); }
            Assert.Greater(peak, 0.05f, name);
            Assert.IsTrue(peak <= 1, name);
        }
    }
}
