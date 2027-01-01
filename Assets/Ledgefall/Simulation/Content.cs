using System.Collections.Generic;

namespace Ledgefall.Simulation
{
    /// <summary>
    /// All gameplay data. To add a fighter: add an entry here or in Recruits.cs, and a skin in Client/Rendering/Skins.cs at the same position.
    /// Hitbox columns: start, end, x, y, radius, damage, angle, base launch, launch growth per 100%.
    /// </summary>
    public static partial class Content
    {
        public static readonly List<ProjectileDef> Projectiles = new List<ProjectileDef>();
        public static readonly List<FighterDef> Fighters = new List<FighterDef>();
        public static readonly List<StageDef> Stages = new List<StageDef>();
        public static readonly List<ChallengeDef> Challenges = new List<ChallengeDef>();
        public static readonly int PlayableCount;

        static Content()
        {
            BuildStages();
            Fighters.Add(Kestra());
            Fighters.Add(Bram());
            Fighters.Add(Pip());
            Fighters.Add(Orla());
            Fighters.Add(Nimba());
            Fighters.Add(Sable());
            Fighters.Add(Maren());
            Fighters.Add(Cobb());
            Fighters.Add(Juno());
            Fighters.Add(Thistle());
            Fighters.Add(Moth());
            Fighters.Add(Oko());
            Fighters.Add(Digby());
            Fighters.Add(Glace());
            Fighters.Add(Rivet());
            Fighters.Add(Quill());
            PlayableCount = Fighters.Count;
            Fighters.Add(Drone());
            Fighters.Add(Brute());
            Fighters.Add(Warden());
            BuildChallenges();
        }

        public static int FighterIndex(string id) => Fighters.FindIndex(f => f.Id == id);

        private static MoveDef M(string name, MoveAnim anim, int total) => new MoveDef { Name = name, Anim = anim, Total = total };

        private static int Shot(ProjectileDef p) { Projectiles.Add(p); return Projectiles.Count - 1; }

        // Every fighter gets the same basic grab; reach and power vary.
        private static MoveDef GrabMove(int reach, int dmg, int angle, int kb, int growth) =>
            M("Grab", MoveAnim.Grab, 34).Hit(7, 9, reach, 1000, 380, dmg, angle, kb, growth).Throw();

