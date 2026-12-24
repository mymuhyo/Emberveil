using System.Collections.Generic;
using Emberveil.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Big moments in the middle, takedowns at the side, short hints above the controls.</summary>
    public sealed class Announcer : MonoBehaviour
    {
        struct Message { public string Text, Sound; public Color Color; }
        sealed class Row { public RectTransform Root; public CanvasGroup Group; public Image Killer, Victim, Back; public TMP_Text Text; public float Until; }

        MatchRunner _runner;
        readonly Queue<Message> _queue = new Queue<Message>();
        TMP_Text _banner, _hint, _tip;
        CanvasGroup _bannerGroup, _tipGroup;
        RectTransform _tipPanel;
        readonly Row[] _rows = new Row[4];
        readonly float[] _lastKill = new float[10];
        readonly int[] _chain = new int[10];
        float _bannerAge = 99f, _hintUntil, _tipUntil;
        bool _firstKill;
        const float BannerLife = 2.4f;

        public void Build(MatchRunner runner)
        {
            _runner = runner;
            var banner = UiKit.Box(transform, "Banner", UiKit.Top, new Vector2(0, -150), new Vector2(1000, 110));
            _bannerGroup = UiKit.Group(banner);
            _bannerGroup.blocksRaycasts = false;
            UiKit.Picture(UiKit.Fill(banner, "Glow", 40, -30, 40, -30), "shape_glow", Palette.Ink.WithAlpha(0.85f));
            _banner = UiKit.Label(UiKit.Fill(banner, "Text"), "", 58, Palette.Text, title: true);
            _hint = UiKit.Label(UiKit.Box(transform, "Hint", UiKit.Bottom, new Vector2(0, 200), new Vector2(700, 50)), "", 34, Palette.Gold).Outlined();

            _tipPanel = UiKit.Box(transform, "Tip", UiKit.Bottom, new Vector2(0, 262), new Vector2(860, 104));
            _tipGroup = UiKit.Group(_tipPanel);
            _tipGroup.blocksRaycasts = false;
            _tipGroup.alpha = 0f;
            UiKit.Picture(_tipPanel, "shape_round", Palette.Panel.WithAlpha(0.95f));
            UiKit.Picture(UiKit.Fill(_tipPanel, "Outline"), "shape_outline", Palette.Ember.WithAlpha(0.9f));
            _tip = UiKit.Label(UiKit.Fill(_tipPanel, "Text", 28, 8, 28, 8), "", 30, Palette.Text).Wrap();

            for (int i = 0; i < _rows.Length; i++)
            {
                var root = UiKit.Box(transform, "Takedown", UiKit.Right, new Vector2(-24, 372 - i * 62), new Vector2(250, 56));
                var row = _rows[i] = new Row { Root = root, Group = UiKit.Group(root) };
                row.Group.alpha = 0f;
                row.Group.blocksRaycasts = false;
                row.Back = UiKit.Picture(root, "shape_round", Palette.Ink.WithAlpha(0.7f));
                row.Killer = UiKit.Picture(UiKit.Box(root, "Killer", UiKit.Left, new Vector2(8, 0), Vector2.one * 46), null, Color.white);
                row.Victim = UiKit.Picture(UiKit.Box(root, "Victim", UiKit.Right, new Vector2(-8, 0), Vector2.one * 46), null, Color.white);
                UiKit.Picture(UiKit.Box(root, "Icon", UiKit.Center, Vector2.zero, Vector2.one * 36), "ui_swords", Palette.Text);
                row.Text = null;
            }
            runner.Happened += React;
        }

        void OnDestroy() { if (_runner != null) _runner.Happened -= React; }

        public void Clear()
        {
            _queue.Clear();
            _bannerAge = 99f;
            _bannerGroup.alpha = _tipGroup.alpha = 0f;
            _hint.text = "";
            _tipUntil = 0f;
            _firstKill = false;
            foreach (var row in _rows) { row.Until = 0f; row.Group.alpha = 0f; }
            for (int i = 0; i < 10; i++) { _lastKill[i] = -100f; _chain[i] = 0; }
        }

        public void Hint(string text) { _hint.text = text; _hintUntil = Time.unscaledTime + 1.3f; Sfx.Ui("deny", 0.5f); }
        public void Tip(string text, float seconds) { _tip.text = text; _tipUntil = Time.unscaledTime + seconds; Sfx.Ui("tip", 0.7f); }
        public void HideTip() => _tipUntil = 0f;
        /// <summary>The tip on screen now, or an empty string.</summary>
        public string CurrentTip => Time.unscaledTime < _tipUntil ? _tip.text : "";

        void Say(string text, Color color, string sound = "announce") { if (_queue.Count < 4) _queue.Enqueue(new Message { Text = text, Color = color, Sound = sound }); }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            _bannerAge += dt;
            if (_bannerAge > BannerLife && _queue.Count > 0)
            {
                Message m = _queue.Dequeue();
                _banner.text = m.Text;
                _banner.color = Color.Lerp(m.Color, Color.white, 0.25f);
                _bannerAge = 0f;
                Sfx.Ui(m.Sound, 0.8f);
            }
            float t = _bannerAge / BannerLife;
            _bannerGroup.alpha = t >= 1f ? 0f : Mathf.Min(Mathf.Clamp01(_bannerAge / 0.12f), Mathf.Clamp01((BannerLife - _bannerAge) / 0.4f));
            _bannerGroup.transform.localScale = Vector3.one * (1f + 0.35f * Mathf.Pow(1f - Mathf.Clamp01(_bannerAge / 0.22f), 2f));
            _hint.alpha = Mathf.Clamp01((_hintUntil - Time.unscaledTime) / 0.3f);
            _tipGroup.alpha = Mathf.MoveTowards(_tipGroup.alpha, Time.unscaledTime < _tipUntil ? 1f : 0f, dt * 5f);
            foreach (var row in _rows) row.Group.alpha = Mathf.MoveTowards(row.Group.alpha, Time.unscaledTime < row.Until ? 1f : 0f, dt * 5f);
        }

        void React(SimEvent e)
        {
            if (_runner.Player == null) return;
            int mine = _runner.Player.Team;
            switch (e.Type)
            {
                case SimEventType.WaveSpawn: if (e.Index == 1) Say("The lanes are open", Palette.Text); break;
                case SimEventType.BridgeWarning: Say("The bridges will shift in 10 seconds", Palette.Frost, "bridge_warning"); break;
                case SimEventType.BridgeShift: Say("The bridges have shifted", Palette.Frost, "bridge_shift"); break;
                case SimEventType.StructureDown:
                    Say(e.Index == mine ? "Your tower has fallen" : "Enemy tower destroyed", Palette.Team(e.Index == mine ? 1 : 0), e.Index == mine ? "bad_news" : "good_news");
                    break;
                case SimEventType.ObjectiveTaken:
                    Say((e.Index == mine ? "Your team" : "The enemy") + (e.Flag ? " felled the Ember Warden" : " claimed the Tide Shrine"), Palette.Gold, e.Index == mine ? "good_news" : "bad_news");
                    break;
                case SimEventType.HeroKill: Takedown(e, mine); break;
            }
        }

        void Takedown(SimEvent e, int mine)
        {
            Unit killer = _runner.Sim.Find(e.Source), victim = _runner.Sim.Find(e.Target);
            if (victim == null) return;
            ShowRow(killer, victim);
            if (victim == _runner.Player) Say(killer?.Hero != null ? "Defeated by " + killer.Hero.Name : "You were defeated", Palette.Danger, "bad_news");
            if (killer?.Hero == null) return;

            int slot = killer.HeroSlot;
            _chain[slot] = _runner.Sim.Time - _lastKill[slot] < 10f ? _chain[slot] + 1 : 1;
            _lastKill[slot] = _runner.Sim.Time;
            Color color = Palette.Team(killer.Team);
            string who = killer == _runner.Player ? "You" : killer.Hero.Name;
            if (!_firstKill) { _firstKill = true; Say("First takedown: " + who, color, "takedown"); }
            else if (_chain[slot] >= 2) Say(who + ": " + (_chain[slot] == 2 ? "Double" : _chain[slot] == 3 ? "Triple" : _chain[slot] == 4 ? "Quadra" : "Full team") + " takedown!", Palette.Gold, "takedown");
            else if (killer == _runner.Player) Say("You defeated " + victim.Hero.Name, color, "takedown");
            else if (killer.Streak == 3 || killer.Streak == 6) Say(who + (killer.Streak == 3 ? " is on a rampage" : " cannot be stopped"), color);
        }

        void ShowRow(Unit killer, Unit victim)
        {
            // Newest on top: shift the others down.
            for (int i = _rows.Length - 1; i > 0; i--)
            {
                _rows[i].Killer.sprite = _rows[i - 1].Killer.sprite;
                _rows[i].Killer.color = _rows[i - 1].Killer.color;
                _rows[i].Victim.sprite = _rows[i - 1].Victim.sprite;
                _rows[i].Back.color = _rows[i - 1].Back.color;
                _rows[i].Until = _rows[i - 1].Until;
            }
            Row top = _rows[0];
            top.Killer.sprite = killer?.Hero != null ? UiKit.Portrait(killer.Hero.Id) : UiKit.Icon(killer != null && killer.IsStructure ? "ui_tower" : "ui_minion");
            top.Victim.sprite = UiKit.Portrait(victim.Hero.Id);
            top.Back.color = Color.Lerp(Palette.Ink, Palette.Team(1 - victim.Team), 0.5f).WithAlpha(0.85f);
            top.Until = Time.unscaledTime + 5f;
            top.Group.alpha = 1f;
        }
    }
}
