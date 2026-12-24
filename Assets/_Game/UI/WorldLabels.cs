using System.Collections.Generic;
using Emberveil.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Text that belongs to things in the world: hero names, levels, damage numbers and gold.</summary>
    public sealed class WorldLabels : MonoBehaviour
    {
        sealed class Tag { public RectTransform Root; public TMP_Text Name, Level; public int ShownLevel; public string ShownName; }
        sealed class Number { public TMP_Text Text; public Vector3 World; public float Age, Life, Scale; public Vector2 Drift; }

        MatchRunner _runner;
        CameraRig _rig;
        RectTransform _root;
        readonly Tag[] _tags = new Tag[10];
        readonly List<Number> _live = new List<Number>();
        readonly Stack<Number> _spare = new Stack<Number>();

        public void Build(MatchRunner runner, CameraRig rig)
        {
            _runner = runner;
            _rig = rig;
            _root = (RectTransform)transform;
            gameObject.AddComponent<Canvas>();
            for (int i = 0; i < 10; i++)
            {
                var root = UiKit.Box(_root, "Tag", UiKit.Center, Vector2.zero, new Vector2(10, 10));
                var tag = _tags[i] = new Tag { Root = root, ShownLevel = -1 };
                var badge = UiKit.Box(root, "Level", UiKit.Center, new Vector2(-88, 2), Vector2.one * 38);
                UiKit.Picture(badge, "shape_badge", Palette.Ink);
                tag.Level = UiKit.Label(UiKit.Fill(badge, "Text"), "", 22, Palette.Text);
                tag.Name = UiKit.Label(UiKit.Box(root, "Name", UiKit.Center, new Vector2(0, 26), new Vector2(260, 30)), "", 21, Palette.Text).Outlined();
            }
            for (int i = 0; i < 24; i++) _spare.Push(NewNumber());
            runner.Happened += React;
        }

        void OnDestroy() { if (_runner != null) _runner.Happened -= React; }

        Number NewNumber()
        {
            var n = new Number { Text = UiKit.Label(UiKit.Box(_root, "Number", UiKit.Center, Vector2.zero, new Vector2(260, 60)), "", 36, Color.white).Outlined() };
            n.Text.gameObject.SetActive(false);
            return n;
        }

        bool Place(RectTransform rect, Vector3 world)
        {
            Vector3 screen = _rig.Camera.WorldToScreenPoint(world);
            if (screen.z <= 0f) return false;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_root, screen, null, out var local);
            rect.anchoredPosition = local;
            return true;
        }

        void LateUpdate()
        {
            if (_runner.Sim == null) { foreach (var tag in _tags) tag.Root.gameObject.SetActive(false); return; }
            for (int i = 0; i < 10; i++)
            {
                Unit hero = _runner.Sim.Heroes[i];
                UnitView view = _runner.ViewOf(hero.Id);
                Tag tag = _tags[i];
                bool on = view != null && view.Shown && hero.Alive && Place(tag.Root, view.Position + Vector3.up * view.Look.BarHeight + _rig.transform.up * (0.13f + view.BarLift));
                if (tag.Root.gameObject.activeSelf != on) tag.Root.gameObject.SetActive(on);
                if (!on) continue;
                // Match the bar, whose size on screen follows the camera distance.
                tag.Root.localScale = Vector3.one * (28f / _rig.Distance);
                if (tag.ShownLevel != hero.Level) { tag.ShownLevel = hero.Level; tag.Level.SetText("{0}", hero.Level); }
                bool mine = hero == _runner.Player, hidden = mine && view.Hidden, spotted = mine && !hidden && hero.Brush >= 0;
                string name = hidden ? "Hidden" : spotted ? "Spotted!" : mine ? "You" : hero.Hero.Name;
                if (tag.ShownName == name) continue;
                tag.ShownName = name;
                tag.Name.text = name;
                tag.Name.color = hidden ? Palette.Frost : spotted ? Palette.Danger : mine ? Palette.Heal : Color.Lerp(Palette.Team(hero.Team), Color.white, 0.55f);
            }

            for (int i = _live.Count - 1; i >= 0; i--)
            {
                Number n = _live[i];
                n.Age += Time.deltaTime;
                float t = n.Age / n.Life;
                if (t >= 1f || !Place(n.Text.rectTransform, n.World)) { n.Text.gameObject.SetActive(false); _spare.Push(n); _live.RemoveAt(i); continue; }
                float rise = 1f - (1f - t) * (1f - t);
                n.Text.rectTransform.anchoredPosition += n.Drift * rise;
                float pop = t < 0.12f ? Mathf.Lerp(0.5f, 1.25f, t / 0.12f) : Mathf.Lerp(1.25f, 1f, (t - 0.12f) / 0.15f);
                n.Text.rectTransform.localScale = Vector3.one * (n.Scale * pop);
                n.Text.alpha = t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
            }
        }

        void Show(Vector3 at, string text, Color color, float scale, Vector2 drift, float life = 0.8f)
        {
            if (_spare.Count == 0) return;
            // Hits that land together fan out instead of printing over each other.
            int stacked = 0;
            foreach (var other in _live) if (other.Age < 0.45f && (other.World - at).sqrMagnitude < 1.2f) stacked++;
            drift += new Vector2(stacked % 2 == 0 ? 0f : 34f, stacked * 34f);
            Number n = _spare.Pop();
            n.World = at;
            n.Age = 0f;
            n.Life = life;
            n.Scale = scale;
            n.Drift = drift;
            n.Text.text = text;
            n.Text.color = color;
            n.Text.gameObject.SetActive(true);
            _live.Add(n);
        }

        void React(SimEvent e)
        {
            Unit player = _runner.Player;
            if (player == null) return;
            bool dealt = e.Source == player.Id, taken = e.Target == player.Id;
            if (e.Type == SimEventType.Damage && (dealt || taken) && e.Value >= 1f)
            {
                UnitView view = _runner.ViewOf(e.Target);
                if (view == null || !view.Shown) return;
                Color color = taken ? Palette.Danger : e.Flag ? Palette.Gold : e.Index == (int)DamageType.Magic ? new Color(0.78f, 0.72f, 1f) : Palette.Text;
                Show(view.Chest + Vector3.up * 0.7f, Mathf.RoundToInt(e.Value).ToString(), color, e.Flag ? 1.45f : taken ? 0.85f : 1f,
                    new Vector2(Random.Range(-46f, 46f), taken ? 50f : 92f));
            }
            else if (e.Type == SimEventType.Gold && dealt && _runner.PlayerView != null)
                Show(_runner.PlayerView.Chest + Vector3.up * 1.4f, "+" + Mathf.RoundToInt(e.Value), Palette.Gold, 0.95f, new Vector2(60f, 80f), 1f);
            else if (e.Type == SimEventType.Heal && dealt && e.Value > 20f && _runner.PlayerView != null)
                Show(_runner.PlayerView.Chest, "+" + Mathf.RoundToInt(e.Value), Palette.Heal, 0.8f, new Vector2(-60f, 60f));
        }
    }
}
