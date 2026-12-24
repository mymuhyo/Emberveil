using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Shows one simulated unit: smooth movement, animation, hit flash and dissolve.</summary>
    public sealed class UnitView : MonoBehaviour
    {
        static readonly int TeamColor = Shader.PropertyToID("_TeamColor"), Flash = Shader.PropertyToID("_Flash"),
            Dissolve = Shader.PropertyToID("_Dissolve"), BaseColor = Shader.PropertyToID("_BaseColor"), Emission = Shader.PropertyToID("_Emission"), MarkColor = Shader.PropertyToID("_Color"), Veil = Shader.PropertyToID("_Veil");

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

        public Vector3 Position => transform.position;
        public Vector3 Chest => transform.position + Vector3.up * (Look.BarHeight * 0.45f);
        public bool Gone { get; private set; }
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
            _busyUntil = _flash = _dissolve = _punch = _height = 0f;
            TrailingHealth = 1f;
            transform.localScale = Vector3.one * Look.Scale;
            _from = _to = transform.position = Flat(unit.Position);
            _yaw = Yaw(unit.Facing);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            Color team = Palette.Team(unit.Team);
            foreach (var m in _materials)
            {
                m.SetColor(TeamColor, team.WithAlpha(unit.IsMonster ? 0.25f : unit.IsHero ? 0.55f : 0.85f));
                m.SetFloat(Dissolve, 0f);
                m.SetColor(Flash, Color.clear);
                // Minions share one model, so their whole body carries the team colour.
                if (unit.Kind == UnitKind.Minion) m.SetColor(BaseColor, Color.Lerp(Color.white, team, 0.66f) * 0.86f);
            }
            foreach (var m in _materials) if (m.name.StartsWith("Team")) m.SetColor(BaseColor, team * 0.9f);
            if (_crystalMaterial != null)
            {
                _crystalMaterial.SetColor(BaseColor, team);
                _crystalMaterial.SetColor(Emission, team * 1.1f);
            }
            if (unit.Kind == UnitKind.Minion)
                foreach (var r in _renderers) r.shadowCastingMode = GraphicsTier.RealMinionShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            MarkAs(false);
            gameObject.SetActive(true);
            SetShown(true);
            if (_player == null) return;
            if (Look.Spawn != null) PlayOnce(Look.Spawn, 1.6f); else _player.Play(ClipLibrary.Get(Look.Idle, Look.Body), 1f, 0f, true, Random.value);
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
            _to = Flat(Unit.Position);
            // Teleports and respawns jump instead of sliding across the map.
            if ((_to - _from).sqrMagnitude > 9f) _from = _to;
        }

        public void Refresh(float alpha, float dt, int viewerTeam, float time)
        {
            transform.position = Vector3.Lerp(_from, _to, alpha) + Vector3.up * _height;
            TrailingHealth = Mathf.MoveTowards(TrailingHealth, Mathf.Max(0f, Unit.HpFraction), dt * (TrailingHealth > Unit.HpFraction ? 0.55f : 5f));

            if (Unit.Alive && !_wasAlive) Revive();
            if (!Unit.Alive && _wasAlive) Die();
            _wasAlive = Unit.Alive;

            SetShown(_dying || (Unit.Alive && (viewerTeam < 0 || Unit.VisibleTo[viewerTeam])));
            if (_dying) { TickDeath(dt); return; }

            if (Unit.IsHero) UpdateVeil(dt);
            if (!Unit.IsStructure)
            {
                _yaw = Mathf.MoveTowardsAngle(_yaw, Yaw(Unit.Facing), dt * 1100f);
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
                _crystalSpin += dt * (Unit.TargetId >= 0 ? 160f : 35f);
                _crystal.localRotation = Quaternion.Euler(0f, _crystalSpin, 0f);
                Vector3 p = _crystal.localPosition;
                _crystal.localPosition = new Vector3(p.x, _crystalBase + Mathf.Sin(time * 1.7f + Unit.Id) * 0.14f, p.z);
            }
            if (_crystal != null && GraphicsTier.Ultra) SkillLights.Hold(_crystal.position + Vector3.down * 0.6f, 6.5f, Palette.Team(Unit.Team).WithAlpha(0.55f));
            Animate(dt);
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
            else _player.Play(ClipLibrary.Get(Look.Idle, Look.Body), 1f, 0.16f);
        }

        // ---- Reactions ---------------------------------------------------------------------

        public void OnAttack(float period)
        {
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
            _player?.Tick(dt);
            _dissolve += dt;
            float delay = Unit.IsHero ? 1.4f : Unit.IsStructure ? 0.15f : 0.55f, length = Unit.IsStructure ? 1.4f : 0.7f;
            float t = Mathf.Clamp01((_dissolve - delay) / length);
            foreach (var m in _materials) m.SetFloat(Dissolve, t);
            if (_outline != null) { _outline.SetFloat(Dissolve, t); _hidden.SetFloat(Dissolve, t); }
            if (Unit.IsStructure) transform.position = _to + Vector3.down * (t * 2.2f) + (Vector3)(Random.insideUnitCircle * 0.06f * (1f - t));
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

        public static Vector3 Flat(Vec2 p) => new Vector3(p.X, 0f, p.Y);
        static float Yaw(Vec2 facing) => Mathf.Atan2(facing.X, facing.Y) * Mathf.Rad2Deg;
    }
}
