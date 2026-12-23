using System;
using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Turns simulation events into effects, projectiles, camera shake and sound.</summary>
    [RequireComponent(typeof(Vfx))]
    public sealed class CombatFx : MonoBehaviour
    {
        sealed class Shot
        {
            public Transform Transform;
            public TrailRenderer Trail;
            public MeshFilter Mesh;
            public Material Body, TrailMaterial;
            public Vector3 From, To;
            public Color Color;
            public float Height, Sparkle;
            public bool Alive;
        }

        struct Later { public float At; public Action Run; }

        public MatchRunner Runner;
        public CameraRig Rig;

        Vfx _fx;
        readonly Dictionary<int, Shot> _shots = new Dictionary<int, Shot>();
        readonly Stack<Shot> _spare = new Stack<Shot>();
        readonly List<int> _finished = new List<int>();
        readonly List<Later> _later = new List<Later>();
        readonly Dictionary<int, Transform> _bubbles = new Dictionary<int, Transform>();
        Mesh _arrow, _orb;
        float _ambient;

        static readonly int ColorId = Shader.PropertyToID("_Color"), BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_Emission");

        void Awake()
        {
            _fx = GetComponent<Vfx>();
            _arrow = Resources.Load<Mesh>("Meshes/arrow");
            _orb = Resources.Load<Mesh>("Meshes/orb");
            Runner.Happened += React;
        }

        void OnDestroy() { if (Runner != null) Runner.Happened -= React; }

        public void Clear()
        {
            foreach (var shot in _shots.Values) Retire(shot);
            _shots.Clear();
            _later.Clear();
            foreach (var bubble in _bubbles.Values) bubble.gameObject.SetActive(false);
            _fx.Clear();
        }

        void After(float delay, Action run) => _later.Add(new Later { At = Time.time + delay, Run = run });

        void Update()
        {
            if (Runner.Sim == null) return;
            for (int i = 0; i < _later.Count; i++)
            {
                if (_later[i].At > Time.time) continue;
                Action run = _later[i].Run;
                _later.RemoveAt(i--);
                run();
            }
            UpdateShots();
            UpdateAuras();
        }

        // ---- Projectiles -------------------------------------------------------------------

        void UpdateShots()
        {
            foreach (var shot in _shots.Values) shot.Alive = false;
            foreach (var p in Runner.Sim.Projectiles)
            {
                if (!_shots.TryGetValue(p.Id, out var shot)) _shots[p.Id] = shot = Launch(p);
                shot.Alive = true;
                Vector3 goal = UnitView.Flat(p.Position) + Vector3.up * shot.Height;
                Unit target = p.TargetId >= 0 ? Runner.Sim.Find(p.TargetId) : null;
                if (target != null) shot.Height = Mathf.Lerp(shot.Height, 1.2f, Time.deltaTime * 6f);
                shot.Transform.position = Vector3.MoveTowards(shot.Transform.position, goal, p.Speed * 1.6f * Time.deltaTime + 0.01f);
                if ((shot.Transform.position - goal).sqrMagnitude > 9f) shot.Transform.position = goal;
                if (p.Direction.SqrLength > 0.01f) shot.Transform.rotation = Quaternion.LookRotation(UnitView.Flat(p.Direction));
                if (shot.Sparkle > 0f && UnityEngine.Random.value < shot.Sparkle * Time.deltaTime)
                    _fx.Dot(shot.Transform.position + UnityEngine.Random.insideUnitSphere * 0.25f, UnityEngine.Random.insideUnitSphere * 0.8f, 0.28f, shot.Color, 0.4f);
            }
            _finished.Clear();
            foreach (var pair in _shots) if (!pair.Value.Alive) _finished.Add(pair.Key);
            foreach (int id in _finished) { Retire(_shots[id]); _shots.Remove(id); }
        }

        Shot Launch(Projectile p)
        {
            Shot shot = _spare.Count > 0 ? _spare.Pop() : CreateShot();
            Unit source = Runner.Sim.Find(p.SourceId);
            string hero = source?.Hero?.Id;
            Color color = Palette.Team(p.Team);
            float size = 0.3f, width = 0.3f, time = 0.16f;
            bool arrow = false;
            shot.Height = 1.3f;
            shot.Sparkle = 0f;
            if (source != null && source.IsStructure) { size = 0.55f; width = 0.6f; time = 0.28f; shot.Height = Runner.ViewOf(source.Id).Look.BarHeight - 1.6f; shot.Sparkle = 30f; }
            else if (hero == "tamsin")
            {
                arrow = true;
                color = p.Crit ? Palette.Gold : Palette.Gale;
                size = p.Slot == 2 ? 2.6f : p.Slot == 0 ? 1.5f : 0.85f;
                width = p.Slot == 2 ? 1.5f : p.Slot == 0 ? 0.7f : 0.22f;
                time = p.Slot == 2 ? 0.45f : 0.2f;
                shot.Sparkle = p.Slot >= 0 ? 60f : 0f;
            }
            else if (hero == "sable") { arrow = true; color = Palette.Shadow; size = 0.7f; width = 0.3f; }
            else if (hero == "ilyra") { color = Palette.Ember; size = p.Slot >= 0 ? 0.62f : 0.32f; width = p.Slot >= 0 ? 0.9f : 0.35f; time = 0.25f; shot.Sparkle = p.Slot >= 0 ? 90f : 14f; }
            else if (source != null && source.Kind == UnitKind.Minion) { size = 0.2f; width = 0.2f; shot.Height = 0.9f; }

            shot.Color = color;
            shot.Mesh.sharedMesh = arrow ? _arrow : _orb;
            shot.Transform.localScale = Vector3.one * size;
            shot.Body.SetColor(BaseColor, color);
            shot.Body.SetColor(Emission, color * 1.3f);
            shot.Trail.startWidth = width;
            shot.Trail.endWidth = 0f;
            shot.Trail.time = time;
            shot.TrailMaterial.SetColor(ColorId, color * 1.4f);
            Vector3 from = source != null ? UnitView.Flat(source.Position) : UnitView.Flat(p.Position);
            shot.Transform.position = from + Vector3.up * shot.Height + UnitView.Flat(p.Direction) * 0.6f;
            shot.Transform.gameObject.SetActive(true);
            shot.Trail.Clear();
            return shot;
        }

        Shot CreateShot()
        {
            var go = new GameObject("Shot", typeof(MeshFilter), typeof(MeshRenderer), typeof(TrailRenderer));
            go.transform.SetParent(transform, false);
            var shot = new Shot { Transform = go.transform, Trail = go.GetComponent<TrailRenderer>(), Mesh = go.GetComponent<MeshFilter>() };
            shot.Body = new Material(Resources.Load<Material>("Materials/Shot"));
            shot.TrailMaterial = new Material(Resources.Load<Material>("Materials/GlowStreak"));
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = shot.Body;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shot.Trail.sharedMaterial = shot.TrailMaterial;
            shot.Trail.minVertexDistance = 0.15f;
            shot.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return shot;
        }

        void Retire(Shot shot) { shot.Transform.gameObject.SetActive(false); _spare.Push(shot); }

        // ---- Lasting effects on units ------------------------------------------------------

        void UpdateAuras()
        {
            _ambient += Time.deltaTime;
            bool tick = _ambient >= 0.07f;
            if (tick) _ambient = 0f;
            foreach (var view in Runner.Views)
            {
                Unit u = view.Unit;
                if (!u.IsHero && u.Buffs.Count == 0) continue;
                bool on = view.Shown && u.Alive;
                if (u.IsHero) UpdateBubble(view, on && u.Has(BuffKind.Shield));
                if (!on || !tick) continue;
                Vector3 at = view.Position;
                if (u.Has(BuffKind.Burn)) _fx.Dot(at + Around(0.5f, 1.2f), Vector3.up * 2f, 0.42f, Palette.Ember, 0.45f);
                if (u.Has(BuffKind.Stun)) { float a = Time.time * 6f; _fx.Star(at + new Vector3(Mathf.Cos(a) * 0.6f, view.Look.BarHeight - 0.35f, Mathf.Sin(a) * 0.6f), 0.8f, Palette.Gold, 0.3f); }
                if (u.Has(BuffKind.Root)) _fx.Dot(at + Around(0.7f, 0.2f), Vector3.up * 0.5f, 0.4f, Palette.Frost, 0.5f);
                if (u.Has(BuffKind.Slow)) _fx.Dot(at + Around(0.6f, 0.15f), Vector3.zero, 0.3f, Palette.Frost, 0.4f);
                if (u.Has(BuffKind.LifeSteal)) _fx.Dot(at + Around(0.6f, 0.4f), Vector3.up * 2.6f, 0.36f, Palette.Danger, 0.45f);
                else if (u.Has(BuffKind.Speed)) _fx.Dot(at + Around(0.4f, 0.3f), -UnitView.Flat(u.Facing) * 2f, 0.26f, Palette.Gale, 0.35f);
                if (u.Has(BuffKind.AttackSpeed)) _fx.Dot(at + Around(0.6f, 1.4f), Vector3.up * 0.6f, 0.22f, Palette.Gale, 0.4f);
                if (u.Has(BuffKind.Might)) _fx.Dot(at + Around(0.7f, 0.2f), Vector3.up * 2.4f, 0.34f, Palette.Gold, 0.6f);
                if (u.RecallLeft > 0f) { _fx.Column(at, 0.9f, 1.8f, 2, Palette.Team(u.Team)); if (UnityEngine.Random.value < 0.12f) _fx.Ring(at, 1.5f, Palette.Team(u.Team), 0.7f); }
                if (u.DashTime > 0f) _fx.Dot(at + Vector3.up, Vector3.zero, 1.1f, HeroColor(u), 0.3f);
            }
        }

        static Vector3 Around(float radius, float height)
        {
            Vector2 p = UnityEngine.Random.insideUnitCircle * radius;
            return new Vector3(p.x, UnityEngine.Random.value * height + 0.1f, p.y);
        }

        void UpdateBubble(UnitView view, bool on)
        {
            _bubbles.TryGetValue(view.Unit.HeroSlot, out var bubble);
            if (!on) { if (bubble != null && bubble.gameObject.activeSelf) bubble.gameObject.SetActive(false); return; }
            if (bubble == null)
            {
                var go = new GameObject("Shield", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = _orb;
                go.GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Materials/Bubble");
                go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _bubbles[view.Unit.HeroSlot] = bubble = go.transform;
            }
            bubble.gameObject.SetActive(true);
            bubble.position = view.Position + Vector3.up * 1.25f;
            bubble.localScale = Vector3.one * (3.1f + Mathf.Sin(Time.time * 5f) * 0.06f);
        }

        // ---- Events ------------------------------------------------------------------------

        static Color HeroColor(Unit u) => u?.Hero == null ? Palette.Neutral : u.Hero.Id switch
        {
            "orrin" => Palette.Bell, "brakka" => Palette.Ember, "sable" => Palette.Shadow, "ilyra" => Palette.Ember, _ => Palette.Gale,
        };

        bool Seen(UnitView view) => view != null && view.Shown;
        bool Mine(int id) => Runner.Player != null && id == Runner.Player.Id;

        void React(SimEvent e)
        {
            Unit source = e.Source >= 0 ? Runner.Sim.Find(e.Source) : null;
            UnitView from = Runner.ViewOf(e.Source), to = Runner.ViewOf(e.Target);
            Vector3 at = UnitView.Flat(e.Position);
            switch (e.Type)
            {
                case SimEventType.Attack:
                    if (Seen(from) && source != null && !source.Ranged && (source.IsHero || source.IsMonster))
                    {
                        Color slash = source.IsHero ? HeroColor(source) : Palette.Neutral;
                        UnitView swinger = from;
                        After(e.Value * 0.2f, () => { if (Seen(swinger)) _fx.Arc(swinger.Chest, swinger.transform.forward, 1.3f * swinger.Look.Scale, 110f, 7, slash); });
                    }
                    break;
                case SimEventType.AttackHit:
                    if (!Seen(to)) break;
                    Color spark = e.Flag ? Palette.Gold : new Color(1f, 0.92f, 0.78f);
                    bool important = Mine(e.Source) || Mine(e.Target);
                    _fx.Star(to.Chest, e.Flag ? 2.2f : important ? 1.4f : 0.8f, spark);
                    _fx.Sparks(to.Chest, e.Flag ? 9 : important ? 5 : 2, 6f, spark);
                    if (e.Flag && Mine(e.Source)) Rig.Shake(0.22f);
                    Sfx.At(source != null && source.IsStructure ? "tower_hit" : source != null && source.Ranged ? "hit_arrow" : "hit_blade", to.Position, important ? 0.9f : 0.35f);
                    break;
                case SimEventType.AbilityHit:
                    if (!Seen(to)) break;
                    Color hit = HeroColor(source);
                    _fx.Star(to.Chest, 2.4f, hit);
                    _fx.Sparks(to.Chest, 8, 8f, hit);
                    if (Mine(e.Source) || Mine(e.Target)) Rig.Shake(0.2f);
                    Sfx.At("hit_magic", to.Position, 0.7f);
                    break;
                case SimEventType.Cast: if (Seen(from)) Cast(source, from, e); break;
                case SimEventType.DashEnd:
                    if (!Seen(from)) break;
                    if (source.Hero.Id == "brakka") Slam(at, e.Value, Palette.Ember, 0.4f);
                    else { _fx.Ring(at, Mathf.Max(1.4f, e.Value), HeroColor(source), 0.3f); _fx.Dust(at, 4, 0.7f); }
                    break;
                case SimEventType.ZoneHit:
                    if (source != null && source.Hero.Id == "ilyra" && e.Index == 1) Frostbloom(at, e.Value); else Starfall(at, e.Value);
                    break;
                case SimEventType.Resonance:
                    if (!Seen(from)) break;
                    _fx.Ring(at, e.Value, Palette.Bell, 0.4f);
                    Sfx.At("bell_soft", at, 0.6f);
                    break;
                case SimEventType.Heal: if (Seen(from) && e.Value > 25f) _fx.Burst(from.Chest, 3, 1.4f, 0.3f, Palette.Heal, 0.6f, 1f); break;
                case SimEventType.LevelUp:
                    if (!Seen(from)) break;
                    _fx.Column(from.Position, 0.9f, 2.6f, 16, Palette.Gold);
                    _fx.Ring(from.Position, 2f, Palette.Gold, 0.6f);
                    if (Mine(e.Source)) Sfx.Ui("level_up");
                    break;
                case SimEventType.Respawn:
                case SimEventType.RecallDone:
                    if (Seen(from) || Mine(e.Source)) { _fx.Column(at, 1f, 3.4f, 22, Palette.Team(source.Team)); _fx.Ring(at, 2.4f, Palette.Team(source.Team), 0.6f); }
                    if (Mine(e.Source)) { Rig.Snap(at); Sfx.Ui("respawn"); }
                    break;
                case SimEventType.RecallStart: if (Mine(e.Source)) Sfx.Ui("recall"); break;
                case SimEventType.Death: Fall(e, to, at); break;
                case SimEventType.StructureDown:
                    _fx.Shards(at + Vector3.up * 2f, 26, 6f, 0.75f, Palette.Stone, 1.3f);
                    _fx.Star(at + Vector3.up * 3f, 9f, Palette.Team(e.Index), 0.4f);
                    _fx.Ring(at, 7f, Palette.Team(e.Index), 0.8f);
                    _fx.Dust(at, 18, 2.2f, 2.2f, 0.6f);
                    Rig.ShakeAt(at, 0.9f);
                    Sfx.At("collapse", at, 1f);
                    break;
                case SimEventType.ObjectiveTaken:
                    foreach (var view in Runner.Views) if (view.Unit.IsHero && view.Unit.Team == e.Index && Seen(view)) _fx.Column(view.Position, 0.9f, 3f, 18, Palette.Gold, 1f);
                    break;
                case SimEventType.BridgeShift: Rig.Shake(0.35f); break;
                case SimEventType.Gold: if (Mine(e.Source)) Sfx.Ui("coin", 0.5f); break;
            }
        }

        void Fall(SimEvent e, UnitView victim, Vector3 at)
        {
            if (!Seen(victim)) return;
            Color color = Palette.Team(victim.Unit.Team);
            bool big = victim.Unit.IsHero || victim.Unit.IsMonster;
            _fx.Burst(victim.Chest, big ? 16 : 6, big ? 3.5f : 2f, big ? 0.5f : 0.32f, color, big ? 0.9f : 0.55f, 0.8f);
            _fx.Dust(at, big ? 7 : 3, 0.8f);
            if (big) { _fx.Ring(at, 2.6f, color, 0.5f); Rig.ShakeAt(at, Mine(e.Source) || Mine(e.Target) ? 0.55f : 0.25f); }
            Sfx.At(victim.Unit.IsHero ? "hero_down" : "minion_down", at, big ? 0.9f : 0.25f);
        }

        // ---- Abilities ---------------------------------------------------------------------

        void Cast(Unit source, UnitView view, SimEvent e)
        {
            AbilityDef ability = source.Hero.Abilities[e.Index];
            Color color = HeroColor(source);
            Vector3 aim = UnitView.Flat(e.Direction), forward = aim.sqrMagnitude > 0.01f ? aim.normalized : view.transform.forward;
            Sfx.At($"{source.Hero.Id}_{e.Index + 1}", view.Position, 0.95f);
            _fx.Glow(view.Position, 1.6f, color.WithAlpha(0.6f), 0.3f + e.Value);
            switch (source.Hero.Id + e.Index)
            {
                case "orrin0":
                    After(e.Value, () =>
                    {
                        Vector3 origin = view.Position;
                        for (int wave = 0; wave < 3; wave++)
                        {
                            float reach = 1.6f + wave * 1.8f;
                            After(wave * 0.06f, () => _fx.Arc(origin + Vector3.up * 0.7f, forward, reach, ability.Radius * 2f, 9 + wavePoints(reach), Palette.Bell, 0.42f, 0.3f));
                        }
                    });
                    break;
                case "orrin1":
                    _fx.Ring(view.Position, ability.Range, Palette.Bell, 0.6f);
                    _fx.Column(view.Position, 1.1f, 2.2f, 14, Palette.Bell);
                    break;
                case "orrin2":
                    _fx.Star(view.Position + Vector3.up * 3f, 4f, Palette.Bell, e.Value);
                    After(e.Value, () => { Slam(view.Position, ability.Radius, Palette.Bell, 0.75f); After(0.1f, () => _fx.Ring(view.Position, ability.Radius * 0.7f, Palette.Bell, 0.5f)); });
                    break;
                case "brakka0": _fx.Dust(view.Position, 6, 1f); break;
                case "brakka1":
                    After(e.Value, () =>
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float r = ability.Radius * (0.55f + 0.2f * i);
                            After(i * 0.07f, () => _fx.Arc(view.Position + Vector3.up * 0.9f, view.transform.forward, r, 350f, 20, Palette.Ember, 0.4f, 0.32f));
                        }
                        _fx.Ring(view.Position, ability.Radius, Palette.Ember, 0.35f);
                    });
                    break;
                case "brakka2":
                    _fx.Column(view.Position, 1.1f, 3f, 24, Palette.Danger, 0.9f);
                    _fx.Ring(view.Position, 3f, Palette.Danger, 0.5f);
                    Rig.ShakeAt(view.Position, 0.3f);
                    break;
                case "sable0": _fx.Burst(view.Chest, 10, 1.5f, 0.6f, Palette.Shadow, 0.5f, 0f); break;
                case "sable1": _fx.Star(view.Chest + forward, 1.6f, Palette.Shadow); break;
                case "sable2":
                    _fx.Burst(view.Chest, 18, 2.2f, 0.8f, Palette.Shadow, 0.7f, 0f);
                    UnitView victim = Runner.ViewOf(e.Target);
                    After(e.Value + 0.04f, () =>
                    {
                        if (victim == null) return;
                        _fx.Arc(victim.Chest, -victim.transform.forward, 0.9f, 220f, 14, Palette.Shadow, 0.55f, 0.35f);
                        _fx.Star(victim.Chest, 4f, Palette.Shadow, 0.28f);
                        _fx.Ring(victim.Position, 2.2f, Palette.Shadow, 0.35f);
                        Rig.ShakeAt(victim.Position, 0.4f);
                    });
                    break;
                case "ilyra0": _fx.Star(view.Chest + forward * 0.8f, 1.8f, Palette.Ember); break;
                case "ilyra1": _fx.Burst(view.Chest, 6, 1.6f, 0.35f, Palette.Frost, 0.5f); break;
                case "ilyra2": _fx.Column(view.Position, 1.2f, 3.4f, 26, Palette.Ember, 1f); _fx.Ring(view.Position, 2.4f, Palette.Ember, 0.5f); break;
                case "tamsin0": _fx.Star(view.Chest + forward * 0.8f, 1.8f, Palette.Gale); break;
                case "tamsin1": _fx.Ring(view.Position, 1.6f, Palette.Gale, 0.3f); break;
                case "tamsin2":
                    _fx.Star(view.Chest + forward, 3f, Palette.Gold, e.Value);
                    After(e.Value, () => { _fx.Ring(view.Position, 2.6f, Palette.Gale, 0.35f); Rig.ShakeAt(view.Position, 0.45f); });
                    break;
            }

            int wavePoints(float reach) => Mathf.RoundToInt(reach * 1.6f);
        }

        void Slam(Vector3 at, float radius, Color color, float shake)
        {
            _fx.Ring(at, radius, color, 0.5f);
            _fx.Glow(at, radius, color.WithAlpha(0.8f), 0.45f);
            _fx.Shards(at, 12, 4.2f, 0.4f, Palette.Cliff, 0.8f);
            _fx.Dust(at, 10, radius * 0.5f, 1.3f);
            _fx.Sparks(at + Vector3.up * 0.3f, 14, 9f, color, 0.2f, 0.5f);
            Rig.ShakeAt(at, shake);
        }

        void Frostbloom(Vector3 at, float radius)
        {
            _fx.Ring(at, radius, Palette.Frost, 0.45f);
            _fx.Glow(at, radius, Palette.Frost.WithAlpha(0.8f), 0.7f);
            _fx.Shards(at + Vector3.up * 0.2f, 18, 3.4f, 0.6f, Palette.Frost, 0.9f);
            _fx.Burst(at, 14, 3.2f, 0.4f, Palette.Frost, 0.7f, 0.6f);
            Sfx.At("frost", at, 0.9f);
        }

        void Starfall(Vector3 at, float radius)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = UnityEngine.Random.insideUnitCircle * radius * 0.8f;
                Vector3 land = at + new Vector3(p.x, 0f, p.y);
                for (int k = 0; k < 5; k++) _fx.Dot(land + new Vector3(-0.5f, 1.4f, 0.3f) * (k * 0.75f), Vector3.zero, 1.2f - k * 0.18f, Palette.Ember, 0.16f + k * 0.05f);
                _fx.Star(land + Vector3.up * 0.3f, 3f, Palette.Gold, 0.25f);
                _fx.Sparks(land + Vector3.up * 0.2f, 6, 7f, Palette.Ember, 0.18f, 0.45f);
            }
            _fx.Glow(at, radius, Palette.Ember.WithAlpha(0.45f), 0.4f);
            Rig.ShakeAt(at, 0.24f);
            Sfx.At("starfall", at, 0.8f);
        }
    }
}
