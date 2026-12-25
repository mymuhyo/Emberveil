using System;

namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        const float ShareRadius = 14f, AssistWindow = 8f;

        void AddGold(Unit hero, float amount, bool announce)
        {
            hero.Gold += amount;
            hero.TotalGold += amount;
            if (announce) Emit(SimEventType.Gold, hero.Id, hero.Id, hero.Position, amount);
        }

        void AddXp(Unit hero, float amount)
        {
            if (hero.Level >= Catalog.MaxLevel) return;
            hero.Xp += amount;
            while (hero.Level < Catalog.MaxLevel && hero.Xp >= Catalog.XpToNext(hero.Level))
            {
                hero.Xp -= Catalog.XpToNext(hero.Level);
                hero.Level++;
                RefreshStats(hero);
                Emit(SimEventType.LevelUp, hero.Id, position: hero.Position, index: hero.Level);
            }
            if (hero.Level >= Catalog.MaxLevel) hero.Xp = 0f;
        }

        void RefreshStats(Unit hero)
        {
            Stats stats = hero.Hero.Base.Plus(hero.Hero.PerLevel, hero.Level - 1);
            foreach (int item in hero.Items) stats += Catalog.Items[item].Stats;
            stats.Crit = Math.Min(1f, stats.Crit);
            float health = stats.Health - hero.Stats.Health, mana = stats.Mana - hero.Stats.Mana;
            hero.Stats = stats;
            if (!hero.Alive) return;
            hero.Hp += Math.Max(0f, health);
            hero.Mana += Math.Max(0f, mana);
        }

        public bool CanBuy(Unit hero, int item) =>
            item >= 0 && item < Catalog.Items.Length && hero.Items.Count < Catalog.ItemSlots &&
            hero.Gold >= Catalog.Items[item].Cost && !hero.Items.Contains(item);

        void TryBuy(Unit hero, int item)
        {
            if (!CanBuy(hero, item)) return;
            hero.Gold -= Catalog.Items[item].Cost;
            hero.Items.Add(item);
            RefreshStats(hero);
            Emit(SimEventType.Buy, hero.Id, position: hero.Position, index: item);
        }

        /// <summary>The next item of the hero's suggested build that is not owned yet, or -1.</summary>
        public int RecommendedItem(Unit hero)
        {
            if (hero.Items.Count >= Catalog.ItemSlots) return -1;
            foreach (string id in hero.Hero.Build)
            {
                int index = Catalog.ItemIndex(id);
                if (!hero.Items.Contains(index)) return index;
            }
            return -1;
        }

        void Kill(Unit victim, Unit source)
        {
            victim.Alive = false;
            victim.Hp = 0f;
            if (victim.IsHero) PassBlessing(victim, source);
            victim.Buffs.Clear();
            victim.Windup = 0f;
            Emit(SimEventType.Death, source != null ? source.Id : -1, victim.Id, victim.Position);
            Unit killer = source != null && source.IsHero ? source : null;

            if (victim.IsHero) KillHero(victim, killer);
            else if (victim.Kind == UnitKind.Minion) RewardMinion(victim, killer);
            else if (victim.IsMonster) RewardMonster(victim, killer);
            else RewardStructure(victim, killer);
        }

        void KillHero(Unit victim, Unit killer)
        {
            victim.Deaths++;
            victim.RecallLeft = 0f;
            victim.CastingSlot = -1;
            victim.DashTime = 0f;
            victim.RespawnAt = Time + 5f + victim.Level * 1.4f + Time / 60f * 0.9f;

            if (killer == null || killer.Team == victim.Team)
            {
                // Finished by a tower or minion: credit the last enemy hero who hurt them.
                float latest = Time - AssistWindow;
                killer = null;
                foreach (var hero in Heroes)
                    if (hero.Team != victim.Team && victim.DamagedByHeroAt[hero.HeroSlot] > latest)
                    { latest = victim.DamagedByHeroAt[hero.HeroSlot]; killer = hero; }
            }

            int enemy = 1 - victim.Team;
            TeamKills[enemy]++;
            float xp = 110f + 38f * victim.Level;
            if (killer != null)
            {
                killer.Kills++;
                killer.Streak++;
                AddGold(killer, 210f + Math.Min(5, victim.Streak) * 50f, true);
                AddXp(killer, xp * 0.6f);
                foreach (var ally in Heroes)
                {
                    if (ally == killer || ally.Team != enemy) continue;
                    bool helped = Time - victim.DamagedByHeroAt[ally.HeroSlot] < AssistWindow;
                    bool near = ally.Alive && Vec2.Distance(ally.Position, victim.Position) < ShareRadius;
                    if (!helped && !near) continue;
                    if (helped) ally.Assists++;
                    AddGold(ally, helped ? 95f : 45f, true);
                    AddXp(ally, xp * 0.35f);
                }
            }
            Emit(SimEventType.HeroKill, killer != null ? killer.Id : -1, victim.Id, victim.Position, victim.Streak, enemy);
            victim.Streak = 0;
            for (int i = 0; i < victim.DamagedByHeroAt.Length; i++) victim.DamagedByHeroAt[i] = -100f;
        }

        void RewardMinion(Unit minion, Unit killer)
        {
            float gold = minion.Minion == MinionType.Brute ? 62f : minion.Minion == MinionType.Archer ? 33f : 38f;
            float xp = minion.Minion == MinionType.Brute ? 60f : 31f;
            gold *= 1f + 0.03f * Time / 60f;
            if (killer != null)
            {
                killer.LastHits++;
                AddGold(killer, gold, true);
            }
            ShareNearby(minion, 1 - minion.Team, killer, gold * 0.35f, xp);
        }

        void ShareNearby(Unit victim, int team, Unit killer, float gold, float xp)
        {
            int count = 0;
            foreach (var hero in Heroes) if (IsNear(hero, victim, team)) count++;
            if (count == 0) return;
            float each = xp * (1f + 0.35f * (count - 1)) / count;
            foreach (var hero in Heroes)
            {
                if (!IsNear(hero, victim, team)) continue;
                AddXp(hero, each);
                if (hero != killer) AddGold(hero, gold, false);
            }
        }

        static bool IsNear(Unit hero, Unit victim, int team) =>
            hero.Alive && hero.Team == team && Vec2.Distance(hero.Position, victim.Position) < ShareRadius;

        void RewardMonster(Unit monster, Unit killer)
        {
            if (--_campLeft[monster.CampIndex] == 0)
            {
                _campRespawnAt[monster.CampIndex] = Time + (monster.Kind != UnitKind.Camp ? 170f : monster.Camp == CampKind.Elder ? 100f : 70f);
                NoteCampTaken(monster, killer);
            }
            if (killer == null) return;
            if (monster.Kind == UnitKind.Camp)
            {
                bool pack = monster.Camp == CampKind.Pack, elder = monster.Camp == CampKind.Elder;
                AddGold(killer, pack ? 42f : elder ? 110f : 88f, true);
                AddXp(killer, pack ? 50f : elder ? 130f : 105f);
                Heal(killer, killer.Stats.Health * (pack ? 0.04f : 0.08f));
                if (elder) Bless(killer, BlessingTime);
                return;
            }

            bool boss = monster.Kind == UnitKind.Boss;
            if (boss) _mightUntil[killer.Team] = Time + 75f;
            foreach (var hero in Heroes)
            {
                if (hero.Team != killer.Team) continue;
                AddGold(hero, boss ? 150f : 70f, true);
                AddXp(hero, boss ? 150f : 70f);
                if (!hero.Alive) continue;
                if (boss) AddBuff(hero, BuffKind.Might, 75f, 1f, monster.Id);
                else
                {
                    Heal(hero, hero.Stats.Health * 0.3f);
                    AddBuff(hero, BuffKind.Speed, 25f, 0.12f, monster.Id);
                }
            }
            Emit(SimEventType.ObjectiveTaken, killer.Id, monster.Id, monster.Position, index: killer.Team, flag: boss);
        }

        void RewardStructure(Unit structure, Unit killer)
        {
            int enemy = 1 - structure.Team;
            Emit(SimEventType.StructureDown, killer != null ? killer.Id : -1, structure.Id, structure.Position, index: structure.Team);
            if (structure.Kind == UnitKind.Core)
            {
                Winner = enemy;
                Emit(SimEventType.MatchEnd, index: enemy);
                return;
            }
            _wardUntil[structure.Team] = Time + WardTime;
            foreach (var hero in Heroes)
            {
                if (hero.Team != enemy) continue;
                AddGold(hero, structure.Tier == 0 ? 110f : 140f, true);
                AddXp(hero, 80f);
            }
            if (killer != null) AddGold(killer, 80f, true);
        }
    }
}
