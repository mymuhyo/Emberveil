using System;
using System.Collections.Generic;

namespace Emberveil.Sim
{
    public sealed class MatchConfig
    {
        public int Seed = 1;
        /// <summary>Hero indices into <see cref="Catalog.Heroes"/>, five for each team.</summary>
        public int[][] Teams = { new[] { 0, 1, 2, 3, 4 }, new[] { 0, 1, 2, 3, 4 } };
        /// <summary>Index into <see cref="MatchSim.Heroes"/> driven by a person, or -1 for bots only.</summary>
        public int PlayerSlot = -1;
        /// <summary>Lets a bot drive the player's hero too, for demos and automated checks.</summary>
        public bool Autopilot;
        public BotLevel[] BotLevels = { BotLevel.Normal, BotLevel.Normal };
    }

    /// <summary>One complete match, advanced in fixed steps and driven only by <see cref="HeroInput"/>.</summary>
    public sealed partial class MatchSim
    {
        public const float Dt = 1f / 30f;
        public const float FirstWaveAt = 8f, WaveInterval = 25f;
        public const float FirstShiftAt = 120f, ShiftInterval = 90f, ShiftWarning = 10f;
        public const float FountainRadius = 9f, WardTime = 50f;

        public readonly NavGrid Nav = new NavGrid();
        public readonly List<Unit> Units = new List<Unit>();
        public readonly List<Unit> Heroes = new List<Unit>();
        public readonly List<Projectile> Projectiles = new List<Projectile>();
        public readonly List<Zone> Zones = new List<Zone>();
        /// <summary>What happened during the last step, for visuals and sound.</summary>
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly MatchConfig Config;

        public float Time { get; private set; }
        public int Winner { get; private set; } = -1;
        public float NextShiftAt { get; private set; } = FirstShiftAt;
        public int[] TeamKills { get; } = new int[2];

        readonly Dictionary<int, Unit> _byId = new Dictionary<int, Unit>();
        readonly SimRandom _random;
        /// <summary>The forest camps come first, then the boss and the shrine.</summary>
        public static readonly int BossCamp = MapLayout.Camps.Length, ShrineCamp = BossCamp + 1;
        readonly float[] _campRespawnAt = new float[ShrineCamp + 1];
        readonly int[] _campLeft = new int[ShrineCamp + 1];
        readonly float[] _mightUntil = new float[2];
        readonly float[] _wardUntil = new float[2];
        int _nextId = 1, _tick, _wave;
        float _nextWaveAt = FirstWaveAt;
        bool _shiftWarned;

        public MatchSim(MatchConfig config)
        {
            Config = config;
            _random = new SimRandom(config.Seed);
            for (int team = 0; team < 2; team++)
            {
                AddStructure(team, UnitKind.Core, -1, 0, MapLayout.CorePosition(team));
                AddStructure(team, UnitKind.Guardian, -1, 0, MapLayout.GuardianPosition(team));
                for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                    for (int tier = 0; tier < 2; tier++)
                        AddStructure(team, UnitKind.Tower, lane, tier, MapLayout.TowerPosition(team, lane, tier));
            }
            for (int team = 0; team < 2; team++)
                for (int i = 0; i < config.Teams[team].Length; i++) AddHero(team, config.Teams[team][i]);
            foreach (var hero in Heroes) hero.DamagedByHeroAt = NewTimes(Heroes.Count);

            for (int i = 0; i < BossCamp; i++) _campRespawnAt[i] = MapLayout.Camps[i].Kind == CampKind.Elder ? 50f : 25f;
            _campRespawnAt[BossCamp] = 180f;
            _campRespawnAt[ShrineCamp] = 120f;
            SetUpSpots();
            SetUpBots();
            UpdateVision();
        }

        /// <summary>After losing a structure, a team's others are warded for a while so it can regroup.</summary>
        public bool IsWarded(int team) => _wardUntil[team] > Time;

        public Unit Find(int id) => _byId.TryGetValue(id, out var unit) ? unit : null;

