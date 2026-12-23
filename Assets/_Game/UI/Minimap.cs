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
        RawImage _ground;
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
            _texture = new Texture2D(320, 192, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            _ground.texture = _texture;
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
            new Vector2((p.X / MapLayout.HalfWidth * 0.5f + 0.5f) * size.x, (p.Y / MapLayout.HalfHeight * 0.5f + 0.5f) * size.y);

        void Paint(int phase)
        {
            var pixels = new Color32[_texture.width * _texture.height];
            for (int y = 0; y < _texture.height; y++)
                for (int x = 0; x < _texture.width; x++)
                {
                    var p = new Vec2((x + 0.5f) / _texture.width * 160f - 80f, (y + 0.5f) / _texture.height * 96f - 48f);
                    Color c = Color.clear;
                    float isle = MapLayout.DistanceToIsles(p);
                    if (isle < 0.9f)
                    {
                        float lane = Mathf.Min(MapLayout.DistanceToLane(p, 0), Mathf.Min(MapLayout.DistanceToLane(p, 1), MapLayout.DistanceToLane(p, 2)));
                        c = lane < 3f ? Palette.Path * 0.82f : Palette.GrassDeep;
                        if (MapLayout.BrushAt(p) >= 0) c = Palette.Grass * 1.1f;
                        if (isle > -0.4f) c = Palette.Cliff;
                        c.a = 0.95f;
                    }
                    else if (MapLayout.IsGround(p, phase)) c = Palette.Frost.WithAlpha(0.9f);
                    else if (MapLayout.IsGround(p, 1 - phase)) c = Palette.Frost.WithAlpha(0.16f);
                    pixels[y * _texture.width + x] = c;
                }
            _texture.SetPixels32(pixels);
            _texture.Apply();
        }

        public void OnPointerDown(PointerEventData e) => Look(e);
        public void OnDrag(PointerEventData e) => Look(e);
        public void OnPointerUp(PointerEventData e) => LookAt?.Invoke(null);

        void Look(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_marks.rectTransform, e.position, e.pressEventCamera, out var local);
            Rect r = _marks.rectTransform.rect;
            float x = Mathf.Clamp01((local.x - r.xMin) / r.width), y = Mathf.Clamp01((local.y - r.yMin) / r.height);
            LookAt?.Invoke(new Vector3((x - 0.5f) * 160f, 0f, (y - 0.5f) * 96f));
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
            foreach (var u in Runner.Sim.Units)
            {
                if (!u.Alive || u.IsHero || (Runner.ViewerTeam >= 0 && !u.IsStructure && !u.VisibleTo[Runner.ViewerTeam])) continue;
                Vector2 p = Minimap.ToMap(u.Position, r.size) + r.min;
                Color c = Palette.Team(u.Team);
                if (u.IsStructure) { Diamond(mesh, p, u.Kind == UnitKind.Core ? 15f : u.Kind == UnitKind.Guardian ? 12f : 10f, Palette.Ink); Diamond(mesh, p, u.Kind == UnitKind.Core ? 11f : u.Kind == UnitKind.Guardian ? 9f : 7f, c); }
                else if (u.IsMonster) Diamond(mesh, p, u.Kind == UnitKind.Boss ? 11f : u.Kind == UnitKind.Shrine ? 9f : 6f, c);
                else Square(mesh, p, 2.6f, c);
            }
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
