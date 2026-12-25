using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Shows one simulated unit: smooth movement, animation, hit flash and dissolve.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        static readonly int TeamColor = Shader.PropertyToID("_TeamColor"), Flash = Shader.PropertyToID("_Flash"),
            Dissolve = Shader.PropertyToID("_Dissolve"), BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_Emission"), MarkColor = Shader.PropertyToID("_Color"), Veil = Shader.PropertyToID("_Veil"), Glow = Shader.PropertyToID("_GlowColor");

        public Unit Unit { get; private set; }
        public UnitLook Look { get; private set; }
        public bool Shown { get; private set; }
        /// <summary>Health fraction that trails behind the real one, for the damage streak on bars.</summary>
        public float TrailingHealth { get; private set; }

        readonly List<Material> _materials = new List<Material>();
        Renderer[] _renderers;
        ClipPlayer _player;
        Transform _crystal;
        Material _crystalMaterial, _outline, _hidden;
        Vector3 _from, _to;
        float _yaw, _flash, _busyUntil, _dissolve, _crystalSpin, _crystalBase, _punch, _height, _veil;
        Color _flashColor = Color.white;
        int _attackIndex;
        bool _dying, _mine, _wasAlive = true;
        Color _glow;
        float _rise = -1f, _calm, _lastHealth, _sleep;
        Material _stone;
        float _crack, _chip, _charge, _period = 1f;
        bool _ruin;
        static readonly int Crack = Shader.PropertyToID("_Crack"), Fall = Shader.PropertyToID("_Fall"), Chip = Shader.PropertyToID("_Chip"), CrackGlow = Shader.PropertyToID("_CrackGlow");
        /// <summary>Where a building's next shot will go, or null while it has no target.</summary>
        public Vector3? AimAt;
        /// <summary>How far the next shot of a building has gathered, 0 to 1.</summary>
        public float Charge => _charge;
        public Vector3 CrystalAt => _crystal != null ? _crystal.position : Chest;

        public Vector3 Position => transform.position;
        public Vector3 Chest => transform.position + Vector3.up * (BarHeight * 0.45f);
        public bool Gone { get; private set; }
        /// <summary>True while a creature that can sleep does so. Anything that threatens it wakes it.</summary>
        public bool Asleep { get; private set; }
        /// <summary>What just happened to a creature that climbs and sleeps, or to a building, for whoever adds effects and sound.</summary>
        public enum Cue { None, Landed, Woke, Cracked }
        Cue _cue;
        public Cue TakeCue() { Cue cue = _cue; _cue = Cue.None; return cue; }
        /// <summary>How high above the feet the bar floats. Lower while it sleeps.</summary>
        public float BarHeight => Look.Sleep == null ? Look.BarHeight : Mathf.Lerp(Look.BarHeight, Look.SleepBarHeight, _sleep);
        /// <summary>In brush and unseen by the other team.</summary>
        public bool Hidden;
        /// <summary>How far the health bar is raised so it does not cover another one.</summary>
        public float BarLift;

        public static UnitView Create(string prefab, Transform parent)
        {
            var view = Instantiate(Resources.Load<GameObject>(prefab), parent).AddComponent<UnitView>();
            view.name = prefab;
            view._renderers = view.GetComponentsInChildren<Renderer>();
            // Each unit owns copies of its materials, so flash and dissolve never touch the shared assets.
            var copies = new Dictionary<Material, Material>();
            foreach (var r in view._renderers)
            {
                if (!copies.TryGetValue(r.sharedMaterial, out var copy)) { copies[r.sharedMaterial] = copy = new Material(r.sharedMaterial); view._materials.Add(copy); }
                r.sharedMaterial = copy;
            }
            if (UnitLook.IsHero(prefab)) view.AddMarks();
            var animator = view.GetComponent<Animator>();
            if (animator != null) view._player = new ClipPlayer(animator);
            view._stone = view._materials.Find(m => m.HasProperty(Fall) && m.IsKeywordEnabled("_BREAKS"));
            view._crystal = view.transform.Find("Crystal");
            if (view._crystal != null)
            {
                view._crystalMaterial = view._crystal.GetComponent<Renderer>().sharedMaterial;
                view._crystalBase = view._crystal.localPosition.y;
            }
            return view;
        }

        /// <summary>Heroes draw after everything else solid, then add an outline and a shape that shows through cover.</summary>
        void AddMarks()
        {
            foreach (var m in _materials) { m.SetFloat("_Mark", 1f); m.renderQueue = 2010; }
            _outline = new Material(Resources.Load<Material>("Materials/HeroOutline"));
            _hidden = new Material(Resources.Load<Material>("Materials/HeroHidden"));
            foreach (var r in _renderers) r.sharedMaterials = new[] { r.sharedMaterial, _outline, _hidden };
        }

        /// <summary>Heroes hidden in brush turn half see-through for their own team, so it is clear that hiding works.</summary>
        void UpdateVeil(float dt)
        {
            float veil = Mathf.MoveTowards(_veil, Hidden ? 0.45f : 0f, dt * 2.5f);
            if (veil == _veil) return;
            _veil = veil;
            foreach (var m in _materials) m.SetFloat(Veil, veil);
        }

        void ColorMarks(Color color)
        {
            if (_outline == null) return;
            _outline.SetColor(MarkColor, color);
            _hidden.SetColor(MarkColor, Color.Lerp(color, Palette.Ink, 0.5f).WithAlpha(0.62f));
            _outline.SetFloat(Dissolve, 0f);
            _hidden.SetFloat(Dissolve, 0f);
        }

        /// <summary>The colour that marks a hero for the player: gold for their own, team colours for the rest.</summary>
        public void MarkAs(bool mine)
        {
            _mine = mine;
            ColorMarks(mine ? Palette.Gold : Color.Lerp(Palette.Team(Unit.Team), Palette.Ink, 0.12f));
        }

        public void Bind(Unit unit)
        {
            Unit = unit;
            Look = UnitLook.For(unit);
            Gone = _dying = false;
            _wasAlive = true;
            Asleep = false;
            _cue = Cue.None;
            _calm = _sleep = 0f;
            _lastHealth = 1f;
            _rise = -1f;
            _busyUntil = _flash = _dissolve = _punch = _height = 0f;
            TrailingHealth = 1f;
            transform.localScale = Vector3.one * Look.Scale;
            _from = _to = transform.position = GroundHeight.Place(unit.Position);
            _yaw = Yaw(unit.Facing);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Color team = Palette.Team(unit.Team);
            foreach (var m in _materials)
            {
                m.SetColor(TeamColor, team.WithAlpha(unit.IsMonster ? 0.25f : unit.IsHero ? 0.55f : 0.85f));
                m.SetFloat(Dissolve, 0f);
                m.SetColor(Flash, Color.clear);
                // Minions share one model, so their body and the light in their lantern carry the team colour.
                if (unit.Kind == UnitKind.Minion) { m.SetColor(BaseColor, Color.Lerp(Color.white, team, 0.4f)); m.SetColor(Glow, team * 2.6f); }
            }
            foreach (var m in _materials) if (m.name.StartsWith("Team")) m.SetColor(BaseColor, team * 0.9f);
            if (_crystalMaterial != null)
            {
                _crystalMaterial.SetColor(BaseColor, team);
                _crystalMaterial.SetColor(Emission, team * 1.1f);
                _crystal.localPosition = new Vector3(_crystal.localPosition.x, _crystalBase, _crystal.localPosition.z);
                _crystal.localScale = Vector3.one;
            }
            _ruin = false;
            _crack = _chip = _charge = 0f;
            AimAt = null;
            if (_stone != null)
            {
                _stone.SetFloat(Crack, 0f); _stone.SetFloat(Fall, 0f); _stone.SetFloat(Chip, 0f); _stone.SetColor(CrackGlow, team.linear * 3.2f);
                // Falling stones roll further out than the building is wide.
                foreach (var r in _renderers) { r.localBounds = new Bounds(Vector3.up * 3f, new Vector3(13f, 9f, 13f)); r.enabled = true; }
            }
            if (unit.Kind == UnitKind.Minion)
                foreach (var r in _renderers) r.shadowCastingMode = GraphicsTier.RealMinionShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            MarkAs(false);
            gameObject.SetActive(true);
            SetShown(true);
            if (_player == null) return;
            if (Look.Sleep != null)
            {
                // It leaps out of the depth and lands with both fists.
                _rise = 0f;
                _glow = _materials[0].GetColor(Glow);
                var leap = ClipLibrary.Get(Look.Attacks[0], Look.Body);
                PlayOnce(Look.Attacks[0], Look.AttackImpact * leap.length / RiseTime);
                transform.position += Leap(0f);
            }
            else if (Look.Spawn != null) PlayOnce(Look.Spawn, 1.6f); else _player.Play(ClipLibrary.Get(Look.Idle, Look.Body), 1f, 0f, true, Random.value);
        }

        /// <summary>Shows a hero on its own, outside a match, with a greeting move.</summary>
        public void Exhibit(UnitLook look, Vector3 at)
        {
            Look = look;
            transform.position = at;
            transform.localScale = Vector3.one * look.Scale;
            foreach (var m in _materials) m.SetColor(TeamColor, Palette.Dawn.WithAlpha(0.35f));
            ColorMarks(Palette.Ink);
            PlayOnce(look.Casts[2], 1f);
        }

        /// <summary>Keeps an exhibited hero moving.</summary>
        public void Pose()
        {
            _player.Tick(Time.deltaTime);
            if (Time.time > _busyUntil) _player.Play(ClipLibrary.Get(Look.Idle, Look.Body), 1f, 0.3f);
        }

        /// <summary>Called after each simulation step.</summary>
        public void Sync()
        {
            _from = _to;
            _to = GroundHeight.Place(Unit.Position);
            // Teleports and respawns jump instead of sliding across the map.
            if ((_to - _from).sqrMagnitude > 9f) _from = _to;
        }

        // A monster stays angry for 4 seconds after the last hit, so it goes back to sleep a little later than that.
        const float RiseTime = 1.2f, SleepAfter = 4.5f;

        /// <summary>The way from the cloud behind the island up and over its edge.</summary>
        static Vector3 Leap(float t) => new Vector3(0f, Mathf.Lerp(-9.5f, 0f, Mathf.Sqrt(t)) + 3.2f * Mathf.Sin(t * Mathf.PI), 8.8f * (1f - t));

        /// <summary>Climbing, dozing off and waking. The rules know nothing of this: they see a creature that waits for someone to attack.</summary>
        void Rest(float dt)
        {
            if (_rise >= 0f)
            {
                _rise += dt / RiseTime;
                if (_rise < 1f) transform.position += Leap(_rise); else { _rise = -1f; _cue = Cue.Landed; }
            }
            bool trouble = _rise >= 0f || Unit.HpFraction < _lastHealth - 1e-4f || (_to - _from).sqrMagnitude > 1e-5f;
            _lastHealth = Unit.HpFraction;
            _calm = trouble ? 0f : _calm + dt;
            bool asleep = _calm > SleepAfter;
            if (Asleep && !asleep) _cue = Cue.Woke;
            Asleep = asleep;
            _sleep = Mathf.MoveTowards(_sleep, asleep ? 1f : 0f, dt * (asleep ? 0.7f : 4f));
            // The runes on its body dim and swell with its breath.
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.366f);
            foreach (var m in _materials) m.SetColor(Glow, _glow * Mathf.Lerp(1.15f, 0.30f + 0.50f * breath, _sleep));
        }

        public void Refresh(float alpha, float dt, int viewerTeam, float time)
        {
            transform.position = Vector3.Lerp(_from, _to, alpha) + Vector3.up * _height;
            TrailingHealth = Mathf.MoveTowards(TrailingHealth, Mathf.Max(0f, Unit.HpFraction), dt * (TrailingHealth > Unit.HpFraction ? 0.55f : 5f));

            if (Unit.Alive && !_wasAlive) Revive();
            if (!Unit.Alive && _wasAlive) Die();
            _wasAlive = Unit.Alive;

            if (_ruin) return;
            SetShown(_dying || (Unit.Alive && (viewerTeam < 0 || Unit.VisibleTo[viewerTeam])));
            if (_dying) { TickDeath(dt); return; }

            if (Unit.IsHero) UpdateVeil(dt);
            if (Look.Sleep != null) Rest(dt);
            if (!Unit.IsStructure)
            {
                // Before it dozes off, the boss turns slowly back to the stone bridge.
                bool drowsy = Look.Sleep != null && _calm > SleepAfter - 1.5f;
                _yaw = Mathf.MoveTowardsAngle(_yaw, drowsy ? 180f : Yaw(Unit.Facing), dt * (drowsy ? 110f : 1100f));
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            }
            float leap = Unit.DashTime > 0f && Unit.Hero != null && Unit.Hero.Id == "brakka" ? 1.6f : 0f;
            _height = Mathf.MoveTowards(_height, leap, dt * 14f);

            if (_flash > 0f)
            {
                _flash = Mathf.Max(0f, _flash - dt * 6f);
                foreach (var m in _materials) m.SetColor(Flash, _flashColor.WithAlpha(_flash * 0.75f));
            }
            if (_punch > 0f || Unit.IsStructure)
            {
                _punch = Mathf.Max(0f, _punch - dt * 5f);
                transform.localScale = Look.Scale * new Vector3(1f + _punch * 0.05f, 1f - _punch * 0.07f, 1f + _punch * 0.05f);
            }
            if (_crystal != null)
            {
                // It leans toward its target and gathers light until the shot leaves.
                float goal = AimAt == null ? 0f : Unit.Windup > 0f ? 1f : 1f - Mathf.Clamp01(Unit.AttackTimer / _period);
                _charge = goal < _charge - 0.5f ? goal : Mathf.MoveTowards(_charge, goal, dt * 3f);
                _crystalSpin += dt * (AimAt == null ? 35f : 120f + 520f * _charge * _charge);
                Vector3 toward = AimAt == null ? Vector3.zero : (AimAt.Value - transform.position).normalized;
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, new Vector3(toward.x * 0.45f, 1f, toward.z * 0.45f));
                _lean = Quaternion.Slerp(_lean, lean, 1f - Mathf.Exp(-dt * 6f));
                _crystal.localRotation = _lean * Quaternion.Euler(0f, _crystalSpin, 0f);
                Vector3 p = _crystal.localPosition;
                _crystal.localPosition = new Vector3(p.x, _crystalBase + Mathf.Sin(time * 1.7f + Unit.Id) * 0.14f, p.z);
                _crystal.localScale = Vector3.one * (1f + 0.16f * _charge * _charge);
                _crystalMaterial.SetColor(Emission, Palette.Team(Unit.Team) * (1.1f + 3.4f * _charge * _charge));
            }
            if (_stone != null) Wear(dt);
            if (_crystal != null && GraphicsTier.Ultra) SkillLights.Hold(_crystal.position + Vector3.down * 0.6f, 6.5f + 2f * _charge, Palette.Team(Unit.Team).WithAlpha(0.55f + 0.9f * _charge * _charge));
            Animate(dt);
        }

        Quaternion _lean = Quaternion.identity;

        /// <summary>Cracks open below half health and spread as it falls. At half health the first stones break off.</summary>
        void Wear(float dt)
        {
            float health = Unit.HpFraction, crack = health >= 0.5f ? 0f : Mathf.Lerp(1f, 0.45f, health * 2f);
            if (health < 0.5f)
            {
                if (_chip == 0f) _cue = Cue.Cracked;
                if (_chip < 12f) _stone.SetFloat(Chip, _chip += dt);
            }
            if (Mathf.Approximately(crack, _crack)) return;
            _crack = Mathf.MoveTowards(_crack, crack, dt * 0.9f);
            _stone.SetFloat(Crack, _crack);
        }

        /// <summary>The stones fall one by one, most of them sink into the ground later, and a few stay for the rest of the match.</summary>
        void Collapse(float dt)
        {
            const float end = 11f;
            _dissolve = Mathf.Min(end, _dissolve + dt);
            _stone.SetFloat(Fall, _dissolve);
            foreach (var m in _materials) if (m != _stone) m.SetFloat(Dissolve, Mathf.Clamp01(_dissolve * 1.5f));
            if (_crystal != null) _crystal.localPosition += Vector3.down * (dt * 9f * Mathf.Min(_dissolve, 0.7f));
            if (_dissolve < end) return;
            _dying = false;
            _ruin = true;
            foreach (var r in _renderers) if (r.sharedMaterial != _stone) r.enabled = false;
        }

        void Animate(float dt)
        {
            if (_player == null) return;
            _player.Tick(dt);
            bool moving = (_to - _from).sqrMagnitude > 1e-5f && Unit.DashTime <= 0f;
            if (Unit.Stunned) { _player.Play(ClipLibrary.Get("Hit_B", Look.Body), 0.35f, 0.08f); _busyUntil = 0f; return; }
            if (Time.time < _busyUntil && !(moving && Unit.CastingSlot < 0 && Unit.Windup <= 0f)) return;
            if (Unit.RecallLeft > 0f) _player.Play(ClipLibrary.Get("Ranged_Magic_Spellcasting_Long", Look.Body), 0.8f, 0.2f);
            else if (moving) _player.Play(ClipLibrary.Get(Look.Run, Look.Body), Mathf.Clamp(Unit.MoveSpeed / Look.RunSpeed, 0.6f, 1.7f), 0.1f);
            else if (Asleep) _player.Play(ClipLibrary.Get(Look.Sleep, Look.Body), 1f, 1.5f);
            else _player.Play(ClipLibrary.Get(Look.Idle, Look.Body), 1f, Look.Sleep != null ? 0.35f : 0.16f);
        }

        // ---- Reactions ---------------------------------------------------------------------

        public void OnAttack(float period)
        {
            _period = Mathf.Max(0.1f, period);
            if (_player == null || Look.Attacks == null) return;
            var clip = ClipLibrary.Get(Look.Attacks[_attackIndex++ % Look.Attacks.Length], Look.Body);
            // Time the swing so it connects exactly when the simulation lands the hit.
            float speed = Look.AttackImpact * clip.length / Mathf.Max(0.05f, period * 0.28f);
            _player.Play(clip, speed, 0.07f, true);
            _busyUntil = Time.time + Mathf.Min(period * 0.9f, clip.length / speed * 0.85f);
        }

        public void OnCast(int slot, float castTime)
        {
            if (_player == null || Look.Casts == null) return;
            var clip = ClipLibrary.Get(Look.Casts[slot], Look.Body);
            float length = Mathf.Clamp(castTime * 2.4f, 0.4f, 0.95f);
            _player.Play(clip, clip.isLooping ? 1.4f : Mathf.Max(1f, clip.length / length), 0.06f, true);
            _busyUntil = Time.time + length;
        }

        public void PlayOnce(string name, float speed)
        {
            if (_player == null) return;
            var clip = ClipLibrary.Get(name, Look.Body);
            _player.Play(clip, speed, 0.12f, true);
            _busyUntil = Time.time + clip.length / speed;
        }

        public void OnHit(Color color, bool heavy)
        {
            // Structures take hits all the time, so they only flicker.
            _flash = Unit.IsStructure ? 0.3f : heavy ? 1f : 0.7f;
            _flashColor = color;
            _punch = heavy ? 1f : 0.5f;
        }

        void Die()
        {
            _dying = true;
            _dissolve = 0f;
            foreach (var m in _materials) m.SetColor(Flash, Color.clear);
            if (_player != null) _player.Play(ClipLibrary.Get(Look.Death, Look.Body), Unit.IsHero ? 1f : 1.6f, 0.08f, true);
        }

        void TickDeath(float dt)
        {
            if (_stone != null) { Collapse(dt); return; }
            _player?.Tick(dt);
            _dissolve += dt;
            float delay = Unit.IsHero ? 1.4f : 0.55f, length = 0.7f;
            float t = Mathf.Clamp01((_dissolve - delay) / length);
            foreach (var m in _materials) m.SetFloat(Dissolve, t);
            if (_outline != null) { _outline.SetFloat(Dissolve, t); _hidden.SetFloat(Dissolve, t); }
            if (t < 1f) return;
            _dying = false;
            if (Unit.IsHero) SetShown(false); else Gone = true;
        }

        void Revive()
        {
            _dying = false;
            TrailingHealth = 1f;
            foreach (var m in _materials) m.SetFloat(Dissolve, 0f);
            MarkAs(_mine);
            PlayOnce("Spawn_Air", 1.5f);
        }

        void SetShown(bool shown)
        {
            if (Shown == shown && gameObject.activeInHierarchy) return;
            Shown = shown;
            foreach (var r in _renderers) r.enabled = shown;
        }

        void OnDestroy()
        {
            _player?.Destroy();
            foreach (var m in _materials) Destroy(m);
            Destroy(_outline);
            Destroy(_hidden);
        }

        /// <summary>A direction on the map as one in the world. For places, use <see cref="GroundHeight.Place"/>.</summary>
        public static Vector3 Flat(Vec2 p) => new Vector3(p.X, 0f, p.Y);
        static float Yaw(Vec2 facing) => Mathf.Atan2(facing.X, facing.Y) * Mathf.Rad2Deg;
    }
}
