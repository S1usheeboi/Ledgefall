namespace Ledgefall.Simulation
{
    public enum FState
    {
        Ground, JumpSquat, Air, Attack, Hitstun, Shield, ShieldStun, ShieldBreak, Roll, SpotDodge, AirDodge,
        Ledge, LedgeClimb, Helpless, Landing, Knockdown, GetUp, Respawn, Dead, Out, Taunt
    }

    /// <summary>Full mutable state of one fighter. Anything that affects gameplay must be in <see cref="Sync"/>.</summary>
    public sealed class Fighter
    {
        public const int MaxShield = 1000;

        public readonly int Slot;
        public bool Active, Cpu;
        public int DefId, Team, CpuLevel, Palette;

        public int X, Y, VX, VY, Facing = 1;
        public FState State;
        public int StateFrame, StateLength;
        public int Move, Charge;
        public int JumpsLeft, OnPlatform = -1, DropThrough;
        public bool FastFalling, SideUsed, UpUsed, DownUsed, DodgeUsed;

        /// <summary>Damage percentage in tenths, so 453 reads as 45.3%.</summary>
        public int Damage;
        public int Stocks, Hitlag, Hitstun, Invuln, ShieldHp = MaxShield, TechTimer;
        public int LaunchSpeed, LaunchAngle;
        public int HitMask;
        public int LedgeSide, LedgePlatform, LedgeCooldown, LedgeGrabs;
        public int LastHitBy = -1, LastHitTimer, RespawnTimer;
        public int Kos, Falls, DamageDealt, ComboHits, ComboDamage;

        public int BufferButtons, BufferTimer;
        public InputFrame Prev;

        public int AiTimer, AiX, AiY, AiButtons;

        public Fighter(int slot) { Slot = slot; }

        public FighterDef Def => Content.Fighters[DefId];
        public MoveDef MoveDef => Def.Moves[Move];
        public bool Grounded => OnPlatform >= 0;
        public bool Alive => Active && State != FState.Dead && State != FState.Out;
        public bool Invulnerable
        {
            get
            {
                if (Invuln > 0) return true;
                if (State != FState.Attack) return false;
                var m = MoveDef;
                return m.InvulnStart > 0 && StateFrame >= m.InvulnStart && StateFrame <= m.InvulnEnd;
            }
        }

        public void Set(FState state, int length = 0)
        {
            State = state;
            StateFrame = 0;
            StateLength = length;
        }

        public void RefreshAirOptions()
        {
            JumpsLeft = Def.AirJumps;
            SideUsed = UpUsed = DownUsed = DodgeUsed = false;
            FastFalling = false;
        }

        public void Sync(StateIO io)
        {
            io.B(ref Active);
            if (!Active) return;
            int state = (int)State;
            io.B(ref Cpu); io.I(ref DefId); io.I(ref Team); io.I(ref CpuLevel); io.I(ref Palette);
            io.I(ref X); io.I(ref Y); io.I(ref VX); io.I(ref VY); io.I(ref Facing);
            io.I(ref state); io.I(ref StateFrame); io.I(ref StateLength); io.I(ref Move); io.I(ref Charge);
            State = (FState)state;
            io.I(ref JumpsLeft); io.I(ref OnPlatform); io.I(ref DropThrough);
            io.B(ref FastFalling); io.B(ref SideUsed); io.B(ref UpUsed); io.B(ref DownUsed); io.B(ref DodgeUsed);
            io.I(ref Damage); io.I(ref Stocks); io.I(ref Hitlag); io.I(ref Hitstun); io.I(ref Invuln); io.I(ref ShieldHp); io.I(ref TechTimer);
            io.I(ref LaunchSpeed); io.I(ref LaunchAngle); io.I(ref HitMask);
            io.I(ref LedgeSide); io.I(ref LedgePlatform); io.I(ref LedgeCooldown); io.I(ref LedgeGrabs);
            io.I(ref LastHitBy); io.I(ref LastHitTimer); io.I(ref RespawnTimer);
            io.I(ref Kos); io.I(ref Falls); io.I(ref DamageDealt); io.I(ref ComboHits); io.I(ref ComboDamage);
            io.I(ref BufferButtons); io.I(ref BufferTimer);
            uint prev = Prev.Pack();
            io.U(ref prev);
            Prev = InputFrame.Unpack(prev);
            io.I(ref AiTimer); io.I(ref AiX); io.I(ref AiY); io.I(ref AiButtons);
        }
    }

    public sealed class Projectile
    {
        public bool Active;
        public int DefId, Owner, Team, X, Y, VX, VY, Life, HitMask;
        public ProjectileDef Def => Content.Projectiles[DefId];

        public void Sync(StateIO io)
        {
            io.B(ref Active);
            if (!Active) return;
            io.I(ref DefId); io.I(ref Owner); io.I(ref Team); io.I(ref X); io.I(ref Y);
            io.I(ref VX); io.I(ref VY); io.I(ref Life); io.I(ref HitMask);
        }
    }
}