        public void Step()
        {
            if (Winner >= 0) return;
            Events.Clear();
            Time += Dt;
            _tick++;

            TickBridges();
            TickWaves();
            TickCampSpawns();
            TickBots();
            // Alternate the order each step so neither team always acts first.
            bool reverse = (_tick & 1) == 0;
            for (int i = 0; i < Heroes.Count; i++) TickHero(Heroes[reverse ? Heroes.Count - 1 - i : i]);
            int count = Units.Count;
            for (int i = 0; i < count; i++)
            {
                Unit u = Units[reverse ? count - 1 - i : i];
                if (u.IsHero || !u.Alive) continue;
                TickBuffs(u);
                if (!u.Alive) continue;
                if (u.Kind == UnitKind.Minion) TickMinion(u);
                else if (u.IsStructure) TickStructure(u);
                else TickMonster(u);
            }
            TickProjectiles();
            TickZones();
            Separate();
            TickSpots();
            if (_tick % 3 == 0) UpdateVision();
            RemoveDead();
        }

        void Emit(SimEventType type, int source = -1, int target = -1, Vec2 position = default, float value = 0f,
            int index = -1, bool flag = false, Vec2 direction = default) =>
            Events.Add(new SimEvent { Type = type, Source = source, Target = target, Position = position, Value = value, Index = index, Flag = flag, Direction = direction });

        // ---- Setup -------------------------------------------------------------------------

        Unit Add(Unit unit)
        {
            unit.Id = _nextId++;
            unit.Hp = unit.Stats.Health;
            unit.Mana = unit.Stats.Mana;
            Units.Add(unit);
            _byId[unit.Id] = unit;
            return unit;
        }

        void AddStructure(int team, UnitKind kind, int lane, int tier, Vec2 position)
        {
            float health = kind == UnitKind.Core ? 7800f : kind == UnitKind.Guardian ? 7400f : tier == 0 ? 4800f : 6300f;
            Add(new Unit
            {
                Team = team, Kind = kind, Lane = lane, Tier = tier, Position = position, Home = position,
                Facing = new Vec2(team == 0 ? 1f : -1f, 0f), Radius = kind == UnitKind.Core ? 2.2f : 1.3f,
                AttackRange = kind == UnitKind.Core ? 0f : 8.5f, Ranged = true,
                Stats = new Stats { Health = health, Armor = 70, Resist = 70, Attack = 150, AttackSpeed = 0.85f },
            });
        }

        void AddHero(int team, int heroIndex)
        {
            HeroDef def = Catalog.Heroes[heroIndex];
            int slot = Heroes.Count;
            var hero = new Unit
            {
                Team = team, Kind = UnitKind.Hero, Hero = def, HeroSlot = slot, Stats = def.Base, Radius = 0.6f,
                AttackRange = def.AttackRange, Ranged = def.Ranged, Gold = 500f, TotalGold = 500f, Input = new HeroInput(),
                Position = SpawnSpot(team, slot), Facing = new Vec2(team == 0 ? 1f : -1f, 0f),
            };
            Add(hero);
            Heroes.Add(hero);
        }

        static Vec2 SpawnSpot(int team, int slot) => MapLayout.SpawnPoint(team) + new Vec2(0f, (slot % 5 - 2) * 1.6f);

        static float[] NewTimes(int n)
        {
            var times = new float[n];
            for (int i = 0; i < n; i++) times[i] = -100f;
            return times;
        }

        // ---- World events ------------------------------------------------------------------

        void TickBridges()
        {
            if (!_shiftWarned && Time >= NextShiftAt - ShiftWarning)
            {
                _shiftWarned = true;
                Emit(SimEventType.BridgeWarning, index: 1 - Nav.Phase, value: ShiftWarning);
                // The horn makes everyone think again.
                foreach (var mind in _minds) mind.NextReview = Time;
            }
            if (Time < NextShiftAt) return;

            Nav.Phase = 1 - Nav.Phase;
            NextShiftAt += ShiftInterval;
            _shiftWarned = false;
            foreach (var u in Units)
                if (u.Alive && !Nav.IsWalkable(u.Position) && u.DashTime <= 0f) u.Position = Nav.NearestWalkable(u.Position);
            Emit(SimEventType.BridgeShift, index: Nav.Phase);
            RaiseRunes();
        }

