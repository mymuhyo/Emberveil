using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Flat shapes on the ground: aiming guides, area warnings, target rings and tower ranges.</summary>
    public sealed class GroundMarkers : MonoBehaviour
    {
        public sealed class Marker
        {
            public Transform Transform;
            public MeshRenderer Renderer;
            public Material Material;

            public bool Visible { get => Renderer.enabled; set => Renderer.enabled = value; }

            /// <param name="size">Half width and half length.</param>
            public void Set(Vector3 at, float yaw, Vector2 size, Color color, float soft, float fill = 1f, float height = 0.08f)
            {
                Renderer.enabled = true;
                // The shader adds the height of the ground under every corner of the mesh.
                Transform.SetPositionAndRotation(new Vector3(at.x, height, at.z), Quaternion.Euler(0f, yaw, 0f));
                Transform.localScale = new Vector3(size.x, 1f, size.y);
                Material.SetColor(ColorId, color);
                Material.SetFloat(SoftId, soft);
                Material.SetFloat(FillId, fill);
            }
        }

        static readonly int ColorId = Shader.PropertyToID("_Color"), SoftId = Shader.PropertyToID("_Soft"), FillId = Shader.PropertyToID("_Fill"), AngleId = Shader.PropertyToID("_HalfAngle");

        Mesh _sheet, _patch;
        Marker _range, _area, _line, _cone, _self, _target;
        readonly List<Marker> _towers = new List<Marker>(), _zones = new List<Marker>(), _stones = new List<Marker>();

        void Awake()
        {
            GroundHeight.SendToShaders();
            _sheet = Sheet(40);
            _patch = Sheet(6);
            _range = Create("Circle"); _area = Create("Circle"); _line = Create("Line"); _cone = Create("Cone");
            _self = Create("Circle", true); _target = Create("Circle", true);
        }

        void OnDestroy() { Destroy(_sheet); Destroy(_patch); }

        /// <summary>A flat square cut fine enough to bend over slopes. It reaches from -1 to 1.</summary>
        static Mesh Sheet(int cells)
        {
            int side = cells + 1;
            var vertices = new Vector3[side * side];
            var uv = new Vector2[side * side];
            var triangles = new int[cells * cells * 6];
            for (int i = 0; i < vertices.Length; i++)
            {
                uv[i] = new Vector2(i % side, i / side) / cells;
                vertices[i] = new Vector3(uv[i].x * 2f - 1f, 0f, uv[i].y * 2f - 1f);
            }
            for (int i = 0, t = 0; i < cells * cells; i++)
            {
                int a = i / cells * side + i % cells;
                triangles[t++] = a; triangles[t++] = a + side; triangles[t++] = a + side + 1;
                triangles[t++] = a; triangles[t++] = a + side + 1; triangles[t++] = a + 1;
            }
            return new Mesh { name = "Marker", vertices = vertices, uv = uv, triangles = triangles, bounds = new Bounds(Vector3.zero, new Vector3(2f, 6f, 2f)) };
        }

        /// <param name="small">For rings around one unit, which need fewer corners.</param>
        public Marker Create(string shape, bool small = false)
        {
            var go = new GameObject("Marker", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = small ? _patch : _sheet;
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var m = new Material(Resources.Load<Material>("Materials/Indicator" + shape));
            r.sharedMaterial = m;
            r.enabled = false;
            return new Marker { Transform = go.transform, Renderer = r, Material = m };
        }

        public void HideAim() => _range.Visible = _area.Visible = _line.Visible = _cone.Visible = false;

        /// <summary>Shows where an ability would land. <paramref name="aim"/> is an offset from the hero. <paramref name="nav"/> knows which walls stop a dash.</summary>
        public void ShowAim(Vector3 from, AbilityDef ability, Vector2 aim, bool cancelling, NavGrid nav)
        {
            HideAim();
            Color main = cancelling ? Palette.Danger : Palette.Frost, soft = main.WithAlpha(0.5f);
            float yaw = Mathf.Atan2(aim.x, aim.y) * Mathf.Rad2Deg;
            var forward = new Vector3(aim.x, 0f, aim.y);
            switch (ability.Kind)
            {
                case AbilityKind.Skillshot when ability.Count > 1:
                    _cone.Material.SetFloat(AngleId, ability.SpreadDegrees * 0.5f + 5f);
                    _cone.Set(from, yaw, Vector2.one * ability.Range, main.WithAlpha(0.85f), 0.25f);
                    break;
                case AbilityKind.Skillshot:
                    float length = Mathf.Min(ability.Range, 26f) * 0.5f;
                    _line.Set(from + forward.normalized * length, yaw, new Vector2(ability.Radius + 0.35f, length), main.WithAlpha(0.85f), 0.25f);
                    if (ability.Range < 26f) _range.Set(from, 0f, Vector2.one * ability.Range, soft, 0.04f);
                    break;
                case AbilityKind.Cone:
                    _cone.Material.SetFloat(AngleId, ability.Radius);
                    _cone.Set(from, yaw, Vector2.one * ability.Range, main.WithAlpha(0.85f), 0.25f);
                    break;
                case AbilityKind.Area:
                    _range.Set(from, 0f, Vector2.one * ability.Range, soft, 0.04f);
                    _area.Set(from + forward, 0f, Vector2.one * ability.Radius, main.WithAlpha(0.9f), 0.3f);
                    break;
                case AbilityKind.Dash:
                    _range.Set(from, 0f, Vector2.one * ability.Range, soft, 0.04f);
                    // The same rule as the dash itself, so the line ends where the hero will.
                    Vec2 start = new Vec2(from.x, from.z), end = nav.DashEnd(start, new Vec2(aim.x, aim.y).Normalized, Mathf.Max(MatchSim.ShortestDash, aim.magnitude));
                    Vector3 land = UnitView.Flat(end);
                    float reach = Vec2.Distance(start, end) * 0.5f;
                    if (reach > 0.1f) _line.Set((UnitView.Flat(start) + land) * 0.5f, yaw, new Vector2(0.9f, reach), main.WithAlpha(0.8f), 0.25f);
                    if (ability.Radius > 0f) _area.Set(land, 0f, Vector2.one * ability.Radius, main.WithAlpha(0.8f), 0.2f);
                    break;
                default:
                    _range.Set(from, 0f, Vector2.one * Mathf.Max(ability.Radius, ability.Range), main.WithAlpha(0.8f), 0.15f);
                    break;
            }
        }

        public void ShowAttackRange(Vector3 from, float range) => _range.Set(from, 0f, Vector2.one * range, Palette.Text.WithAlpha(0.35f), 0.03f);

        public void Refresh(MatchRunner runner)
        {
            foreach (var m in _towers) m.Visible = false;
            foreach (var m in _zones) m.Visible = false;
            foreach (var m in _stones) m.Visible = false;
            _self.Visible = _target.Visible = false;
            if (runner == null || runner.Sim == null) { HideAim(); return; }

            Unit player = runner.Player;
            if (player != null && player.Alive)
            {
                _self.Set(runner.PlayerView.Position, 0f, Vector2.one * 0.95f, Palette.Heal.WithAlpha(0.75f), 0.15f, 1f, 0.05f);
                Unit target = runner.Sim.Find(player.TargetId);
                UnitView view = target != null && target.Alive ? runner.ViewOf(target.Id) : null;
                if (view != null && view.Shown && Vec2.Distance(target.Position, player.Position) < player.AttackRange + 6f)
                    _target.Set(view.Position, 0f, Vector2.one * (target.Radius + 0.55f + Mathf.Sin(Time.time * 8f) * 0.05f), Palette.Danger.WithAlpha(0.95f), 0.2f, 1f, 0.06f);

                int n = 0;
                foreach (var u in runner.Sim.Units)
                {
                    if (!u.Alive || !u.IsStructure || u.Team == player.Team || u.AttackRange <= 0f) continue;
                    float reach = u.AttackRange + player.Radius, distance = Vec2.Distance(u.Position, player.Position);
                    if (distance > reach + 4.5f) continue;
                    if (n == _towers.Count) _towers.Add(Create("Circle"));
                    bool aimed = u.TargetId == player.Id;
                    _towers[n++].Set(UnitView.Flat(u.Position), 0f, Vector2.one * reach,
                        (aimed ? Palette.Danger : Palette.Dusk).WithAlpha(aimed ? 0.75f + 0.25f * Mathf.Sin(Time.time * 14f) : 0.35f), aimed ? 0.14f : 0.05f, 1f, 0.04f);
                }
            }

            int s = 0;
            foreach (var spot in runner.Spots)
            {
                if (spot.Kind != SpotKind.Stone) continue;
                Spot stone = runner.Sim.Spots[spot.Index];
                // The circle to stand in, filling up while someone turns the stone.
                if (player != null && stone.Claim <= 0f && (!player.Alive || Vec2.Distance(player.Position, stone.Position) > 11f)) continue;
                if (s == _stones.Count) _stones.Add(Create("Circle"));
                bool turning = stone.Claim > 0f, sealed_ = runner.Sim.Time < stone.SealedUntil;
                Color color = turning ? Palette.Team(stone.Claimer) : stone.Owner < 0 ? Palette.Text : Palette.Team(stone.Owner);
                _stones[s++].Set(UnitView.Flat(stone.Position), 0f, Vector2.one * MatchSim.StoneReach, color.WithAlpha(turning ? 0.85f : sealed_ ? 0.18f : 0.45f), turning ? 0.3f : 0.06f, turning ? stone.Claim : 1f, 0.05f);
            }

            int z = 0;
            foreach (var zone in runner.Sim.Zones)
            {
                if (z == _zones.Count) _zones.Add(Create("Circle"));
                bool friendly = player != null && zone.Team == player.Team;
                float left = Mathf.Max(0f, zone.NextHit - runner.Sim.Time);
                float fill = zone.HitsLeft == zone.Ability.Hits ? 1f - left / zone.Ability.Delay : 1f;
                _zones[z++].Set(UnitView.Flat(zone.Position), 0f, Vector2.one * zone.Ability.Radius, (friendly ? Palette.Frost : Palette.Danger).WithAlpha(0.7f), 0.22f, fill, 0.07f);
            }
        }
    }
}
