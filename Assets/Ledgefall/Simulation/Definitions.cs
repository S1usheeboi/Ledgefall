using System.Collections.Generic;

namespace Ledgefall.Simulation
{
    public enum MoveSlot
    {
        Jab, SideLight, UpLight, DownLight,
        SideHeavy, UpHeavy, DownHeavy,
        NeutralAir, ForwardAir, BackAir, UpAir, DownAir,
        NeutralSpecial, SideSpecial, UpSpecial, DownSpecial,
        Grab, CounterHit,
        Count
    }

    /// <summary>Which animation family presents a move. Has no effect on gameplay.</summary>
    public enum MoveAnim { Punch, Kick, SlashSide, SlashUp, SlashDown, Spin, Cast, Dash, Rise, Slam, Grab, Guard }

    public sealed class Hitbox
    {
        public int Start, End, X, Y, Radius, Damage, Angle, Base, Growth;
        /// <summary>A target can be hit once per group, so multi-hit moves use several groups.</summary>
        public int Group;
    }

    public sealed class Motion
    {
        public int Frame, VX, VY;
    }

    public sealed class MoveDef
    {
        public string Name = "";
        public MoveAnim Anim;
        public int Total;
        public List<Hitbox> Hitboxes = new List<Hitbox>();
        public List<Motion> Motions = new List<Motion>();
        /// <summary>Extra frames stuck on the ground after landing during an aerial.</summary>
        public int LandLag = 6;
        /// <summary>Heavy attacks pause on this frame while the button is held. 0 = cannot charge.</summary>
        public int ChargeFrame;
        public int ArmorStart, ArmorEnd;
        /// <summary>Hits dealing this much damage or more break through armor.</summary>
        public int ArmorLimit;
        public int InvulnStart, InvulnEnd;
        /// <summary>While active, being struck cancels into the CounterHit move.</summary>
        public int CounterStart, CounterEnd;
        public int TeleportFrame, TeleportDistance;
        public int FloatStart, FloatEnd;
        public bool Unblockable, Helpless, OncePerAir;
        public int ProjectileFrame, ProjectileId = -1, ProjectileCount = 1;

        public int FirstActive
        {
            get
            {
                int best = ProjectileFrame > 0 ? ProjectileFrame : int.MaxValue;
                foreach (var h in Hitboxes) if (h.Start < best) best = h.Start;
                if (CounterStart > 0 && CounterStart < best) best = CounterStart;
                if (TeleportFrame > 0 && TeleportFrame < best) best = TeleportFrame;
                return best == int.MaxValue ? Total / 3 : best;
            }
        }

        public int LastActive
        {
            get
            {
                int best = 0;
                foreach (var h in Hitboxes) if (h.End > best) best = h.End;
                if (ProjectileFrame > best) best = ProjectileFrame;
                if (CounterEnd > best) best = CounterEnd;
                if (TeleportFrame > best) best = TeleportFrame;
                return best == 0 ? Total / 2 : best;
            }
        }

        // Small builder methods keep the roster readable: one move, one statement.
        public MoveDef Hit(int start, int end, int x, int y, int r, int dmg, int angle, int kbBase, int growth, int group = 0)
        {
            Hitboxes.Add(new Hitbox { Start = start, End = end, X = x, Y = y, Radius = r, Damage = dmg, Angle = angle, Base = kbBase, Growth = growth, Group = group });
            return this;
        }