        private static FighterDef Kestra()
        {
            int gust = Shot(new ProjectileDef { Name = "Gust Bolt", Radius = 320, SpeedX = 230, Life = 55, Damage = 6, Angle = 40, Base = 120, Growth = 60 });
            var f = new FighterDef { Id = "kestra", Name = "KESTRA", Title = "The Stormglass Duelist", Blurb = "All-rounder with a long saber. Space with the tip, answer pressure with Riposte." };
            f[MoveSlot.Jab] = M("Pommel Tap", MoveAnim.Punch, 18).Hit(4, 6, 900, 1100, 380, 4, 55, 105, 40);
            f[MoveSlot.SideLight] = M("Cross Cut", MoveAnim.SlashSide, 27).Hit(8, 10, 1100, 1000, 480, 7, 38, 130, 110);
            f[MoveSlot.UpLight] = M("Rising Edge", MoveAnim.SlashUp, 26).Hit(6, 10, 500, 1900, 620, 7, 86, 175, 85);
            f[MoveSlot.DownLight] = M("Low Sweep", MoveAnim.SlashDown, 24).Hit(5, 8, 1050, 300, 450, 6, 70, 145, 80);
            f[MoveSlot.SideHeavy] = M("Skybreaker", MoveAnim.SlashSide, 48).Charge(9).Hit(16, 19, 1300, 1000, 580, 14, 38, 195, 305);
            f[MoveSlot.UpHeavy] = M("Halo Arc", MoveAnim.SlashUp, 46).Charge(8).Hit(13, 18, 200, 2100, 850, 14, 88, 215, 310);
            f[MoveSlot.DownHeavy] = M("Split Current", MoveAnim.SlashDown, 44).Charge(7).Hit(11, 14, 1100, 350, 550, 12, 30, 190, 290).Hit(17, 20, -1100, 350, 550, 12, 30, 190, 290);
            f[MoveSlot.NeutralAir] = M("Pinwheel", MoveAnim.Spin, 34).Hit(6, 11, 650, 1000, 620, 7, 50, 140, 110).Hit(12, 17, -650, 1000, 620, 7, 50, 140, 110, 1);
            f[MoveSlot.ForwardAir] = M("Falcon Cut", MoveAnim.SlashSide, 34).Hit(9, 12, 1050, 1000, 540, 8, 42, 145, 150).Lag(11);
            f[MoveSlot.BackAir] = M("Reverse Cut", MoveAnim.Kick, 32).Hit(7, 10, -1100, 1000, 520, 11, 142, 165, 200).Lag(9);
            f[MoveSlot.UpAir] = M("Crescent", MoveAnim.SlashUp, 30).Hit(6, 10, 100, 2050, 620, 8, 82, 150, 130);
            f[MoveSlot.DownAir] = M("Plunge", MoveAnim.SlashDown, 40).Hit(11, 15, 100, -150, 480, 12, 275, 140, 180).Lag(15);
            f[MoveSlot.NeutralSpecial] = M("Gust Bolt", MoveAnim.Cast, 38).Shoot(14, gust);
            f[MoveSlot.SideSpecial] = M("Gale Lunge", MoveAnim.Dash, 42).Move(9, 380, 20).Move(18, 90, 0).Float(8, 20).Hit(10, 18, 900, 950, 520, 10, 45, 165, 160).Once();
            f[MoveSlot.UpSpecial] = M("Updraft Slash", MoveAnim.Rise, 40).Move(6, 110, 460).Hit(6, 9, 600, 1300, 600, 5, 84, 230, 30).Hit(12, 18, 400, 1700, 600, 6, 70, 180, 140, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Riposte", MoveAnim.Guard, 46).Counter(5, 26);
            f[MoveSlot.CounterHit] = M("Riposte Strike", MoveAnim.SlashSide, 30).Invuln(1, 12).Hit(5, 9, 1100, 1000, 800, 13, 40, 210, 250);
            f[MoveSlot.Grab] = GrabMove(850, 9, 45, 205, 110);
            return f;
        }

        private static FighterDef Bram()
        {
            int boulder = Shot(new ProjectileDef { Name = "Boulder", Radius = 480, SpeedX = 150, SpeedY = 190, Gravity = 11, Life = 90, Damage = 11, Angle = 50, Base = 165, Growth = 130, SpawnY = 1700 });
            int shock = Shot(new ProjectileDef { Name = "Shockwave", Radius = 420, SpeedX = 160, Life = 26, Damage = 8, Angle = 75, Base = 190, Growth = 80, Ground = true, SpawnX = 900, SpawnY = 350 });
            var f = new FighterDef
            {
                Id = "bram", Name = "BRAM", Title = "The Quarry Golem", Blurb = "Super-heavyweight. Slow, but heavies shrug off weak hits and end stocks early.",
                Weight = 134, RunSpeed = 118, GroundAccel = 13, AirSpeed = 92, AirAccel = 7, Gravity = 19, FallSpeed = 225, FastFall = 310, JumpSpeed = 335, DoubleJumpSpeed = 325, HalfWidth = 560, Height = 2150
            };
            f[MoveSlot.Jab] = M("Knuckle", MoveAnim.Punch, 24).Hit(6, 8, 1100, 1250, 480, 6, 50, 130, 60);
            f[MoveSlot.SideLight] = M("Backhand", MoveAnim.Punch, 34).Hit(9, 12, 1350, 1200, 620, 11, 38, 155, 160);
            f[MoveSlot.UpLight] = M("Headbutt", MoveAnim.SlashUp, 32).Hit(8, 12, 200, 2350, 650, 10, 88, 190, 115);
            f[MoveSlot.DownLight] = M("Stomp", MoveAnim.Slam, 30).Hit(8, 11, 850, 250, 550, 9, 78, 170, 90);
            f[MoveSlot.SideHeavy] = M("Landslide", MoveAnim.Slam, 60).Charge(14).Armor(8, 24, 12).Hit(22, 26, 1500, 1000, 800, 21, 38, 235, 390);
            f[MoveSlot.UpHeavy] = M("Eruption", MoveAnim.SlashUp, 56).Charge(12).Armor(8, 20, 12).Hit(18, 23, 100, 2600, 950, 19, 88, 245, 350);
            f[MoveSlot.DownHeavy] = M("Fault Line", MoveAnim.Slam, 56).Charge(11).Armor(6, 18, 12).Hit(17, 21, 1000, 300, 800, 17, 28, 220, 340).Hit(17, 21, -1000, 300, 800, 17, 28, 220, 340);
            f[MoveSlot.NeutralAir] = M("Tumble", MoveAnim.Spin, 38).Hit(8, 20, 0, 1050, 1050, 10, 48, 155, 130).Lag(10);
            f[MoveSlot.ForwardAir] = M("Hammerfall", MoveAnim.SlashDown, 46).Hit(15, 19, 1200, 1050, 680, 15, 310, 165, 215).Lag(16);
            f[MoveSlot.BackAir] = M("Mule Kick", MoveAnim.Kick, 38).Hit(10, 14, -1250, 1000, 620, 14, 142, 190, 235).Lag(12);
            f[MoveSlot.UpAir] = M("Skull Toss", MoveAnim.SlashUp, 38).Hit(10, 14, 0, 2450, 700, 12, 86, 180, 180).Lag(12);
            f[MoveSlot.DownAir] = M("Anvil Drop", MoveAnim.Slam, 50).Hit(16, 22, 0, -150, 700, 16, 272, 170, 210).Lag(20);
            f[MoveSlot.NeutralSpecial] = M("Boulder Toss", MoveAnim.Cast, 52).Armor(6, 22, 9).Shoot(22, boulder);
            f[MoveSlot.SideSpecial] = M("Bull Rush", MoveAnim.Dash, 58).Move(14, 260, 0).Move(34, 60, 0).Float(14, 34).Armor(12, 34, 14).Hit(15, 34, 850, 1050, 700, 14, 42, 200, 195).Once();
            f[MoveSlot.UpSpecial] = M("Geode Launch", MoveAnim.Rise, 46).Move(9, 90, 500).Armor(7, 14, 12).Hit(9, 18, 100, 1900, 850, 11, 80, 200, 160).Recovery();
            f[MoveSlot.DownSpecial] = M("Quake", MoveAnim.Slam, 58).Move(12, 0, -300).Hit(18, 22, 0, 250, 900, 12, 80, 210, 130).Shoot(20, shock, 2);
            f[MoveSlot.Grab] = GrabMove(1050, 13, 42, 220, 160);
            return f;
        }

        private static FighterDef Pip()
        {
            int spark = Shot(new ProjectileDef { Name = "Spark", Radius = 220, SpeedX = 330, Life = 34, Damage = 3, Angle = 60, Base = 70, Growth = 15 });
            var f = new FighterDef
            {
                Id = "pip", Name = "PIP", Title = "The Live Wire", Blurb = "Fastest feet in the sky. Rack up damage with quick strings, but one clean hit hurts.",
                Weight = 79, RunSpeed = 192, GroundAccel = 26, AirSpeed = 142, AirAccel = 12, Gravity = 19, FallSpeed = 220, FastFall = 320, JumpSpeed = 345, DoubleJumpSpeed = 330, HalfWidth = 320, Height = 1450
            };
            f[MoveSlot.Jab] = M("Zap Jab", MoveAnim.Punch, 14).Hit(3, 4, 780, 900, 330, 3, 60, 95, 30);
            f[MoveSlot.SideLight] = M("Quick Kick", MoveAnim.Kick, 21).Hit(5, 7, 920, 800, 440, 6, 40, 126, 104);
            f[MoveSlot.UpLight] = M("Flip Kick", MoveAnim.SlashUp, 21).Hit(4, 8, 250, 1600, 530, 6, 88, 165, 75);
            f[MoveSlot.DownLight] = M("Shin Spark", MoveAnim.Kick, 18).Hit(4, 6, 850, 250, 380, 5, 72, 135, 65);
            f[MoveSlot.SideHeavy] = M("Arc Punch", MoveAnim.Punch, 40).Charge(7).Hit(12, 15, 1080, 850, 560, 13, 38, 195, 312);
            f[MoveSlot.UpHeavy] = M("Tesla Coil", MoveAnim.SlashUp, 40).Charge(7).Hit(11, 14, 0, 1800, 700, 4, 90, 110, 20).Hit(16, 19, 0, 1950, 780, 10, 88, 200, 290, 1);
            f[MoveSlot.DownHeavy] = M("Breakspin", MoveAnim.Spin, 38).Charge(6).Hit(9, 12, 850, 300, 480, 11, 26, 180, 265).Hit(13, 16, -850, 300, 480, 11, 26, 180, 265);
            f[MoveSlot.NeutralAir] = M("Static Ball", MoveAnim.Spin, 28).Hit(4, 16, 0, 750, 780, 7, 45, 135, 105).Lag(5);
            f[MoveSlot.ForwardAir] = M("Bicycle", MoveAnim.Kick, 28).Hit(5, 6, 750, 750, 450, 2, 60, 80, 10).Hit(9, 10, 750, 750, 450, 2, 60, 80, 10, 1).Hit(13, 15, 800, 750, 520, 5, 42, 140, 150, 2).Lag(7);
            f[MoveSlot.BackAir] = M("Heel Snap", MoveAnim.Kick, 26).Hit(6, 9, -880, 750, 450, 9, 142, 155, 175).Lag(7);
            f[MoveSlot.UpAir] = M("Overhead Arc", MoveAnim.SlashUp, 24).Hit(4, 8, 0, 1700, 530, 6, 84, 140, 115).Lag(6);
            f[MoveSlot.DownAir] = M("Grounding Rod", MoveAnim.SlashDown, 34).Hit(9, 14, 0, -120, 400, 9, 278, 130, 150).Lag(12);
            f[MoveSlot.NeutralSpecial] = M("Spark Shot", MoveAnim.Cast, 24).Shoot(8, spark);
            f[MoveSlot.SideSpecial] = M("Blink Dash", MoveAnim.Dash, 36).Move(7, 520, 0).Move(14, 80, 0).Float(6, 16).Invuln(7, 12).Hit(8, 14, 200, 750, 560, 7, 62, 160, 95).Once();
            f[MoveSlot.UpSpecial] = M("Lightning Skip", MoveAnim.Rise, 36).Teleport(12, 4600).Invuln(8, 16).Float(1, 18).Hit(14, 18, 0, 750, 750, 6, 80, 155, 110).Recovery();
            f[MoveSlot.DownSpecial] = M("Discharge", MoveAnim.Cast, 40).Float(6, 14).Hit(10, 15, 0, 800, 1150, 9, 55, 185, 125).Once();
            f[MoveSlot.Grab] = GrabMove(720, 7, 60, 200, 85);
            return f;
        }

        private static FighterDef Orla()
        {
            int bubble = Shot(new ProjectileDef { Name = "Tide Orb", Radius = 420, SpeedX = 95, SpeedY = 12, Life = 105, Damage = 9, Angle = 55, Base = 145, Growth = 95, SpawnX = 950 });
            int wave = Shot(new ProjectileDef { Name = "Riptide", Radius = 450, SpeedX = 170, Life = 48, Damage = 8, Angle = 72, Base = 165, Growth = 85, Ground = true, SpawnX = 900, SpawnY = 400 });
            int buoy = Shot(new ProjectileDef { Name = "Lantern Buoy", Radius = 420, SpeedX = 0, Life = 240, Damage = 9, Angle = 85, Base = 190, Growth = 90, SpawnX = 0, SpawnY = 900 });
            var f = new FighterDef
            {
                Id = "orla", Name = "ORLA", Title = "The Lighthouse Keeper", Blurb = "Controls space with drifting orbs and planted buoys. Keep them out, then sink them.",
                Weight = 104, RunSpeed = 142, AirSpeed = 114, Gravity = 15, FallSpeed = 185, FastFall = 255, JumpSpeed = 312, DoubleJumpSpeed = 306, Height = 1850
            };
            f[MoveSlot.Jab] = M("Lantern Poke", MoveAnim.Punch, 20).Hit(4, 6, 1000, 1100, 420, 4, 50, 112, 48);
            f[MoveSlot.SideLight] = M("Staff Swing", MoveAnim.SlashSide, 30).Hit(7, 11, 1300, 1000, 620, 9, 38, 148, 135);
            f[MoveSlot.UpLight] = M("Beacon", MoveAnim.SlashUp, 28).Hit(7, 11, 100, 2150, 600, 7, 88, 180, 90);
            f[MoveSlot.DownLight] = M("Undertow", MoveAnim.SlashDown, 26).Hit(7, 10, 1150, 250, 430, 6, 66, 145, 75);
            f[MoveSlot.SideHeavy] = M("Breakwater", MoveAnim.SlashSide, 50).Charge(10).Hit(14, 18, 1500, 1000, 720, 17, 38, 210, 350);
            f[MoveSlot.UpHeavy] = M("Lighthouse", MoveAnim.SlashUp, 50).Charge(9).Hit(14, 24, 0, 2500, 700, 14, 89, 215, 305);
            f[MoveSlot.DownHeavy] = M("Whirlpool", MoveAnim.Spin, 48).Charge(8).Hit(13, 18, 0, 350, 1250, 12, 34, 195, 275);
            f[MoveSlot.NeutralAir] = M("Eddy", MoveAnim.Spin, 36).Hit(7, 9, 0, 950, 850, 3, 80, 80, 10).Hit(13, 17, 0, 950, 1000, 7, 48, 150, 125, 1).Lag(8);
            f[MoveSlot.ForwardAir] = M("Oar Swing", MoveAnim.SlashSide, 36).Hit(8, 12, 1250, 1000, 620, 10, 42, 155, 170).Lag(8);
            f[MoveSlot.BackAir] = M("Stern Check", MoveAnim.Kick, 34).Hit(9, 12, -1200, 1000, 520, 11, 142, 165, 195).Lag(10);
            f[MoveSlot.UpAir] = M("Spout", MoveAnim.SlashUp, 34).Hit(8, 14, 0, 2250, 560, 8, 88, 160, 135).Lag(8);
            f[MoveSlot.DownAir] = M("Anchor", MoveAnim.Slam, 44).Hit(13, 18, 0, -200, 520, 12, 275, 140, 175).Lag(16);
            f[MoveSlot.NeutralSpecial] = M("Tide Orb", MoveAnim.Cast, 40).Shoot(15, bubble);
            f[MoveSlot.SideSpecial] = M("Riptide", MoveAnim.Cast, 46).Shoot(17, wave).Once();
            f[MoveSlot.UpSpecial] = M("Geyser", MoveAnim.Rise, 44).Move(8, 50, 440).Hit(8, 11, 0, 300, 800, 4, 88, 200, 20).Hit(15, 22, 0, 900, 850, 6, 75, 175, 125, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Lantern Buoy", MoveAnim.Cast, 38).Shoot(16, buoy).Once();
            f[MoveSlot.Grab] = GrabMove(900, 8, 135, 215, 100);
            return f;
        }

        private static FighterDef Nimba()
        {
            int feather = Shot(new ProjectileDef { Name = "Feather", Radius = 230, SpeedX = 250, SpeedY = 0, Life = 28, Damage = 4, Angle = 50, Base = 95, Growth = 40 });
            var f = new FighterDef
            {
                Id = "nimba", Name = "NIMBA", Title = "The Kitewing", Blurb = "Four jumps and a glide. Nobody chases further off stage and makes it home.",
                Weight = 84, RunSpeed = 145, AirSpeed = 128, AirAccel = 11, Gravity = 12, FallSpeed = 140, FastFall = 235, JumpSpeed = 270, DoubleJumpSpeed = 250, AirJumps = 3, HalfWidth = 350, Height = 1600
            };
            f[MoveSlot.Jab] = M("Wing Flick", MoveAnim.Punch, 16).Hit(4, 5, 820, 950, 360, 3, 58, 100, 35);
            f[MoveSlot.SideLight] = M("Wing Sweep", MoveAnim.SlashSide, 25).Hit(7, 9, 1000, 900, 470, 7, 40, 133, 107);
            f[MoveSlot.UpLight] = M("Crest", MoveAnim.SlashUp, 24).Hit(5, 9, 200, 1800, 560, 6, 88, 170, 80);
            f[MoveSlot.DownLight] = M("Talon Rake", MoveAnim.Kick, 22).Hit(5, 7, 900, 250, 400, 6, 70, 140, 72);
            f[MoveSlot.SideHeavy] = M("Gale Force", MoveAnim.SlashSide, 45).Charge(9).Hit(14, 18, 1180, 900, 580, 13, 38, 192, 302);
            f[MoveSlot.UpHeavy] = M("Sunward", MoveAnim.SlashUp, 44).Charge(8).Hit(12, 17, 0, 1950, 780, 13, 89, 210, 300);
            f[MoveSlot.DownHeavy] = M("Downdraft", MoveAnim.Spin, 42).Charge(7).Hit(11, 15, 0, 300, 1050, 11, 30, 190, 275);
            f[MoveSlot.NeutralAir] = M("Barrel Roll", MoveAnim.Spin, 30).Hit(5, 14, 0, 850, 780, 7, 46, 140, 105).Lag(6);
            f[MoveSlot.ForwardAir] = M("Peck", MoveAnim.Kick, 28).Hit(7, 10, 950, 900, 480, 8, 42, 148, 150).Lag(7);
            f[MoveSlot.BackAir] = M("Tail Whip", MoveAnim.Kick, 30).Hit(7, 11, -980, 900, 520, 10, 142, 162, 190).Lag(8);
            f[MoveSlot.UpAir] = M("Updraft", MoveAnim.SlashUp, 26).Hit(5, 9, 0, 1850, 560, 7, 86, 150, 125).Lag(6);
            f[MoveSlot.DownAir] = M("Dive Peck", MoveAnim.SlashDown, 36).Hit(9, 14, 0, -150, 430, 10, 276, 132, 160).Lag(12);
            f[MoveSlot.NeutralSpecial] = M("Feather Fan", MoveAnim.Cast, 36).Shoot(12, feather, 3);
            f[MoveSlot.SideSpecial] = M("Swoop", MoveAnim.Dash, 44).Move(8, 300, -90).Move(18, 220, 170).Float(8, 26).Hit(11, 22, 500, 700, 460, 7, 55, 155, 120).Once();
            f[MoveSlot.UpSpecial] = M("Thermal", MoveAnim.Rise, 34).Move(7, 60, 400).Hit(7, 12, 0, 1300, 700, 5, 86, 175, 80).Recovery(false);
            f[MoveSlot.DownSpecial] = M("Meteor Talon", MoveAnim.Slam, 46).Move(10, 160, -330).Float(9, 28).Hit(11, 28, 250, 150, 480, 10, 62, 165, 145).Once();
            f[MoveSlot.Grab] = GrabMove(780, 7, 88, 225, 95);
            return f;
        }

        private static FighterDef Sable()
        {
            int hook = Shot(new ProjectileDef { Name = "Chain Hook", Radius = 280, SpeedX = 300, Life = 20, Damage = 5, Angle = 150, Base = 190, Growth = 10 });
            var f = new FighterDef
            {
                Id = "sable", Name = "SABLE", Title = "The Night Market Champion", Blurb = "Grappler. Hook them in, throw them out. Shields are an invitation.",
                Weight = 112, RunSpeed = 142, GroundAccel = 17, AirSpeed = 104, Gravity = 18, FallSpeed = 210, FastFall = 300, JumpSpeed = 330, DoubleJumpSpeed = 315, HalfWidth = 440, Height = 1900
            };
            f[MoveSlot.Jab] = M("Check", MoveAnim.Punch, 19).Hit(4, 6, 900, 1150, 400, 5, 52, 115, 45);
            f[MoveSlot.SideLight] = M("Elbow", MoveAnim.Punch, 28).Hit(8, 11, 1050, 1100, 520, 9, 38, 145, 135);
            f[MoveSlot.UpLight] = M("Uppercut", MoveAnim.SlashUp, 28).Hit(6, 10, 450, 1950, 580, 9, 86, 182, 100);
            f[MoveSlot.DownLight] = M("Leg Trip", MoveAnim.Kick, 26).Hit(6, 9, 1000, 250, 450, 7, 74, 150, 78);
            f[MoveSlot.SideHeavy] = M("Main Event", MoveAnim.Punch, 50).Charge(10).Hit(16, 20, 1250, 1100, 620, 17, 38, 210, 345);
            f[MoveSlot.UpHeavy] = M("Rafter Shaker", MoveAnim.SlashUp, 48).Charge(9).Hit(14, 18, 200, 2150, 760, 16, 88, 220, 320);
            f[MoveSlot.DownHeavy] = M("Canvas Slam", MoveAnim.Slam, 48).Charge(9).Hit(14, 18, 0, 300, 1150, 14, 32, 200, 295);
            f[MoveSlot.NeutralAir] = M("Body Press", MoveAnim.Slam, 36).Hit(7, 18, 100, 900, 750, 9, 46, 150, 125).Lag(9);
            f[MoveSlot.ForwardAir] = M("Dropkick", MoveAnim.Kick, 38).Hit(10, 15, 1050, 900, 520, 12, 40, 160, 185).Lag(12);
            f[MoveSlot.BackAir] = M("Back Elbow", MoveAnim.Kick, 30).Hit(7, 10, -980, 1100, 500, 12, 142, 172, 205).Lag(9);
            f[MoveSlot.UpAir] = M("Rising Knee", MoveAnim.SlashUp, 31).Hit(7, 11, 150, 2000, 560, 10, 84, 160, 150).Lag(9);
            f[MoveSlot.DownAir] = M("Double Stomp", MoveAnim.Slam, 42).Hit(12, 17, 0, -150, 520, 13, 274, 150, 190).Lag(15);
            f[MoveSlot.NeutralSpecial] = M("Chain Hook", MoveAnim.Cast, 40).Shoot(13, hook);
            f[MoveSlot.SideSpecial] = M("Lariat Grab", MoveAnim.Dash, 50).Move(12, 260, 0).Move(24, 50, 0).Float(12, 24).Hit(13, 24, 800, 1100, 480, 14, 52, 215, 165).Throw().Once();
            f[MoveSlot.UpSpecial] = M("Turnbuckle Leap", MoveAnim.Rise, 44).Move(8, 130, 465).Hit(9, 16, 300, 1700, 650, 10, 72, 190, 145).Recovery();
            f[MoveSlot.DownSpecial] = M("No Sell", MoveAnim.Guard, 50).Armor(4, 34, 99).Hit(26, 30, 700, 1000, 850, 15, 42, 205, 240);
            f[MoveSlot.Grab] = GrabMove(1000, 13, 48, 225, 150);
            return f;
        }

        // ---- Enemies for co-op and solo modes. They share the fighter code path. ----

        private static FighterDef Drone()
        {
            var f = new FighterDef { Id = "drone", Name = "DRONE", Title = "Scrap Scout", Playable = false, Weight = 60, RunSpeed = 105, AirSpeed = 90, HalfWidth = 320, Height = 1100, JumpSpeed = 310, Gravity = 15 };
            Fill(f, 4, 500, 700, 420, 110, 70, 1);
            return f;
        }

        private static FighterDef Brute()
        {
            var f = new FighterDef { Id = "brute", Name = "BRUTE", Title = "Scrap Hauler", Playable = false, Weight = 125, RunSpeed = 85, AirSpeed = 80, HalfWidth = 560, Height = 2100, Gravity = 19 };
            Fill(f, 9, 1050, 1100, 640, 160, 140, 2);
            return f;
        }

        private static FighterDef Warden()
        {
            int bolt = Shot(new ProjectileDef { Name = "Warden Bolt", Radius = 480, SpeedX = 170, Life = 90, Damage = 9, Angle = 45, Base = 170, Growth = 90, SpawnX = 1400, SpawnY = 1700 });
            var f = new FighterDef { Id = "warden", Name = "THE WARDEN", Title = "Keeper of the Ledge", Playable = false, Weight = 290, RunSpeed = 80, AirSpeed = 85, HalfWidth = 850, Height = 3200, Gravity = 17, JumpSpeed = 350, AirJumps = 2 };
            Fill(f, 13, 1700, 1500, 950, 200, 180, 3);
            foreach (var m in f.Moves) if (m != null && !m.Unblockable) m.Armor(1, m.Total, 9);
            f[MoveSlot.NeutralSpecial] = M("Warden Bolt", MoveAnim.Cast, 60).Shoot(30, bolt).Armor(1, 60, 9);
            return f;
        }

        /// <summary>Builds a full move set from a few numbers. <paramref name="slow"/> stretches wind-ups.</summary>
        private static void Fill(FighterDef f, int dmg, int reach, int mid, int r, int kb, int growth, int slow)
        {
            int s = slow * 5;
            MoveDef Basic(MoveAnim a, int x, int y, int angle, int scale) =>
                M("Strike", a, 28 + s * 2).Hit(8 + s, 12 + s, x, y, r, dmg * scale / 100, angle, kb, growth * scale / 100).Lag(10);
            f[MoveSlot.Jab] = Basic(MoveAnim.Punch, reach, mid, 45, 100);
            f[MoveSlot.SideLight] = Basic(MoveAnim.Punch, reach, mid, 40, 110);
            f[MoveSlot.UpLight] = Basic(MoveAnim.SlashUp, 0, f.Height + 200, 88, 100);
            f[MoveSlot.DownLight] = Basic(MoveAnim.Slam, reach, 250, 70, 100);
            f[MoveSlot.SideHeavy] = Basic(MoveAnim.Slam, reach, mid, 40, 160);
            f[MoveSlot.UpHeavy] = Basic(MoveAnim.SlashUp, 0, f.Height + 200, 88, 150);
            f[MoveSlot.DownHeavy] = Basic(MoveAnim.Slam, 0, 250, 40, 150);
            f[MoveSlot.NeutralAir] = Basic(MoveAnim.Spin, 0, mid, 50, 100);
            f[MoveSlot.ForwardAir] = Basic(MoveAnim.Punch, reach, mid, 45, 110);
            f[MoveSlot.BackAir] = Basic(MoveAnim.Kick, -reach, mid, 140, 110);
            f[MoveSlot.UpAir] = Basic(MoveAnim.SlashUp, 0, f.Height + 200, 86, 100);
            f[MoveSlot.DownAir] = Basic(MoveAnim.Slam, 0, -100, 280, 100);
            f[MoveSlot.NeutralSpecial] = Basic(MoveAnim.Punch, reach, mid, 45, 120);
            f[MoveSlot.SideSpecial] = M("Charge", MoveAnim.Dash, 50).Move(12, 210, 0).Move(28, 40, 0).Hit(13, 28, reach / 2, mid, r, dmg, 45, kb, growth).Once();
            f[MoveSlot.UpSpecial] = M("Boost", MoveAnim.Rise, 40).Move(8, 90, 430).Recovery();
            f[MoveSlot.DownSpecial] = Basic(MoveAnim.Slam, 0, 250, 80, 120);
            f[MoveSlot.Grab] = GrabMove(reach, dmg, 45, kb + 40, growth);
        }

        private static void BuildStages()
        {
            Stages.Add(new StageDef { Id = "terrace", Name = "SKYHOLD TERRACE", Blurb = "Three ledges over the cloud sea. The tournament standard." }
                .Solid(-8000, 8000, 0, -3000).Soft(-6000, -2700, 2700).Soft(2700, 6000, 2700).Soft(-1700, 1700, 5300));
            Stages.Add(new StageDef { Id = "flatiron", Name = "FLATIRON", Blurb = "One slab, no cover. Fundamentals only." }
                .Solid(-9000, 9000, 0, -2200));
            Stages.Add(new StageDef { Id = "driftyard", Name = "DRIFTYARD", Blurb = "A salvage barge with cranes that never stop moving." }
                .Solid(-7000, 7000, 0, -2400).Soft(-1700, 1700, 3000, 4300, 0, 720).Soft(-10800, -8300, 1300, 0, 1300, 540).Soft(8300, 10800, 1300, 0, 1300, 540, 270));
            Stages.Add(new StageDef { Id = "twinspires", Name = "TWIN SPIRES", Blurb = "Two towers and a long way down the middle.", SpawnX = new[] { -6000, 6000, -4200, 4200 } }
                .Solid(-9000, -2300, 0, -6000).Solid(2300, 9000, 0, -6000).Soft(-1800, 1800, 1700).Soft(-7300, -4300, 3100).Soft(4300, 7300, 3100));
            Stages.Add(new StageDef { Id = "gridroom", Name = "GRID ROOM", Blurb = "Measured floor for practice.", BlastLeft = -22000, BlastRight = 22000 }
                .Solid(-10000, 10000, 0, -3000).Soft(-1700, 1700, 2700));
        }

        private static void BuildChallenges()
        {
            string[] W(params string[] ids) => ids;
            Challenges.Add(new ChallengeDef { Name = "SCRAP PARADE", Blurb = "Clear three waves of drones.", TimeFrames = 60 * 120, Waves = new[] { W("drone", "drone"), W("drone", "drone", "drone"), W("drone", "drone", "drone", "drone") } });
            Challenges.Add(new ChallengeDef { Name = "HEAVY LIFTING", Blurb = "Two haulers. Neither likes being thrown.", TimeFrames = 60 * 120, Waves = new[] { W("brute"), W("brute", "brute") } });
            Challenges.Add(new ChallengeDef { Name = "MIRROR MATCH", Blurb = "Beat a rival duo who fight like you.", TimeFrames = 60 * 180, Waves = new[] { W("kestra", "pip") } });
            Challenges.Add(new ChallengeDef { Name = "MIXED FREIGHT", Blurb = "Drones cover the haulers. Break the escort.", TimeFrames = 60 * 150, Waves = new[] { W("drone", "drone", "brute"), W("drone", "drone", "brute", "brute") } });
            Challenges.Add(new ChallengeDef { Name = "THE WARDEN", Blurb = "Light hits bounce off. Bring heavies.", TimeFrames = 60 * 240, Stocks = 3, Waves = new[] { W("warden") } });
            Challenges.Add(new ChallengeDef { Name = "LAST LEDGE", Blurb = "Everything, in order, on three stocks.", TimeFrames = 60 * 420, Stocks = 3, Waves = new[] { W("drone", "drone", "drone"), W("brute", "drone", "drone"), W("sable", "orla"), W("warden") } });
        }
    }
}
