using System;

namespace Ledgefall.Simulation
{
    /// <summary>
    /// The ten fighters sold in the Fighter Hub. They are alternatives, not upgrades: price never buys strength.
    /// Ordinary attacks start from a shared, balanced table, scaled per fighter; signature moves are written out.
    /// </summary>
    public static partial class Content
    {
        // start, end, x, y, radius, damage, angle, base, growth, total, charge frame, landing lag
        private static readonly int[][] Table =
        {
            new[] { 4, 6, 900, 1100, 380, 4, 54, 106, 40, 18, 0, 0 },
            new[] { 7, 10, 1060, 1000, 480, 7, 38, 131, 112, 26, 0, 0 },
            new[] { 6, 10, 300, 1900, 600, 7, 87, 174, 84, 26, 0, 0 },
            new[] { 5, 8, 1000, 300, 440, 6, 70, 144, 78, 23, 0, 0 },
            new[] { 15, 18, 1250, 1000, 580, 14, 38, 196, 308, 47, 9, 0 },
            new[] { 13, 17, 100, 2080, 800, 14, 88, 215, 310, 46, 8, 0 },
            new[] { 12, 16, 0, 330, 1120, 12, 31, 191, 285, 45, 7, 0 },
            new[] { 6, 15, 0, 950, 820, 7, 48, 141, 110, 33, 0, 7 },
            new[] { 8, 11, 1030, 980, 520, 9, 42, 148, 155, 33, 0, 9 },
            new[] { 7, 10, -1080, 1000, 510, 11, 142, 166, 198, 31, 0, 9 },
            new[] { 6, 10, 0, 2050, 590, 8, 85, 152, 132, 29, 0, 7 },
            new[] { 11, 15, 0, -150, 470, 11, 276, 138, 175, 39, 0, 14 }
        };

        /// <param name="slow">Wind-up and recovery, percent.</param>
        private static void Kit(FighterDef f, int slow, int dmg, int reach, int kb, params (string name, MoveAnim anim)[] moves)
        {
            for (int i = 0; i < Table.Length; i++)
            {
                var t = Table[i];
                int start = Math.Max(3, t[0] * slow / 100), lasts = t[1] - t[0], y = t[3] < 0 ? t[3] : t[3] * f.Height / 1800;
                var m = M(moves[i].name, moves[i].anim, t[9] * slow / 100)
                    .Hit(start, start + lasts, t[2] * reach / 100, y, t[4] * (100 + reach) / 200, Math.Max(2, t[5] * dmg / 100), t[6], t[7] * (200 + kb) / 300, t[8] * kb / 100);
                if (t[10] > 0) m.Charge(Math.Min(start - 2, t[10] * slow / 100));
                if (t[11] > 0) m.Lag(t[11] * slow / 100);
                f.Moves[i] = m;
            }
        }