        public MoveDef Move(int frame, int vx, int vy) { Motions.Add(new Motion { Frame = frame, VX = vx, VY = vy }); return this; }
        public MoveDef Lag(int frames) { LandLag = frames; return this; }
        public MoveDef Charge(int frame) { ChargeFrame = frame; return this; }
        public MoveDef Armor(int start, int end, int limit) { ArmorStart = start; ArmorEnd = end; ArmorLimit = limit; return this; }
        public MoveDef Invuln(int start, int end) { InvulnStart = start; InvulnEnd = end; return this; }
        public MoveDef Counter(int start, int end) { CounterStart = start; CounterEnd = end; return this; }
        public MoveDef Teleport(int frame, int distance) { TeleportFrame = frame; TeleportDistance = distance; return this; }
        public MoveDef Float(int start, int end) { FloatStart = start; FloatEnd = end; return this; }
        public MoveDef Shoot(int frame, int projectile, int count = 1) { ProjectileFrame = frame; ProjectileId = projectile; ProjectileCount = count; return this; }
        public MoveDef Recovery(bool helpless = true) { Helpless = helpless; OncePerAir = true; return this; }
        public MoveDef Once() { OncePerAir = true; return this; }
        public MoveDef Throw() { Unblockable = true; return this; }
    }

    public sealed class ProjectileDef
    {
        public string Name = "";
        public int Radius, SpeedX, SpeedY, Gravity, Life, Damage, Angle, Base, Growth;
        /// <summary>Follows the floor instead of flying.</summary>
        public bool Ground;
        public bool Bounce;
        public int SpawnX = 800, SpawnY = 1000;
    }

    public sealed class FighterDef
    {
        public string Id = "", Name = "", Title = "", Blurb = "";
        public int Weight = 100, RunSpeed = 150, GroundAccel = 18, AirSpeed = 115, AirAccel = 9;
        public int Gravity = 17, FallSpeed = 200, FastFall = 290, JumpSpeed = 330, DoubleJumpSpeed = 320, AirJumps = 1;
        public int HalfWidth = 380, Height = 1800;
        public bool Playable = true;
        /// <summary>Points in the Fighter Hub. 0 means everyone has this fighter from the start.</summary>
        public int Price;
        public MoveDef[] Moves = new MoveDef[(int)MoveSlot.Count];

        public MoveDef this[MoveSlot slot]
        {
            get => Moves[(int)slot];
            set => Moves[(int)slot] = value;
        }
    }

    public sealed class PlatformDef
    {
        public int X1, X2, Top, Bottom;
        /// <summary>Solid platforms block from every side; soft ones can be jumped up and dropped through.</summary>
        public bool Solid;
        public int MoveX, MoveY, Period, Phase;

        public int OffsetX(int frame) => Period == 0 ? 0 : MoveX * SimMath.Sin((int)((long)(frame + Phase) * 360 / Period % 360)) / SimMath.TrigScale;
        public int OffsetY(int frame) => Period == 0 ? 0 : MoveY * SimMath.Sin((int)((long)(frame + Phase) * 360 / Period % 360)) / SimMath.TrigScale;
    }

    public sealed class StageDef
    {
        public string Id = "", Name = "", Blurb = "";
        public List<PlatformDef> Platforms = new List<PlatformDef>();
        public int BlastLeft = -20000, BlastRight = 20000, BlastTop = 15500, BlastBottom = -9500;
        public int[] SpawnX = { -5000, 5000, -2000, 2000 };
        public int[] SpawnY = { 0, 0, 0, 0 };

        public StageDef Solid(int x1, int x2, int top, int bottom)
        {
            Platforms.Add(new PlatformDef { X1 = x1, X2 = x2, Top = top, Bottom = bottom, Solid = true });
            return this;
        }

        public StageDef Soft(int x1, int x2, int top, int moveX = 0, int moveY = 0, int period = 0, int phase = 0)
        {
            Platforms.Add(new PlatformDef { X1 = x1, X2 = x2, Top = top, Bottom = top, MoveX = moveX, MoveY = moveY, Period = period, Phase = phase });
            return this;
        }
    }

    public sealed class ChallengeDef
    {
        public string Name = "", Blurb = "";
        public int TimeFrames;
        public int Stocks = 2;
        /// <summary>Each wave lists enemy fighter ids.</summary>
        public string[][] Waves = new string[0][];
    }
}
