using System;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>The map in the corner. All markers are drawn as one mesh; holding a finger on it looks there.</summary>
    public sealed class Minimap : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public Action<Vector3?> LookAt;

        MatchRunner _runner;
        /// <summary>Half the width and height of what the map shows: the land, without the empty clouds around it.</summary>
        public const float ShownWidth = 84f, ShownHeight = 47f;
        RawImage _ground, _fog;
        Texture2D _texture;
        MapMarks _marks;
        readonly Image[] _faces = new Image[10];
        readonly Image[] _frames = new Image[10];
        int _phase = -1;
        float _nextRefresh;

        public void Build(MatchRunner runner)
        {
            _runner = runner;
            var rect = (RectTransform)transform;
            UiKit.Picture(rect, "shape_round", Palette.Ink.WithAlpha(0.72f), true);
            _ground = UiKit.Fill(rect, "Ground", 6, 6, 6, 6).gameObject.AddComponent<RawImage>();
            _ground.raycastTarget = false;
            _texture = new Texture2D(MapGrid.Width, MapGrid.Height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _ground.texture = _texture;
            const float width = ShownWidth / MapLayout.HalfWidth, height = ShownHeight / MapLayout.HalfHeight;
            _ground.uvRect = new Rect(0.5f - width * 0.5f, 0.5f - height * 0.5f, width, height);
            _fog = UiKit.Fill(rect, "Fog", 6, 6, 6, 6).gameObject.AddComponent<RawImage>();
            _fog.raycastTarget = false;
            _fog.uvRect = _ground.uvRect;
            _fog.color = new Color(0.05f, 0.03f, 0.13f, 0.58f);
            _fog.enabled = false;
            _marks = UiKit.Fill(rect, "Marks", 6, 6, 6, 6).gameObject.AddComponent<MapMarks>();
            _marks.raycastTarget = false;
            _marks.Runner = runner;
            for (int i = 0; i < 10; i++)
            {
                var frame = UiKit.Box(_marks.transform, "Hero", Vector2.zero, Vector2.zero, Vector2.one * 36f);
                frame.pivot = UiKit.Center;
                _frames[i] = UiKit.Picture(frame, "shape_circle", Color.white);
                var mask = UiKit.Picture(UiKit.Fill(frame, "Mask", 3, 3, 3, 3), "shape_circle", Color.white);
                mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                _faces[i] = UiKit.Picture(UiKit.Fill(mask.transform, "Face"), null, Color.white);
            }
        }

        void OnDestroy() => Destroy(_texture);

        public void Bind()
        {
            _phase = -1;
            for (int i = 0; i < 10; i++)
            {
                Unit hero = _runner.Sim.Heroes[i];
                _faces[i].sprite = UiKit.Portrait(hero.Hero.Id);
                _frames[i].color = hero == _runner.Player ? Palette.Heal : Palette.Team(hero.Team);
                if (hero == _runner.Player) _frames[i].transform.SetAsLastSibling();
            }
        }

        void Update()
        {
            if (_runner == null || _runner.Sim == null) return;
            if (_phase != _runner.Sim.Nav.Phase) Paint(_phase = _runner.Sim.Nav.Phase);
            bool fog = _runner.ViewerTeam >= 0 && FogView.Picture != null;
            if (_fog.enabled != fog) { _fog.texture = FogView.Picture; _fog.enabled = fog; }
            for (int i = 0; i < 10; i++)
            {
                Unit hero = _runner.Sim.Heroes[i];
                bool visible = hero.Alive && (_runner.ViewerTeam < 0 || hero.VisibleTo[_runner.ViewerTeam]);
                if (_frames[i].gameObject.activeSelf != visible) _frames[i].gameObject.SetActive(visible);
                if (visible) ((RectTransform)_frames[i].transform).anchoredPosition = ToMap(hero.Position, _marks.rectTransform.rect.size);
            }
            if (Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + 0.12f;
            _marks.SetVerticesDirty();
        }

        public static Vector2 ToMap(Vec2 p, Vector2 size) =>
            new Vector2((p.X / ShownWidth * 0.5f + 0.5f) * size.x, (p.Y / ShownHeight * 0.5f + 0.5f) * size.y);

        /// <summary>One pixel for each cell of the map grid, so the picture is exactly what heroes can walk on.</summary>
        void Paint(int phase)
        {
            var pixels = new Color32[MapGrid.Width * MapGrid.Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = CellColor(i, phase);
            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        static Color CellColor(int cell, int phase)
        {
            Vec2 p = MapGrid.CenterOf(cell);
            GroundKind kind = MapGrid.KindOf(cell, phase), other = MapGrid.KindOf(cell, 1 - phase);
            switch (kind)
            {
                case GroundKind.Void: return Color.clear;
                case GroundKind.Wall when other == GroundKind.Floor: return Color.Lerp(Wall, Palette.Frost, 0.45f);
                case GroundKind.Wall: return Wall;
                case GroundKind.Ledge: return Palette.Cliff * 0.75f;
                case GroundKind.Chasm: return other == GroundKind.Floor ? Palette.Frost.WithAlpha(0.3f) : Palette.Ink.WithAlpha(0.6f);
            }
            if (other != GroundKind.Floor || MapLayout.InChasm(p)) return Palette.Frost;
            if (MapLayout.BrushAt(p) >= 0) return Brush;
            if (MapLayout.OnLane(p) || MapLayout.InBase(p)) return Palette.Path * 0.82f;
            int level = MapLayout.LevelAt(p);
            return level > 0 ? Palette.Grass * 1.15f : level < 0 ? River : Palette.GrassDeep;
        }

        static readonly Color Wall = new Color(0.13f, 0.11f, 0.21f, 0.95f), River = new Color(0.20f, 0.36f, 0.50f, 0.95f), Brush = new Color(0.47f, 0.60f, 0.22f, 0.95f);

        public void OnPointerDown(PointerEventData e) => Look(e);
        public void OnDrag(PointerEventData e) => Look(e);
        public void OnPointerUp(PointerEventData e) => LookAt?.Invoke(null);

        void Look(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_marks.rectTransform, e.position, e.pressEventCamera, out var local);
            Rect r = _marks.rectTransform.rect;
            float x = Mathf.Clamp01((local.x - r.xMin) / r.width), y = Mathf.Clamp01((local.y - r.yMin) / r.height);
            LookAt?.Invoke(new Vector3((x - 0.5f) * 2f * ShownWidth, 0f, (y - 0.5f) * 2f * ShownHeight));
        }
    }

    /// <summary>Minions, structures and camps as coloured shapes.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MapMarks : MaskableGraphic
    {
        public MatchRunner Runner;

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (Runner == null || Runner.Sim == null) return;
            Rect r = rectTransform.rect;
            foreach (var spot in Runner.Sim.Spots) Mark(mesh, spot, Minimap.ToMap(spot.Position, r.size) + r.min);
            foreach (var u in Runner.Sim.Units)
            {
                if (!u.Alive || u.IsHero || (Runner.ViewerTeam >= 0 && !u.IsStructure && !u.VisibleTo[Runner.ViewerTeam])) continue;
                Vector2 p = Minimap.ToMap(u.Position, r.size) + r.min;
                Color c = Palette.Team(u.Team);
                if (u.IsStructure) { Diamond(mesh, p, u.Kind == UnitKind.Core ? 15f : u.Kind == UnitKind.Guardian ? 12f : 10f, Palette.Ink); Diamond(mesh, p, u.Kind == UnitKind.Core ? 11f : u.Kind == UnitKind.Guardian ? 9f : 7f, c); }
                else if (u.IsMonster) Diamond(mesh, p, u.Kind == UnitKind.Boss ? 11f : u.Kind == UnitKind.Shrine ? 9f : u.Camp == CampKind.Elder ? 8f : u.Camp == CampKind.Pack ? 4f : 6f, u.Kind == UnitKind.Camp && u.Camp == CampKind.Elder ? Palette.Cinder : c);
                else Square(mesh, p, 2.6f, c);
            }
        }

        /// <summary>Stones are rings in the colour of their team, springs green crosses, runes small stars. Used up ones fade, as far as the player's team knows.</summary>
        void Mark(VertexHelper mesh, Spot spot, Vector2 p)
        {
            int team = Runner.ViewerTeam;
            bool ready = Runner.Sim.Time >= (team < 0 ? spot.ReadyAt : spot.KnownReadyAt[team]);
            switch (spot.Kind)
            {
                case SpotKind.Stone:
                    Color owner = spot.Owner < 0 ? Palette.Text : Palette.Team(spot.Owner);
                    Hexagon(mesh, p, 8.5f, Palette.Ink); Hexagon(mesh, p, 6.8f, owner); Hexagon(mesh, p, 4.2f, Palette.Ink); Hexagon(mesh, p, 2.4f, owner);
                    break;
                case SpotKind.Spring:
                    if (ready) Cross(mesh, p, 7f, 3.6f, Palette.Ink);
                    Cross(mesh, p, 5.6f, 2.2f, ready ? Palette.Heal : Palette.Heal.WithAlpha(0.3f));
                    break;
                default:
                    if (!ready) break;
                    Color rune = team < 0 || spot.KnowsRune[team] ? SpotView.ColorOf(spot.Rune) : Palette.Text;
                    Star(mesh, p, 10.5f, 4.2f, Palette.Ink); Star(mesh, p, 8.6f, 2.8f, rune);
                    break;
            }
        }

        static void Cross(VertexHelper mesh, Vector2 p, float s, float w, Color c)
        {
            Quad(mesh, p + new Vector2(-s, -w), p + new Vector2(-s, w), p + new Vector2(s, w), p + new Vector2(s, -w), c);
            Quad(mesh, p + new Vector2(-w, -s), p + new Vector2(-w, s), p + new Vector2(w, s), p + new Vector2(w, -s), c);
        }
        static void Star(VertexHelper mesh, Vector2 p, float s, float w, Color c)
        {
            Quad(mesh, p + Vector2.left * s, p + Vector2.up * w, p + Vector2.right * s, p + Vector2.down * w, c);
            Quad(mesh, p + Vector2.left * w, p + Vector2.up * s, p + Vector2.right * w, p + Vector2.down * s, c);
        }
        static void Hexagon(VertexHelper mesh, Vector2 p, float s, Color c)
        {
            float x = s * 0.866f, y = s * 0.5f;
            Quad(mesh, p + new Vector2(0f, s), p + new Vector2(x, y), p + new Vector2(x, -y), p + new Vector2(0f, -s), c);
            Quad(mesh, p + new Vector2(0f, -s), p + new Vector2(-x, -y), p + new Vector2(-x, y), p + new Vector2(0f, s), c);
        }
        static void Square(VertexHelper mesh, Vector2 p, float s, Color c) => Quad(mesh, p + new Vector2(-s, -s), p + new Vector2(-s, s), p + new Vector2(s, s), p + new Vector2(s, -s), c);
        static void Diamond(VertexHelper mesh, Vector2 p, float s, Color c) => Quad(mesh, p + Vector2.left * s, p + Vector2.up * s, p + Vector2.right * s, p + Vector2.down * s, c);

        static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color)
        {
            int i = mesh.currentVertCount;
            mesh.AddVert(a, color, Vector2.zero); mesh.AddVert(b, color, Vector2.zero); mesh.AddVert(c, color, Vector2.zero); mesh.AddVert(d, color, Vector2.zero);
            mesh.AddTriangle(i, i + 1, i + 2);
            mesh.AddTriangle(i, i + 2, i + 3);
        }
    }
}
