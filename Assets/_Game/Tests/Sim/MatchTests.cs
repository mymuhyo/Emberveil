using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Emberveil.Sim.Tests
{
    /// <summary>Rules checked through the public simulation, with one hand-driven hero and passive bots far away.</summary>
    public class MatchTests
    {
        const int Orrin = 0, Brakka = 1, Sable = 2, Ilyra = 3, Tamsin = 4;

        static MatchSim Duel(int mine, int theirs) => new MatchSim(new MatchConfig
        {
            Teams = new[] { new[] { mine }, new[] { theirs } }, PlayerSlot = 0,
        });

        /// <summary>Puts both heroes in the open centre, facing each other.</summary>
        static void Stage(MatchSim sim, float gap)
        {
            Unit a = sim.Heroes[0], b = sim.Heroes[1];
            a.Position = new Vec2(-gap / 2f, 0f); a.Facing = new Vec2(1f, 0f);
            b.Position = new Vec2(gap / 2f, 0f); b.Facing = new Vec2(-1f, 0f);
        }

        static void Run(MatchSim sim, float seconds, Action each = null)
        {
            for (int i = 0; i < seconds / MatchSim.Dt; i++) { each?.Invoke(); sim.Step(); }
        }

        [Test]
        public void TheCoreStandsInTheMiddleOfItsPlazaAndMinionsStartClearOfIt()
        {
            for (int team = 0; team < 2; team++) Assert.AreEqual(0f, Vec2.Distance(MapLayout.BasePosition(team), MapLayout.CorePosition(team)), 0.01f);
            var sim = Duel(Orrin, Orrin);
            int waves = 0;
            Run(sim, 100f, () =>
            {
                if (!sim.Events.Any(e => e.Type == SimEventType.WaveSpawn)) return;
                waves++;
                foreach (Unit minion in sim.Units.Where(u => u.Kind == UnitKind.Minion))
                    foreach (Unit building in sim.Units.Where(u => u.IsStructure))
                        Assert.GreaterOrEqual(Vec2.Distance(minion.Position, building.Position), minion.Radius + building.Radius - 0.1f, $"a {minion.Minion} minion of lane {minion.Lane} starts inside a {building.Kind}");
            });
            Assert.GreaterOrEqual(waves, 3, "the wave with the brute was not checked");
        }

        [Test]
        public void ArmourReducesDamage()
        {
            var sim = Duel(Tamsin, Orrin);
            Stage(sim, 4f);
            Unit a = sim.Heroes[0], b = sim.Heroes[1];
            var damage = new List<float>();
            for (int i = 0; i < 30 && damage.Count == 0; i++)
            {
                a.Input.Attack = true;
                sim.Step();
                damage.AddRange(sim.Events.Where(e => e.Type == SimEventType.Damage && e.Source == a.Id && e.Target == b.Id).Select(e => e.Value));
            }
            Assert.IsNotEmpty(damage, "the attack never landed");
            Assert.AreEqual(a.Stats.Attack * 100f / (100f + b.Stats.Armor), damage[0], 0.5f);
        }

        [Test]
        public void AbilitiesSpendManaAndGoOnCooldown()
        {
            var sim = Duel(Ilyra, Orrin);
            Stage(sim, 6f);
            Unit a = sim.Heroes[0], b = sim.Heroes[1];
            float mana = a.Mana, health = b.Hp;
            a.Input.CastSlot = 0;
            a.Input.Aim = new Vec2(6f, 0f);
            Run(sim, 0.7f);
            Assert.Less(a.Mana, mana);
            Assert.Greater(a.Cooldowns[0], 0f);
            Assert.Less(b.Hp, health);
            Assert.IsTrue(b.Has(BuffKind.Burn), "Afterburn was not applied");
            Assert.IsFalse(sim.CanCast(a, 0));
        }

        [Test]
        public void UltimateIsLockedUntilLevelFour()
        {
            Assert.AreEqual(0, Catalog.AbilityRank(3, 2));
            Assert.AreEqual(1, Catalog.AbilityRank(4, 2));
            Assert.AreEqual(1, Catalog.AbilityRank(1, 0));
            Assert.AreEqual(0, Catalog.AbilityRank(1, 1));
        }

        [Test]
        public void KillsGiveGoldAndTheVictimRespawns()
        {
            var sim = Duel(Brakka, Ilyra);
            Stage(sim, 1.8f);
            Unit a = sim.Heroes[0], b = sim.Heroes[1];
            b.Hp = 10f;
            float gold = a.TotalGold;
            for (int i = 0; i < 60 && b.Alive; i++) { a.Input.Attack = true; sim.Step(); }
            Assert.IsFalse(b.Alive);
            Assert.AreEqual(1, a.Kills);
            Assert.AreEqual(1, sim.TeamKills[0]);
            Assert.GreaterOrEqual(a.TotalGold, gold + 200f);
            a.Input.Attack = false;
            Run(sim, b.RespawnAt - sim.Time + 0.2f);
            Assert.IsTrue(b.Alive);
        }

        [Test]
        public void StructuresFallInOrder()
        {
            var sim = Duel(Orrin, Orrin);
            Unit outer = sim.FindStructure(1, UnitKind.Tower, 1, 0), inner = sim.FindStructure(1, UnitKind.Tower, 1, 1);
            Unit guardian = sim.FindStructure(1, UnitKind.Guardian, -1, 0), core = sim.FindStructure(1, UnitKind.Core, -1, 0);
            Assert.IsTrue(sim.IsVulnerable(outer));
            Assert.IsFalse(sim.IsVulnerable(inner) || sim.IsVulnerable(guardian) || sim.IsVulnerable(core));
            outer.Alive = false;
            Assert.IsTrue(sim.IsVulnerable(inner));
            inner.Alive = false;
            Assert.IsTrue(sim.IsVulnerable(guardian));
            Assert.IsFalse(sim.IsVulnerable(core));
            guardian.Alive = false;
            Assert.IsTrue(sim.IsVulnerable(core));
        }

        [Test]
        public void DestroyingTheCoreWins()
        {
            var sim = Duel(Brakka, Orrin);
            foreach (var u in sim.Units.Where(u => u.IsStructure && u.Team == 1 && u.Kind != UnitKind.Core)) u.Alive = false;
            Unit core = sim.FindStructure(1, UnitKind.Core, -1, 0), a = sim.Heroes[0];
            core.Hp = 5f;
            a.Position = core.Position + new Vec2(-3.5f, 0f);
            for (int i = 0; i < 60 && sim.Winner < 0; i++) { a.Input.Attack = true; a.Input.Focus = AttackFocus.Structures; sim.Step(); }
            Assert.AreEqual(0, sim.Winner);
        }

        [Test]
        public void BrushHidesHeroesFromOutside()
        {
            var sim = Duel(Tamsin, Sable);
            Unit a = sim.Heroes[0], b = sim.Heroes[1];
            // Beside Dawn's middle tower, so the bot in the brush does not dare to attack and give itself away.
            Disc patch = MapLayout.Brush.First(d => MapLayout.DistanceToLane(d.Center, MapLayout.Middle) < 5f && d.Center.X < 0f);
            void Place(Vec2 mine) { a.Position = mine; b.Position = patch.Center; b.Input.Move = Vec2.Zero; }
            Vec2 outside = patch.Center + new Vec2(-4f, 0f);
            Run(sim, 0.4f, () => Place(outside));
            Assert.IsFalse(b.VisibleTo[0], "seen from outside the brush");
            Run(sim, 0.4f, () => Place(patch.Center + new Vec2(1f, 0f)));
            Assert.IsTrue(b.VisibleTo[0], "not seen from inside the same brush");
        }

        [Test]
        public void EnemiesCannotAttackAHeroHiddenInAnyBrush()
        {
            for (int i = 0; i < MapLayout.Brush.Length; i++)
            {
                Disc patch = MapLayout.Brush[i];
                for (int phase = 0; phase < 2; phase++) Assert.IsTrue(MapLayout.IsGround(patch.Center, phase), $"brush {i} cannot be walked into");
                var sim = Duel(Orrin, Tamsin);
                Unit hider = sim.Heroes[0], hunter = sim.Heroes[1];
                // Some patches lean on a wall, so the hunter comes from an open side.
                Vec2 side = new[] { new Vec2(1f, 0f), new Vec2(-1f, 0f), new Vec2(0f, 1f), new Vec2(0f, -1f) }
                    .First(d => MapLayout.IsGround(patch.Center + d * (patch.Radius + 1f), 0));
                Vec2 hiding = patch.Center + new Vec2(-side.Y, side.X) * (patch.Radius * 0.6f);
                void Hold()
                {
                    hider.Position = hiding;
                    hunter.Position = patch.Center + side * (patch.Radius + 0.6f);
                    hider.Input.Move = hunter.Input.Move = Vec2.Zero;
                    hunter.Input.Attack = true;
                }
                Run(sim, 0.3f, Hold);
                int hits = 0;
                Run(sim, 3f, () => { Hold(); foreach (var e in sim.Events) if (e.Type == SimEventType.AttackHit && e.Target == hider.Id) hits++; });
                Assert.IsTrue(sim.IsHidden(hider), $"brush {i} does not hide");
                Assert.AreEqual(0, hits, $"attacked while hidden in brush {i}");

                // Fighting back gives the hider away, and only for a moment.
                Run(sim, 1.5f, () => { Hold(); hider.Input.Attack = true; hider.Position = patch.Center + side * (patch.Radius * 0.9f); });
                Assert.IsFalse(sim.IsHidden(hider), $"attacking from brush {i} should reveal");
                hider.Input.Attack = false;
                Run(sim, 2f, Hold);
                Assert.IsTrue(sim.IsHidden(hider), $"brush {i} does not hide again");
            }
        }

        [Test]
        public void AttackingFromAboveGivesTheAttackerAway()
        {
            var sim = Duel(Tamsin, Orrin);
            Unit archer = sim.Heroes[0], victim = sim.Heroes[1];
            Hill hill = MapLayout.Hills[0];
            void Hold()
            {
                archer.Position = hill.Center + new Vec2(-4f, 0f);
                victim.Position = hill.Center + new Vec2(-8.5f, 0f);
                victim.Input.Move = Vec2.Zero;
                victim.Input.Attack = false;
            }
            Run(sim, 0.4f, Hold);
            Assert.IsTrue(victim.VisibleTo[0], "the hill should see down");
            Assert.IsFalse(archer.VisibleTo[1], "nobody should see up the hill");
            Run(sim, 1f, () => { Hold(); archer.Input.Attack = true; });
            Assert.IsTrue(archer.VisibleTo[1], "attacking should show the archer");
            archer.Input.Attack = false;
            Run(sim, 2.5f, Hold);
            Assert.IsFalse(archer.VisibleTo[1], "and only for a moment");
        }

        [Test]
        public void BuyingAnItemChangesStats()
        {
            var sim = Duel(Brakka, Orrin);
            Unit a = sim.Heroes[0];
            int boots = Catalog.ItemIndex("drift_boots");
            float speed = a.Stats.MoveSpeed;
            a.Input.BuyItem = boots;
            sim.Step();
            Assert.Contains(boots, a.Items);
            Assert.Greater(a.Stats.MoveSpeed, speed);
            Assert.IsFalse(sim.CanBuy(a, boots), "bought the same item twice");
        }

        [Test]
        public void EveryBuildUsesRealItems()
        {
            foreach (var hero in Catalog.Heroes)
            {
                Assert.AreEqual(Catalog.ItemSlots, hero.Build.Distinct().Count(), hero.Name);
                foreach (string id in hero.Build) Assert.GreaterOrEqual(Catalog.ItemIndex(id), 0, id);
            }
        }

        [Test]
        public void NobodyIsLeftOffTheGroundWhenBridgesShift()
        {
            var sim = new MatchSim(new MatchConfig { Seed = 5 });
            while (sim.Time < MatchSim.FirstShiftAt - 0.05f) sim.Step();
            Unit a = sim.Heroes[0];
            a.Position = new Vec2(-8.5f, 24f); // On a bridge that is about to go.
            Run(sim, 0.3f);
            Assert.AreEqual(1, sim.Nav.Phase);
            foreach (var u in sim.Units.Where(u => u.Alive && u.DashTime <= 0f)) Assert.IsTrue(sim.Nav.IsWalkable(u.Position), $"{u.Kind} at {u.Position}");
        }

        [Test]
        public void SameSeedReplaysIdentically()
        {
            var a = new MatchSim(new MatchConfig { Seed = 11 });
            var b = new MatchSim(new MatchConfig { Seed = 11 });
            for (int i = 0; i < 30 * 90; i++) { a.Step(); b.Step(); }
            for (int i = 0; i < a.Heroes.Count; i++)
            {
                Assert.AreEqual(a.Heroes[i].Position, b.Heroes[i].Position);
                Assert.AreEqual(a.Heroes[i].TotalGold, b.Heroes[i].TotalGold);
            }
        }
    }
}