        void TickWaves()
        {
            if (Time < _nextWaveAt) return;
            _nextWaveAt += WaveInterval;
            _wave++;
            for (int team = 0; team < 2; team++)
                for (int lane = 0; lane < MapLayout.LaneCount; lane++)
                {
                    for (int i = 0; i < 3; i++) AddMinion(team, lane, MinionType.Blade, i);
                    for (int i = 0; i < 2; i++) AddMinion(team, lane, MinionType.Archer, i + 3);
                    if (_wave % 3 == 0) AddMinion(team, lane, MinionType.Brute, 5);
                }
            Emit(SimEventType.WaveSpawn, index: _wave);
        }

        void AddMinion(int team, int lane, MinionType type, int order)
        {
            Vec2[] path = MapLayout.LanePath(team, lane);
            Vec2 forward = (path[1] - path[0]).Normalized;
            Stats stats = type == MinionType.Blade
                ? new Stats { Health = 400, Attack = 17, Armor = 8, Resist = 4, AttackSpeed = 0.9f, MoveSpeed = 4.1f }
                : type == MinionType.Archer
                    ? new Stats { Health = 270, Attack = 25, Armor = 3, Resist = 4, AttackSpeed = 0.8f, MoveSpeed = 4.1f }
                    : new Stats { Health = 850, Attack = 42, Armor = 24, Resist = 8, AttackSpeed = 0.65f, MoveSpeed = 4.1f };
            float growth = 1f + 0.11f * Time / 60f;
            // Late in a match the boss's strength in the waves is meant to end it.
            if (_mightUntil[team] > Time) growth *= Time > 480f ? 1.6f : 1.3f;
            stats.Health *= growth;
            stats.Attack *= growth;

            Add(new Unit
            {
                Team = team, Kind = UnitKind.Minion, Minion = type, Lane = lane, LanePath = path, Waypoint = 1, Stats = stats,
                Radius = type == MinionType.Brute ? 0.75f : 0.5f, Ranged = type == MinionType.Archer,
                AttackRange = type == MinionType.Archer ? 5.5f : 1.4f, Facing = forward,
                Position = Nav.NearestWalkable(path[0] + forward * (8.5f - order * 1.1f)),
            });
        }

        void TickCampSpawns()
        {
            for (int i = 0; i < _campRespawnAt.Length; i++)
            {
                if (Time < _campRespawnAt[i]) continue;
                _campRespawnAt[i] = float.MaxValue;
                UnitKind kind = i < BossCamp ? UnitKind.Camp : i == BossCamp ? UnitKind.Boss : UnitKind.Shrine;
                CampKind camp = i < BossCamp ? MapLayout.Camps[i].Kind : CampKind.Lone;
                Vec2 home = i < BossCamp ? MapLayout.Camps[i].Center : i == BossCamp ? MapLayout.BossPosition : MapLayout.ShrinePosition;
                _campLeft[i] = kind == UnitKind.Camp && camp == CampKind.Pack ? 2 : 1;
                for (int n = 0; n < _campLeft[i]; n++)
                {
                    Vec2 at = _campLeft[i] == 1 ? home : home + new Vec2(0f, n == 0 ? 1.1f : -1.1f);
                    Add(new Unit
                    {
                        Team = Unit.Neutral, Kind = kind, Camp = camp, CampIndex = i, Position = at, Home = at, Facing = new Vec2(0f, home.Y > 0f ? -1f : 1f),
                        Stats = MonsterStats(kind, camp, 1f + 0.08f * Time / 60f),
                        Radius = kind == UnitKind.Boss ? 1.6f : kind == UnitKind.Shrine ? 1.2f : camp == CampKind.Elder ? 1.1f : camp == CampKind.Lone ? 0.9f : 0.65f,
                        AttackRange = kind == UnitKind.Boss ? 3f : 2f,
                    });
                }
            }
        }

        static Stats MonsterStats(UnitKind kind, CampKind camp, float growth)
        {
            switch (kind)
            {
                case UnitKind.Boss: return new Stats { Health = 4200 * growth, Attack = 125 * growth, Armor = 34, Resist = 34, AttackSpeed = 0.7f, MoveSpeed = 4f };
                case UnitKind.Shrine: return new Stats { Health = 1900 * growth, Attack = 75 * growth, Armor = 24, Resist = 24, AttackSpeed = 0.7f, MoveSpeed = 4.2f };
            }
            return camp == CampKind.Pack ? new Stats { Health = 430 * growth, Attack = 24 * growth, Armor = 8, Resist = 6, AttackSpeed = 0.75f, MoveSpeed = 4.8f }
                : camp == CampKind.Lone ? new Stats { Health = 900 * growth, Attack = 42 * growth, Armor = 14, Resist = 10, AttackSpeed = 0.7f, MoveSpeed = 4.4f }
                : new Stats { Health = 1450 * growth, Attack = 62 * growth, Armor = 20, Resist = 16, AttackSpeed = 0.7f, MoveSpeed = 4.2f };
        }