        private static FighterDef Maren()
        {
            int harpoon = Shot(new ProjectileDef { Name = "Harpoon", Radius = 260, SpeedX = 340, SpeedY = 30, Gravity = 3, Life = 42, Damage = 8, Angle = 38, Base = 140, Growth = 95, SpawnX = 1100, SpawnY = 1150 });
            var f = new FighterDef
            {
                Id = "maren", Name = "MAREN", Title = "The Harpoon Captain", Blurb = "Longest reach in the fleet. Stay at the end of the spear; up close she struggles.", Price = 300,
                Weight = 101, RunSpeed = 146, AirSpeed = 112, Gravity = 17, FallSpeed = 205, Height = 1850
            };
            Kit(f, 114, 100, 119, 99, ("Boathook", MoveAnim.Punch), ("Gaff", MoveAnim.SlashSide), ("Hoist", MoveAnim.SlashUp), ("Deck Sweep", MoveAnim.SlashDown), ("Broadside", MoveAnim.SlashSide), ("Mainmast", MoveAnim.SlashUp), ("Swab the Deck", MoveAnim.Spin),
                ("Capstan", MoveAnim.Spin), ("Lance Cast", MoveAnim.Punch), ("Keelhaul", MoveAnim.Kick), ("Crow's Nest", MoveAnim.SlashUp), ("Sounding Line", MoveAnim.SlashDown));
            f[MoveSlot.NeutralSpecial] = M("Harpoon", MoveAnim.Cast, 46).Shoot(18, harpoon);
            f[MoveSlot.SideSpecial] = M("Ramming Speed", MoveAnim.Dash, 46).Move(11, 330, 20).Move(21, 80, 0).Float(10, 22).Hit(12, 21, 1250, 1000, 430, 10, 40, 165, 165).Once();
            f[MoveSlot.UpSpecial] = M("Breach", MoveAnim.Rise, 42).Move(7, 80, 470).Hit(7, 10, 200, 1700, 620, 5, 86, 210, 30).Hit(13, 19, 100, 2100, 600, 6, 80, 170, 140, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Drop Anchor", MoveAnim.Slam, 50).Move(13, 0, -290).Armor(8, 16, 9).Hit(15, 24, 0, 250, 800, 12, 76, 185, 165);
            f[MoveSlot.Grab] = GrabMove(1000, 8, 42, 212, 110);
            return f;
        }

        private static FighterDef Cobb()
        {
            int bees = Shot(new ProjectileDef { Name = "Swarm", Radius = 430, SpeedX = 75, SpeedY = 4, Life = 140, Damage = 7, Angle = 65, Base = 125, Growth = 70, SpawnX = 900, SpawnY = 1200 });
            int hive = Shot(new ProjectileDef { Name = "Hive", Radius = 430, SpeedX = 110, SpeedY = 190, Gravity = 12, Life = 80, Damage = 11, Angle = 58, Base = 160, Growth = 120, SpawnY = 1500 });
            var f = new FighterDef
            {
                Id = "cobb", Name = "COBB", Title = "The Beekeeper", Blurb = "Slow feet, busy bees. Let the swarm do the chasing and follow it in.", Price = 300,
                Weight = 117, RunSpeed = 126, GroundAccel = 15, AirSpeed = 104, AirAccel = 8, Gravity = 17, FallSpeed = 200, JumpSpeed = 325, HalfWidth = 480, Height = 1700
            };
            Kit(f, 108, 105, 97, 102, ("Smoke Puff", MoveAnim.Punch), ("Hive Tool", MoveAnim.SlashSide), ("Hat Tip", MoveAnim.SlashUp), ("Jar Roll", MoveAnim.SlashDown), ("Frame Swing", MoveAnim.SlashSide), ("Super Lift", MoveAnim.SlashUp), ("Honey Spill", MoveAnim.Slam),
                ("Veil Whirl", MoveAnim.Spin), ("Apron Bump", MoveAnim.Kick), ("Back Porch", MoveAnim.Kick), ("Smoke Signal", MoveAnim.SlashUp), ("Belly Flop", MoveAnim.Slam));
            f[MoveSlot.NeutralSpecial] = M("Swarm", MoveAnim.Cast, 42).Shoot(16, bees);
            f[MoveSlot.SideSpecial] = M("Hive Toss", MoveAnim.Cast, 48).Shoot(18, hive).Once();
            f[MoveSlot.UpSpecial] = M("Carried Aloft", MoveAnim.Rise, 46).Move(8, 70, 320).Move(18, 70, 320).Hit(9, 12, 0, 1500, 800, 3, 88, 150, 20).Hit(19, 24, 0, 1700, 800, 6, 80, 180, 115, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Smoke Screen", MoveAnim.Cast, 46).Armor(5, 18, 11).Hit(13, 22, 0, 800, 1300, 10, 70, 180, 130);
            f[MoveSlot.Grab] = GrabMove(900, 10, 50, 215, 125);
            return f;
        }

        private static FighterDef Juno()
        {
            int star = Shot(new ProjectileDef { Name = "Comet", Radius = 270, SpeedX = 290, Life = 30, Damage = 5, Angle = 48, Base = 105, Growth = 50, Ground = true, SpawnX = 900, SpawnY = 300 });
            var f = new FighterDef
            {
                Id = "juno", Name = "JUNO", Title = "The Comet Skater", Blurb = "Never stands still. Huge top speed but long to stop: aim your runs, then fly.", Price = 400,
                Weight = 90, RunSpeed = 205, GroundAccel = 12, AirSpeed = 138, AirAccel = 8, Gravity = 16, FallSpeed = 195, JumpSpeed = 340, DoubleJumpSpeed = 325, HalfWidth = 350, Height = 1750
            };
            Kit(f, 95, 98, 98, 102, ("Elbow Pass", MoveAnim.Punch), ("Hip Check", MoveAnim.Kick), ("Axel", MoveAnim.SlashUp), ("Toe Stop", MoveAnim.Kick), ("Slingshot", MoveAnim.Kick), ("Halfpipe", MoveAnim.SlashUp), ("Spinout", MoveAnim.Spin),
                ("Sit Spin", MoveAnim.Spin), ("Grind Kick", MoveAnim.Kick), ("Reverse Plant", MoveAnim.Kick), ("Salchow", MoveAnim.SlashUp), ("Wheel Drop", MoveAnim.Slam));
            f[MoveSlot.NeutralSpecial] = M("Comet", MoveAnim.Kick, 32).Shoot(11, star);
            f[MoveSlot.SideSpecial] = M("Full Lap", MoveAnim.Dash, 44).Move(6, 300, 60).Move(20, 260, 0).Hit(7, 12, 500, 850, 520, 4, 70, 130, 20).Hit(14, 23, 600, 850, 560, 7, 46, 160, 135, 1).Once();
            f[MoveSlot.UpSpecial] = M("Liftoff", MoveAnim.Rise, 38).Move(6, 170, 440).Hit(6, 11, 300, 900, 680, 5, 80, 180, 40).Hit(13, 18, 200, 1400, 640, 5, 72, 165, 120, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Meteor Shower", MoveAnim.Spin, 42).Float(6, 22).Hit(7, 9, 0, 850, 900, 2, 80, 80, 10).Hit(12, 14, 0, 850, 900, 2, 80, 80, 10, 1).Hit(18, 21, 0, 850, 1000, 6, 52, 172, 130, 2).Once();
            f[MoveSlot.Grab] = GrabMove(800, 7, 40, 215, 95);
            return f;
        }

        private static FighterDef Digby()
        {
            int clod = Shot(new ProjectileDef { Name = "Clod", Radius = 380, SpeedX = 190, SpeedY = 130, Gravity = 11, Life = 60, Damage = 7, Angle = 55, Base = 130, Growth = 85, SpawnY = 900 });
            var f = new FighterDef
            {
                Id = "digby", Name = "DIGBY", Title = "The Tunnel Badger", Blurb = "Digs under danger and comes up swinging. Short arms, sharp claws.", Price = 400,
                Weight = 110, RunSpeed = 152, GroundAccel = 21, AirSpeed = 102, Gravity = 18, FallSpeed = 215, FastFall = 300, JumpSpeed = 325, HalfWidth = 450, Height = 1550
            };
            Kit(f, 96, 108, 92, 104, ("Swipe", MoveAnim.Punch), ("Claw Rake", MoveAnim.SlashSide), ("Burst Up", MoveAnim.SlashUp), ("Scrape", MoveAnim.SlashDown), ("Cave-In", MoveAnim.SlashSide), ("Shaft Breaker", MoveAnim.SlashUp), ("Spoil Heap", MoveAnim.Slam),
                ("Cartwheel", MoveAnim.Spin), ("Pickaxe Paw", MoveAnim.SlashDown), ("Mudguard", MoveAnim.Kick), ("Lamp Butt", MoveAnim.SlashUp), ("Drill Dive", MoveAnim.Slam));
            f[MoveSlot.NeutralSpecial] = M("Clod", MoveAnim.Cast, 36).Shoot(12, clod);
            f[MoveSlot.SideSpecial] = M("Burrow", MoveAnim.Dash, 46).Move(8, 330, 0).Move(20, 70, 0).Invuln(9, 18).Hit(20, 25, 500, 600, 720, 10, 74, 185, 130).Once();
            f[MoveSlot.UpSpecial] = M("Surface", MoveAnim.Rise, 40).Move(7, 70, 470).Armor(6, 11, 10).Hit(7, 16, 0, 1500, 720, 9, 82, 190, 145).Recovery();
            f[MoveSlot.DownSpecial] = M("Trapdoor", MoveAnim.Slam, 48).Move(9, 0, -310).Hit(11, 20, 0, 150, 720, 11, 84, 190, 140);
            f[MoveSlot.Grab] = GrabMove(820, 10, 65, 212, 120);
            return f;
        }

        private static FighterDef Oko()
        {
            int beat = Shot(new ProjectileDef { Name = "Beat", Radius = 430, SpeedX = 210, Life = 17, Damage = 6, Angle = 42, Base = 135, Growth = 80, SpawnX = 900, SpawnY = 950 });
            var f = new FighterDef
            {
                Id = "oko", Name = "OKO", Title = "The Drum Monk", Blurb = "No weapon, perfect rhythm. Quick palms chain into a finish that shakes the floor.", Price = 500,
                Weight = 106, RunSpeed = 160, GroundAccel = 20, AirSpeed = 110, Gravity = 18, FallSpeed = 208, HalfWidth = 410, Height = 1820
            };
            Kit(f, 93, 106, 104, 106, ("Tap", MoveAnim.Punch), ("Palm", MoveAnim.Punch), ("Cymbal Lift", MoveAnim.SlashUp), ("Floor Roll", MoveAnim.Kick), ("Great Drum", MoveAnim.Punch), ("Skyward Gong", MoveAnim.SlashUp), ("Stamping Dance", MoveAnim.Slam),
                ("Whirling Prayer", MoveAnim.Spin), ("Flying Knee", MoveAnim.Kick), ("Off-Beat", MoveAnim.Kick), ("Bell Ringer", MoveAnim.SlashUp), ("Downbeat", MoveAnim.Slam));
            f[MoveSlot.Jab] = M("Drumroll", MoveAnim.Punch, 24).Hit(3, 4, 800, 1100, 380, 2, 60, 50, 5).Hit(7, 8, 820, 1100, 380, 2, 60, 50, 5, 1).Hit(11, 13, 880, 1100, 430, 3, 46, 135, 60, 2);
            f[MoveSlot.NeutralSpecial] = M("Beat", MoveAnim.Punch, 34).Shoot(10, beat);
            f[MoveSlot.SideSpecial] = M("Hundred Palms", MoveAnim.Dash, 48).Move(7, 210, 0).Move(24, 40, 0).Float(7, 24).Hit(8, 9, 800, 1000, 520, 2, 40, 90, 5).Hit(13, 14, 800, 1000, 520, 2, 40, 90, 5, 1).Hit(18, 19, 800, 1000, 520, 2, 40, 90, 5, 2).Hit(24, 27, 850, 1000, 600, 7, 42, 170, 155, 3).Once();
            f[MoveSlot.UpSpecial] = M("Rising Chant", MoveAnim.Rise, 42).Move(7, 90, 465).Hit(7, 9, 200, 1300, 640, 3, 86, 210, 15).Hit(14, 19, 150, 1800, 640, 8, 78, 180, 140, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Stillness", MoveAnim.Guard, 50).Counter(6, 24);
            f[MoveSlot.CounterHit] = M("Thunderclap", MoveAnim.Slam, 34).Invuln(1, 12).Hit(6, 11, 0, 1000, 1400, 12, 48, 205, 225);
            f[MoveSlot.Grab] = GrabMove(820, 9, 48, 215, 115);
            return f;
        }

        private static FighterDef Glace()
        {
            int shard = Shot(new ProjectileDef { Name = "Ice Shard", Radius = 240, SpeedX = 265, SpeedY = 35, Gravity = 4, Life = 36, Damage = 4, Angle = 46, Base = 98, Growth = 42, SpawnX = 900, SpawnY = 1150 });
            int spikes = Shot(new ProjectileDef { Name = "Frost Spikes", Radius = 460, SpeedX = 120, Life = 44, Damage = 9, Angle = 80, Base = 175, Growth = 95, Ground = true, SpawnX = 950, SpawnY = 350 });
            var f = new FighterDef
            {
                Id = "glace", Name = "GLACE", Title = "The Ice Sculptor", Blurb = "A hammer for hitting, shards for poking. Slides a long way, so plan your stops.", Price = 500,
                Weight = 115, RunSpeed = 148, GroundAccel = 10, AirSpeed = 104, AirAccel = 8, Gravity = 18, FallSpeed = 208, HalfWidth = 430, Height = 1800
            };
            Kit(f, 114, 118, 112, 108, ("Chisel", MoveAnim.Punch), ("Mallet", MoveAnim.SlashSide), ("Chip Shot", MoveAnim.SlashUp), ("Ice Rink", MoveAnim.SlashDown), ("Icebreaker", MoveAnim.Slam), ("Stalactite", MoveAnim.SlashUp), ("Permafrost", MoveAnim.Slam),
                ("Snow Globe", MoveAnim.Spin), ("Hammer Arc", MoveAnim.SlashDown), ("Cold Shoulder", MoveAnim.Kick), ("Snowcap", MoveAnim.SlashUp), ("Icicle", MoveAnim.Slam));
            f[MoveSlot.NeutralSpecial] = M("Ice Shards", MoveAnim.SlashSide, 42).Shoot(14, shard, 3);
            f[MoveSlot.SideSpecial] = M("Frost Spikes", MoveAnim.Slam, 50).Shoot(19, spikes).Once();
            f[MoveSlot.UpSpecial] = M("Glacier Rise", MoveAnim.Rise, 46).Move(9, 80, 470).Armor(7, 13, 9).Hit(9, 17, 200, 1700, 720, 10, 80, 192, 148).Recovery();
            f[MoveSlot.DownSpecial] = M("Avalanche", MoveAnim.Spin, 54).Move(10, 170, 0).Move(28, 40, 0).Hit(11, 13, 0, 900, 1050, 4, 70, 110, 10).Hit(18, 20, 0, 900, 1050, 4, 70, 110, 10, 1).Hit(26, 30, 0, 900, 1150, 8, 40, 180, 165, 2).Once();
            f[MoveSlot.Grab] = GrabMove(900, 10, 40, 218, 125);
            return f;
        }

        private static FighterDef Quill()
        {
            int blot = Shot(new ProjectileDef { Name = "Ink Blot", Radius = 330, SpeedX = 180, SpeedY = 150, Gravity = 9, Life = 75, Damage = 7, Angle = 62, Base = 135, Growth = 80, SpawnY = 1300 });
            int glyph = Shot(new ProjectileDef { Name = "Glyph", Radius = 470, SpeedX = 0, Life = 200, Damage = 10, Angle = 80, Base = 185, Growth = 105, SpawnX = 1700, SpawnY = 900 });
            var f = new FighterDef
            {
                Id = "quill", Name = "QUILL", Title = "The Ink Alchemist", Blurb = "Writes traps in the air. Fragile, but the whole stage becomes his page.", Price = 600,
                Weight = 99, RunSpeed = 156, AirSpeed = 122, AirAccel = 10, Gravity = 15, FallSpeed = 180, FastFall = 260, JumpSpeed = 318, DoubleJumpSpeed = 312, HalfWidth = 360, Height = 1820
            };
            Kit(f, 94, 111, 122, 108, ("Full Stop", MoveAnim.Punch), ("Underline", MoveAnim.SlashSide), ("Exclamation", MoveAnim.SlashUp), ("Footnote", MoveAnim.SlashDown), ("Crossing Out", MoveAnim.SlashSide), ("Flourish", MoveAnim.SlashUp), ("Inkwell", MoveAnim.Spin),
                ("Ampersand", MoveAnim.Spin), ("Signature", MoveAnim.SlashSide), ("Margin Note", MoveAnim.Kick), ("Capital", MoveAnim.SlashUp), ("Spilled Ink", MoveAnim.SlashDown));
            f[MoveSlot.NeutralSpecial] = M("Ink Blot", MoveAnim.Cast, 38).Shoot(14, blot);
            f[MoveSlot.SideSpecial] = M("Glyph", MoveAnim.Cast, 42).Shoot(16, glyph).Once();
            f[MoveSlot.UpSpecial] = M("Page Turn", MoveAnim.Rise, 40).Teleport(13, 4300).Invuln(9, 17).Float(1, 20).Hit(15, 20, 0, 950, 820, 7, 78, 165, 120).Recovery();
            f[MoveSlot.DownSpecial] = M("Erase", MoveAnim.Guard, 46).Counter(6, 24);
            f[MoveSlot.CounterHit] = M("Rewrite", MoveAnim.SlashSide, 32).Invuln(1, 14).Hit(6, 11, 1000, 1000, 950, 11, 44, 200, 220);
            f[MoveSlot.Grab] = GrabMove(850, 8, 55, 210, 100);
            return f;
        }

        private static FighterDef Thistle()
        {
            int burr = Shot(new ProjectileDef { Name = "Burr", Radius = 260, SpeedX = 150, SpeedY = 90, Gravity = 7, Life = 70, Damage = 5, Angle = 70, Base = 115, Growth = 55, SpawnY = 1300 });
            var f = new FighterDef
            {
                Id = "thistle", Name = "THISTLE", Title = "The Hedge Knight", Blurb = "Patience in plate. Raise the leaf, take the hit, return it with the lance.", Price = 600,
                Weight = 121, RunSpeed = 130, GroundAccel = 14, AirSpeed = 98, AirAccel = 8, Gravity = 18, FallSpeed = 215, FastFall = 300, JumpSpeed = 325, HalfWidth = 440, Height = 1900
            };
            Kit(f, 112, 103, 114, 101, ("Prod", MoveAnim.Punch), ("Lance Thrust", MoveAnim.Punch), ("Raise Banner", MoveAnim.SlashUp), ("Greave Kick", MoveAnim.Kick), ("Tilt", MoveAnim.Punch), ("Salute", MoveAnim.SlashUp), ("Bramble", MoveAnim.Spin),
                ("Shield Turn", MoveAnim.Spin), ("Joust", MoveAnim.Punch), ("Pauldron", MoveAnim.Kick), ("Spire", MoveAnim.SlashUp), ("Stake", MoveAnim.SlashDown));
            f[MoveSlot.SideHeavy].Armor(8, 16, 8);
            f[MoveSlot.NeutralSpecial] = M("Burrs", MoveAnim.Cast, 42).Shoot(15, burr, 2);
            f[MoveSlot.SideSpecial] = M("Charge", MoveAnim.Dash, 52).Move(13, 290, 0).Move(28, 60, 0).Float(13, 28).Armor(10, 28, 9).Hit(14, 28, 1150, 1050, 470, 12, 40, 180, 170).Once();
            f[MoveSlot.UpSpecial] = M("High Hedge", MoveAnim.Rise, 44).Move(8, 90, 475).Hit(8, 17, 250, 2000, 620, 9, 82, 190, 140).Recovery();
            f[MoveSlot.DownSpecial] = M("Leaf Guard", MoveAnim.Guard, 48).Counter(4, 28);
            f[MoveSlot.CounterHit] = M("Lance Reply", MoveAnim.Punch, 32).Invuln(1, 12).Hit(6, 10, 1250, 1050, 750, 13, 38, 208, 240);
            f[MoveSlot.Grab] = GrabMove(900, 10, 44, 215, 125);
            return f;
        }

        private static FighterDef Rivet()
        {
            int fist = Shot(new ProjectileDef { Name = "Rocket Fist", Radius = 380, SpeedX = 250, Life = 34, Damage = 10, Angle = 40, Base = 160, Growth = 120, SpawnX = 1000, SpawnY = 1150 });
            int bolt = Shot(new ProjectileDef { Name = "Loose Bolt", Radius = 230, SpeedX = 120, SpeedY = 210, Gravity = 12, Life = 60, Damage = 4, Angle = 75, Base = 110, Growth = 40, SpawnX = 300, SpawnY = 1700 });
            var f = new FighterDef
            {
                Id = "rivet", Name = "RIVET", Title = "The Wind-Up Titan", Blurb = "Spring arms and a detachable fist. Heavy landings, heavier punches.", Price = 700,
                Weight = 126, RunSpeed = 128, GroundAccel = 15, AirSpeed = 98, AirAccel = 7, Gravity = 19, FallSpeed = 220, FastFall = 305, JumpSpeed = 332, HalfWidth = 500, Height = 2000
            };
            Kit(f, 116, 110, 111, 100, ("Piston", MoveAnim.Punch), ("Spring Hook", MoveAnim.Punch), ("Jack-in-the-Box", MoveAnim.SlashUp), ("Oil Slick", MoveAnim.Kick), ("Haymaker", MoveAnim.Punch), ("Steam Whistle", MoveAnim.SlashUp), ("Gear Grind", MoveAnim.Spin),
                ("Flywheel", MoveAnim.Spin), ("Crank", MoveAnim.SlashDown), ("Recoil", MoveAnim.Kick), ("Antenna", MoveAnim.SlashUp), ("Dead Weight", MoveAnim.Slam));
            f[MoveSlot.NeutralSpecial] = M("Rocket Fist", MoveAnim.Punch, 52).Shoot(20, fist);
            f[MoveSlot.SideSpecial] = M("Overwound", MoveAnim.Dash, 54).Move(14, 280, 0).Move(28, 60, 0).Float(14, 28).Armor(12, 28, 10).Hit(15, 28, 700, 1050, 720, 13, 42, 188, 175).Once();
            f[MoveSlot.UpSpecial] = M("Spring Heels", MoveAnim.Rise, 46).Move(10, 90, 500).Hit(10, 14, 0, 200, 800, 6, 285, 110, 90).Hit(15, 21, 0, 2000, 700, 8, 82, 185, 135, 1).Recovery();
            f[MoveSlot.DownSpecial] = M("Loose Bolts", MoveAnim.Slam, 50).Armor(6, 20, 9).Hit(16, 20, 0, 300, 1000, 9, 74, 180, 120).Shoot(18, bolt, 3);
            f[MoveSlot.Grab] = GrabMove(1100, 11, 44, 218, 135);
            return f;
        }

        private static FighterDef Moth()
        {
            int ember = Shot(new ProjectileDef { Name = "Lamplight", Radius = 300, SpeedX = 130, SpeedY = 10, Life = 80, Damage = 6, Angle = 58, Base = 120, Growth = 65, SpawnX = 900, SpawnY = 1200 });
            var f = new FighterDef
            {
                Id = "moth", Name = "MOTH", Title = "The Lamplit Phantom", Blurb = "Drifts where others fall, vanishes when cornered. Light as paper: do not get caught.", Price = 800,
                Weight = 85, RunSpeed = 150, AirSpeed = 132, AirAccel = 13, Gravity = 11, FallSpeed = 125, FastFall = 230, JumpSpeed = 265, DoubleJumpSpeed = 255, AirJumps = 2, HalfWidth = 350, Height = 1800
            };
            Kit(f, 93, 111, 110, 107, ("Flicker", MoveAnim.Punch), ("Wing Dust", MoveAnim.SlashSide), ("Updraw", MoveAnim.SlashUp), ("Hem Sweep", MoveAnim.SlashDown), ("Gutter", MoveAnim.SlashSide), ("Last Light", MoveAnim.SlashUp), ("Snuff", MoveAnim.Spin),
                ("Halo of Dust", MoveAnim.Spin), ("Antenna Lash", MoveAnim.SlashSide), ("Shadow Kick", MoveAnim.Kick), ("Moonseek", MoveAnim.SlashUp), ("Candle Drop", MoveAnim.SlashDown));
            f[MoveSlot.NeutralSpecial] = M("Lamplight", MoveAnim.Cast, 38).Shoot(14, ember);
            f[MoveSlot.SideSpecial] = M("Flit", MoveAnim.Dash, 40).Move(8, 420, 30).Move(16, 90, 0).Float(7, 18).Invuln(8, 14).Hit(10, 16, 300, 950, 560, 7, 56, 160, 110).Once();
            f[MoveSlot.UpSpecial] = M("Drawn to Light", MoveAnim.Rise, 38).Teleport(13, 4800).Invuln(9, 17).Float(1, 19).Hit(15, 20, 0, 950, 800, 7, 80, 165, 120).Recovery();
            f[MoveSlot.DownSpecial] = M("Lights Out", MoveAnim.Spin, 44).Float(6, 20).Invuln(5, 11).Hit(14, 20, 0, 900, 1150, 10, 58, 185, 135).Once();
            f[MoveSlot.Grab] = GrabMove(800, 7, 80, 215, 95);
            return f;
        }
    }
}
