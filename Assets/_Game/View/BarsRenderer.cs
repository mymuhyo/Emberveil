using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Draws every health bar as one mesh, so sixty units cost a single draw call.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class BarsRenderer : MonoBehaviour
    {
        public MatchRunner Runner;
        public Camera Camera;

        Mesh _mesh;
        readonly List<Vector3> _vertices = new List<Vector3>();
        readonly List<Color32> _colors = new List<Color32>();
        readonly List<int> _triangles = new List<int>();
        Vector3 _right, _up, _origin;
        readonly List<UnitView> _heroes = new List<UnitView>();

        void Awake()
        {
            _mesh = new Mesh { name = "Bars" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;
            GetComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Materials/Bars");
        }

        void OnDestroy() => Destroy(_mesh);

        void LateUpdate()
        {
            _vertices.Clear(); _colors.Clear(); _triangles.Clear();
            if (Runner.Sim != null)
            {
                _right = Camera.transform.right;
                _up = Camera.transform.up;
                Separate();
                // Heroes last, so nothing covers their bars.
                foreach (var view in Runner.Views) if (view.Shown && view.Unit.Alive && !view.Unit.IsHero) Draw(view);
                for (int i = _heroes.Count - 1; i >= 0; i--) Draw(_heroes[i]);
            }
            _mesh.Clear();
            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(_triangles, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1000f);
        }

        /// <summary>Raises hero bars that would overlap. The player's own bar never moves.</summary>
        void Separate()
        {
            const float width = 2.75f, height = 0.74f;
            _heroes.Clear();
            foreach (var view in Runner.Views) if (view.Unit.IsHero && view.Shown && view.Unit.Alive) _heroes.Add(view);
            _heroes.Sort((a, b) => a == Runner.PlayerView ? -1 : b == Runner.PlayerView ? 1 : Height(a).CompareTo(Height(b)));
            for (int i = 0; i < _heroes.Count; i++)
            {
                UnitView view = _heroes[i];
                float x = Vector3.Dot(view.Position, _right), y = Height(view), lift = 0f;
                for (int pass = 0; pass < 3; pass++)
                    for (int k = 0; k < i; k++)
                    {
                        float gap = y + lift - Height(_heroes[k]) - _heroes[k].BarLift;
                        if (Mathf.Abs(x - Vector3.Dot(_heroes[k].Position, _right)) < width && gap > -height && gap < height) lift += height - gap;
                    }
                view.BarLift = Mathf.MoveTowards(view.BarLift, Mathf.Min(lift, 3f), Time.deltaTime * 6f);
            }
        }

        float Height(UnitView view) => Vector3.Dot(view.Position + Vector3.up * view.Look.BarHeight, _up);

        void Draw(UnitView view)
        {
            Unit u = view.Unit;
            bool mine = u == Runner.Player;
            if (!u.IsHero && u.HpFraction > 0.999f && !(u.IsStructure && u.Kind != UnitKind.Core)) return;
            Color team = mine ? Palette.Heal : Palette.Team(u.Team);
            float width = u.IsHero ? 2.5f : u.Kind == UnitKind.Boss ? 4f : u.IsStructure ? 3f : u.IsMonster ? 2.2f : 0.92f;
            float height = u.IsHero ? 0.27f : u.IsStructure || u.Kind == UnitKind.Boss ? 0.24f : 0.085f;
            _origin = view.Position + Vector3.up * view.Look.BarHeight + _up * view.BarLift;

            float mana = u.IsHero ? 0.11f : 0f, edge = u.IsHero ? 0.055f : 0.028f;
            if (u.Kind == UnitKind.Minion) team = Color.Lerp(team, Palette.Ink, 0.22f);
            Quad(-width / 2 - edge, -mana - edge, width / 2 + edge, height + edge, Palette.Ink.WithAlpha(0.88f));
            float left = -width / 2, shield = 0f;
            for (int i = 0; i < u.Buffs.Count; i++) if (u.Buffs[i].Kind == BuffKind.Shield) shield += u.Buffs[i].Value;
            float total = Mathf.Max(u.Stats.Health, u.Hp + shield), hp = Mathf.Clamp01(u.Hp / total) * width;
            float trail = Mathf.Clamp01(view.TrailingHealth * u.Stats.Health / total) * width;
            if (trail > hp) Quad(left + hp, 0f, left + trail, height, new Color(1f, 0.92f, 0.75f));
            Quad(left, 0f, left + hp, height, team, Color.Lerp(team, Color.white, 0.35f));
            if (shield > 0f) Quad(left + hp, 0f, left + Mathf.Min(width, hp + shield / total * width), height, new Color(0.93f, 0.95f, 1f));
            if (!u.IsHero) return;

            // A tick for every 250 health shows at a glance how sturdy someone is.
            for (float mark = 250f; mark < total; mark += 250f)
            {
                float x = left + mark / total * width;
                bool major = Mathf.RoundToInt(mark / 250f) % 4 == 0;
                Quad(x - 0.012f, major ? 0f : height * 0.45f, x + 0.012f, height, Palette.Ink.WithAlpha(0.7f));
            }
            Quad(left, -mana, left + Mathf.Clamp01(u.Mana / Mathf.Max(1f, u.Stats.Mana)) * width, -0.03f, Palette.Mana);
        }

        void Quad(float x0, float y0, float x1, float y1, Color bottom) => Quad(x0, y0, x1, y1, bottom, bottom);

        void Quad(float x0, float y0, float x1, float y1, Color bottom, Color top)
        {
            if (x1 <= x0) return;
            int i = _vertices.Count;
            _vertices.Add(_origin + _right * x0 + _up * y0); _vertices.Add(_origin + _right * x0 + _up * y1);
            _vertices.Add(_origin + _right * x1 + _up * y1); _vertices.Add(_origin + _right * x1 + _up * y0);
            _colors.Add(bottom); _colors.Add(top); _colors.Add(top); _colors.Add(bottom);
            _triangles.Add(i); _triangles.Add(i + 1); _triangles.Add(i + 2); _triangles.Add(i); _triangles.Add(i + 2); _triangles.Add(i + 3);
        }
    }
}