        /// <summary>Seconds until a camp returns, or 0 while it is alive.</summary>
        public float CampRespawnIn(int index) =>
            _campRespawnAt[index] == float.MaxValue ? 0f : Math.Max(0f, _campRespawnAt[index] - Time);

        // ---- Movement ----------------------------------------------------------------------

        /// <summary>Direction to walk to reach the goal, following a cached path around gaps.</summary>
        Vec2 SteerTo(Unit u, Vec2 goal)
        {
            bool goalMoved = Vec2.SqrDistance(goal, u.PathGoal) > 1f && Time >= u.RepathAt - 1f;
            if (u.PathPhase != Nav.Phase || goalMoved || Time >= u.RepathAt)
            {
                Nav.FindPath(u.Position, goal, u.Path);
                u.PathIndex = 0;
                u.PathGoal = goal;
                u.PathPhase = Nav.Phase;
                u.RepathAt = Time + 1.2f + (u.Id % 7) * 0.05f;
            }
            while (u.PathIndex < u.Path.Count && Vec2.SqrDistance(u.Position, u.Path[u.PathIndex]) < 0.2f) u.PathIndex++;
            return u.PathIndex < u.Path.Count ? (u.Path[u.PathIndex] - u.Position).Normalized : Vec2.Zero;
        }

        void Walk(Unit u, Vec2 direction)
        {
            if (!u.CanMove || direction.SqrLength < 1e-4f) return;
            u.Position = Nav.Slide(u.Position, u.Position + direction * (u.MoveSpeed * Dt));
            u.Facing = direction.Normalized;
        }

        void Separate()
        {
            for (int i = 0; i < Units.Count; i++)
            {
                Unit a = Units[i];
                if (!a.Alive || a.DashTime > 0f) continue;
                for (int j = i + 1; j < Units.Count; j++)
                {
                    Unit b = Units[j];
                    if (!b.Alive || b.DashTime > 0f || (a.IsStructure && b.IsStructure)) continue;
                    float reach = (a.Radius + b.Radius) * 0.9f;
                    Vec2 gap = b.Position - a.Position;
                    float sqr = gap.SqrLength;
                    if (sqr >= reach * reach) continue;

                    float distance = (float)Math.Sqrt(sqr);
                    Vec2 normal = distance > 0.01f ? gap * (1f / distance) : new Vec2(0f, (a.Id & 1) == 0 ? 1f : -1f);
                    float push = Math.Min(reach - distance, 6f * Dt);
                    if (a.IsStructure || b.IsStructure)
                    {
                        // Slip sideways as well, or a unit walking straight at a tower would never get past it.
                        Unit walker = a.IsStructure ? b : a;
                        var side = new Vec2(-normal.Y, normal.X);
                        float along = Vec2.Dot(side, walker.Facing);
                        if (along < -0.05f || (along < 0.05f && (walker.Id & 1) == 0)) side = -side;
                        walker.Position = Nav.Slide(walker.Position, walker.Position + side * (3f * Dt));
                    }
                    float shareA = a.IsStructure || a.IsMonster ? 0f : b.IsStructure || b.IsMonster ? 1f : 0.5f;
                    if (shareA > 0f) a.Position = Nav.Slide(a.Position, a.Position - normal * (push * shareA));
                    if (shareA < 1f && !b.IsStructure && !b.IsMonster)
                        b.Position = Nav.Slide(b.Position, b.Position + normal * (push * (1f - shareA)));
                }
            }
        }

        void RemoveDead()
        {
            for (int i = Units.Count - 1; i >= 0; i--)
            {
                Unit u = Units[i];
                if (u.Alive || u.IsHero) continue;
                Units.RemoveAt(i);
                _byId.Remove(u.Id);
            }
        }
    }
}
