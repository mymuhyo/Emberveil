using System;
using Emberveil.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>Title, hero select, settings, pause and results screens.</summary>
    public sealed class Menus : MonoBehaviour
    {
        public Action Play, StartMatch, Resume, LeaveMatch, PlayAgain, GoHome, SettingsChanged;
        public Action<int> HeroChosen;

        RectTransform _root, _title, _select, _settings, _pause, _results;
        TMP_Text _heroName, _heroTitle, _heroRole, _record, _resultTitle, _resultLine, _titleRecord;
        readonly TMP_Text[] _abilityNames = new TMP_Text[4], _abilityTexts = new TMP_Text[4];
        readonly Image[] _abilityIcons = new Image[4], _cards = new Image[5], _levels = new Image[3];
        Action _settingsBack;
        CanvasGroup _fade;
        float _fadeTarget;
        Action _fadeDone;

        static readonly string[] Roles = { "Tank · protects the team", "Fighter · thrives in the thick of it", "Assassin · hunts lone heroes", "Mage · controls wide areas", "Marksman · steady damage from afar" };
        static readonly string[] Difficulties = { "Easy", "Normal", "Hard" };

        public void Build(MatchRunner runner)
        {
            _root = (RectTransform)transform;
            BuildTitle();
            BuildSelect();
            BuildPause();
            BuildResults(runner);
            BuildSettings();
            var fade = UiKit.Fill(_root, "Fade", -400, -400, -400, -400);
            UiKit.Picture(fade, null, Palette.Ink, true);
            _fade = UiKit.Group(fade);
            _fade.alpha = 1f;
            HideAll();
        }

        public void HideAll()
        {
            foreach (var screen in new[] { _title, _select, _settings, _pause, _results }) screen.gameObject.SetActive(false);
        }

        void Only(RectTransform screen) { HideAll(); screen.gameObject.SetActive(true); }

        // ---- Fade --------------------------------------------------------------------------

        /// <summary>Fades to dark, runs the action while nothing is visible, then fades back in.</summary>
        public void Through(Action whileDark) { _fadeTarget = 1f; _fadeDone = whileDark; _fade.blocksRaycasts = true; }

        void Update()
        {
            _fade.alpha = Mathf.MoveTowards(_fade.alpha, _fadeTarget, Mathf.Min(Time.unscaledDeltaTime, 0.05f) * 4f);
            if (_fadeTarget < 1f || _fade.alpha < 1f) { _fade.blocksRaycasts = _fadeTarget >= 1f; return; }
            Action done = _fadeDone;
            _fadeDone = null;
            _fadeTarget = 0f;
            done?.Invoke();
        }

        // ---- Title -------------------------------------------------------------------------

        void BuildTitle()
        {
            _title = UiKit.Fill(_root, "Title");
            var shade = UiKit.Fill(_title, "Shade", -300, -100, -300, -100);
            shade.anchorMax = new Vector2(0.62f, 1f);
            UiKit.Picture(shade, "shape_side", Palette.Ink.WithAlpha(0.78f));
            UiKit.Label(UiKit.Box(_title, "Name", UiKit.Left, new Vector2(110, 210), new Vector2(900, 180)), "Emberveil", 156, Palette.Text, TextAlignmentOptions.Left, true);
            UiKit.Label(UiKit.Box(_title, "Tagline", UiKit.Left, new Vector2(118, 104), new Vector2(900, 50)), "Five against five on shifting sky-isles", 38, Palette.SkyHorizon, TextAlignmentOptions.Left);
            UiKit.TextButton(UiKit.Box(_title, "Play", UiKit.Left, new Vector2(116, -46), new Vector2(430, 132)), "Play", Palette.Ember, () => Play(), 58, "ui_play");
            UiKit.TextButton(UiKit.Box(_title, "Settings", UiKit.Left, new Vector2(116, -190), new Vector2(430, 96)), "Settings", Palette.PanelLight, () => ShowSettings(ShowTitle), 38, "ui_gear");
            _titleRecord = UiKit.Label(UiKit.Box(_title, "Record", UiKit.BottomLeft, new Vector2(118, 60), new Vector2(700, 44)), "", 30, Palette.TextDim, TextAlignmentOptions.Left);
        }

        public void ShowTitle()
        {
            Only(_title);
            SaveData s = SaveData.Current;
            _titleRecord.text = s.matches == 0 ? "" : $"{s.matches} played · {s.wins} won · best match {s.bestKills} takedown{(s.bestKills == 1 ? "" : "s")}";
        }

        // ---- Hero select -------------------------------------------------------------------

        void BuildSelect()
        {
            _select = UiKit.Fill(_root, "Select");
            UiKit.IconButton(UiKit.Box(_select, "Back", UiKit.TopLeft, new Vector2(30, -26), Vector2.one * 84), "ui_back", Palette.Ink.WithAlpha(0.8f), () => GoHome(), 24);
            UiKit.Label(UiKit.Box(_select, "Heading", UiKit.TopLeft, new Vector2(140, -28), new Vector2(600, 80)), "Choose your hero", 56, Palette.Text, TextAlignmentOptions.Left, true);

            var info = UiKit.Panel(UiKit.Box(_select, "Info", UiKit.Right, new Vector2(-36, 74), new Vector2(720, 770)), Palette.Panel.WithAlpha(0.93f));
            _heroName = UiKit.Label(UiKit.Box(info, "Name", UiKit.TopLeft, new Vector2(38, -22), new Vector2(660, 76)), "", 62, Palette.Text, TextAlignmentOptions.Left, true);
            _heroTitle = UiKit.Label(UiKit.Box(info, "Title", UiKit.TopLeft, new Vector2(40, -98), new Vector2(400, 40)), "", 30, Palette.SkyHorizon, TextAlignmentOptions.Left);
            _heroRole = UiKit.Label(UiKit.Box(info, "Role", UiKit.TopLeft, new Vector2(40, -140), new Vector2(640, 40)), "", 28, Palette.TextDim, TextAlignmentOptions.Left);
            for (int i = 0; i < 4; i++)
            {
                float y = -200 - i * 134;
                Transform holder = UiKit.Box(info, "Icon", UiKit.TopLeft, new Vector2(38, y), Vector2.one * 96);
                if (i == 3)
                {
                    // The passive shows the hero's face, cut to the same circle as the skills.
                    var mask = UiKit.Picture((RectTransform)holder, "shape_circle", Color.white);
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    holder = UiKit.Fill(holder, "Face");
                }
                _abilityIcons[i] = UiKit.Picture((RectTransform)holder, null, Color.white);
                _abilityNames[i] = UiKit.Label(UiKit.Box(info, "Ability", UiKit.TopLeft, new Vector2(156, y + 2), new Vector2(530, 40)), "", 30, Palette.Gold, TextAlignmentOptions.Left);
                _abilityTexts[i] = UiKit.Label(UiKit.Box(info, "Text", UiKit.TopLeft, new Vector2(156, y - 38), new Vector2(536, 80)), "", 25, Palette.Text, TextAlignmentOptions.TopLeft).Wrap();
            }
            _record = UiKit.Label(UiKit.Box(info, "Record", UiKit.TopRight, new Vector2(-38, -102), new Vector2(280, 40)), "", 26, Palette.TextDim, TextAlignmentOptions.Right);

            for (int i = 0; i < 5; i++)
            {
                int hero = i;
                var card = UiKit.Box(_select, "Card", UiKit.BottomLeft, new Vector2(40 + i * 176, 40), new Vector2(160, 190));
                _cards[i] = UiKit.Picture(card, "shape_round", Palette.Panel, true);
                UiKit.MakeButton(_cards[i], () => HeroChosen(hero));
                UiKit.Picture(UiKit.Box(card, "Face", UiKit.Top, new Vector2(0, -10), Vector2.one * 136), null, Color.white).sprite = UiKit.Portrait(Catalog.Heroes[i].Id);
                UiKit.Label(UiKit.Box(card, "Name", UiKit.Bottom, new Vector2(0, 6), new Vector2(156, 36)), Catalog.Heroes[i].Name.Split(' ')[0], 26, Palette.Text);
            }

            var row = UiKit.Box(_select, "Bottom", UiKit.BottomRight, new Vector2(-36, 34), new Vector2(720, 116));
            for (int i = 0; i < 3; i++)
            {
                int level = i;
                var b = UiKit.Box(row, Difficulties[i], UiKit.Left, new Vector2(i * 128, 0), new Vector2(122, 88));
                _levels[i] = UiKit.Picture(b, "shape_round", Palette.Panel, true);
                UiKit.MakeButton(_levels[i], () => { SaveData.Current.difficulty = level; RefreshLevels(); });
                UiKit.Label(UiKit.Fill(b, "Text"), Difficulties[i], 28, Palette.Text);
            }
            UiKit.TextButton(UiKit.Box(row, "Start", UiKit.Right, Vector2.zero, new Vector2(320, 116)), "Battle", Palette.Ember, () => StartMatch(), 50, "ui_swords");
        }

        public void ShowSelect(int hero) { Only(_select); RefreshLevels(); ShowHero(hero); }

        void RefreshLevels() { for (int i = 0; i < 3; i++) _levels[i].color = i == SaveData.Current.difficulty ? Palette.Dawn * 0.8f + new Color(0, 0, 0, 0.2f) : Palette.Panel; }

        public void ShowHero(int index)
        {
            HeroDef hero = Catalog.Heroes[index];
            for (int i = 0; i < 5; i++) _cards[i].color = i == index ? Palette.Ember : Palette.Panel;
            _heroName.text = hero.Name;
            _heroTitle.text = hero.Title;
            _heroRole.text = Roles[(int)hero.Role];
            int played = SaveData.Current.heroMatches[index];
            _record.text = played == 0 ? "" : $"{SaveData.Current.heroWins[index]} won of {played}";
            for (int i = 0; i < 3; i++)
            {
                _abilityIcons[i].sprite = UiKit.Icon($"{hero.Id}_{i + 1}");
                _abilityNames[i].text = hero.Abilities[i].Name + (i == 2 ? "  <size=22><color=#B9AED6>Ultimate · level 4</color></size>" : "");
                _abilityTexts[i].text = hero.Abilities[i].Description;
            }
            _abilityIcons[3].sprite = UiKit.Portrait(hero.Id);
            _abilityNames[3].text = hero.PassiveName + "  <size=22><color=#B9AED6>Always active</color></size>";
            _abilityTexts[3].text = hero.PassiveDescription;
        }

        // ---- Pause -------------------------------------------------------------------------

        void BuildPause()
        {
            _pause = UiKit.Fill(_root, "Pause", -400, -400, -400, -400);
            UiKit.Picture(_pause, null, new Color(0.08f, 0.06f, 0.16f, 0.72f), true);
            var panel = UiKit.Panel(UiKit.Box(_pause, "Panel", UiKit.Center, Vector2.zero, new Vector2(640, 620)), Palette.Panel);
            UiKit.Label(UiKit.Box(panel, "Title", UiKit.Top, new Vector2(0, -36), new Vector2(560, 90)), "Paused", 72, Palette.Text, title: true);
            UiKit.TextButton(UiKit.Box(panel, "Resume", UiKit.Top, new Vector2(0, -166), new Vector2(500, 120)), "Resume", Palette.Ember, () => Resume(), 44, "ui_play");
            UiKit.TextButton(UiKit.Box(panel, "Settings", UiKit.Top, new Vector2(0, -306), new Vector2(500, 104)), "Settings", Palette.PanelLight, () => ShowSettings(ShowPause), 38, "ui_gear");
            UiKit.TextButton(UiKit.Box(panel, "Leave", UiKit.Top, new Vector2(0, -430), new Vector2(500, 104)), "Leave match", new Color(0.55f, 0.22f, 0.27f), () => LeaveMatch(), 38);
        }

        public void ShowPause() => Only(_pause);

        // ---- Results -----------------------------------------------------------------------

        void BuildResults(MatchRunner runner)
        {
            _results = UiKit.Fill(_root, "Results", -400, -400, -400, -400);
            UiKit.Picture(_results, null, new Color(0.08f, 0.06f, 0.16f, 0.66f), true);
            _resultTitle = UiKit.Label(UiKit.Box(_results, "Title", UiKit.Top, new Vector2(0, -420), new Vector2(1000, 130)), "", 118, Palette.Text, title: true);
            _resultLine = UiKit.Label(UiKit.Box(_results, "Line", UiKit.Top, new Vector2(0, -548), new Vector2(1200, 46)), "", 32, Palette.TextDim);
            var table = UiKit.Box(_results, "Table", UiKit.Center, new Vector2(0, -28), new Vector2(1640, 660));
            table.gameObject.AddComponent<Scoreboard>().BuildTable(table, runner);
            UiKit.TextButton(UiKit.Box(_results, "Home", UiKit.Bottom, new Vector2(-230, 424), new Vector2(400, 104)), "Home", Palette.PanelLight, () => GoHome(), 40, "ui_recall");
            UiKit.TextButton(UiKit.Box(_results, "Again", UiKit.Bottom, new Vector2(230, 424), new Vector2(420, 104)), "Play again", Palette.Ember, () => PlayAgain(), 40, "ui_play");
        }

        public void ShowResults(bool won, MatchSim sim)
        {
            Only(_results);
            _resultTitle.text = won ? "Victory" : "Defeat";
            _resultTitle.color = won ? Palette.Gold : Palette.Dusk;
            _resultLine.text = $"{UiKit.Clock(sim.Time)} · {sim.TeamKills[0]} to {sim.TeamKills[1]} takedowns · {Difficulties[SaveData.Current.difficulty]}";
        }

        // ---- Settings ----------------------------------------------------------------------

        void BuildSettings()
        {
            SaveData s = SaveData.Current;
            _settings = UiKit.Fill(_root, "Settings", -400, -400, -400, -400);
            UiKit.Picture(_settings, null, new Color(0.08f, 0.06f, 0.16f, 0.72f), true);
            var panel = UiKit.Panel(UiKit.Box(_settings, "Panel", UiKit.Center, Vector2.zero, new Vector2(1120, 900)), Palette.Panel);
            UiKit.Label(UiKit.Box(panel, "Title", UiKit.TopLeft, new Vector2(56, -30), new Vector2(500, 80)), "Settings", 62, Palette.Text, TextAlignmentOptions.Left, true);
            UiKit.IconButton(UiKit.Box(panel, "Close", UiKit.TopRight, new Vector2(-32, -30), Vector2.one * 80), "ui_check", Palette.Ember, CloseSettings, 22);
            Choice(panel, 0, "Graphics", new[] { "Low", "Medium", "High", "Ultra" }, () => s.quality, v => s.quality = v);
            Choice(panel, 1, "Frame rate", new[] { "30", "60", "90", "120" }, () => s.frameRate == 30 ? 0 : s.frameRate == 60 ? 1 : s.frameRate == 90 ? 2 : 3, v => s.frameRate = new[] { 30, 60, 90, 120 }[v]);
            Choice(panel, 2, "FPS counter", new[] { "Off", "On" }, () => s.showFps ? 1 : 0, v => s.showFps = v == 1);
            Choice(panel, 3, "Camera shake", new[] { "Off", "On" }, () => s.shake ? 1 : 0, v => s.shake = v == 1);
            Range(panel, 4, "Camera height", () => s.cameraDistance, v => s.cameraDistance = v);
            Range(panel, 5, "Music", () => s.music, v => s.music = v);
            Range(panel, 6, "Sound effects", () => s.effects, v => s.effects = v);
        }

        void Choice(RectTransform panel, int index, string name, string[] options, Func<int> get, Action<int> set)
        {
            var row = SettingRow(panel, index, name);
            var images = new Image[options.Length];
            void Paint() { for (int i = 0; i < images.Length; i++) images[i].color = i == get() ? Palette.Ember * 0.85f + new Color(0, 0, 0, 0.15f) : Palette.PanelLight; }
            float width = 600f / options.Length;
            for (int i = 0; i < options.Length; i++)
            {
                int value = i;
                var cell = UiKit.Box(row, options[i], UiKit.Right, new Vector2(-(options.Length - 1 - i) * width, 0), new Vector2(width - 12, 78));
                images[i] = UiKit.Picture(cell, "shape_round", Palette.PanelLight, true);
                UiKit.MakeButton(images[i], () => { set(value); Paint(); SettingsChanged(); });
                UiKit.Label(UiKit.Fill(cell, "Text"), options[i], 32, Palette.Text);
            }
            Paint();
        }

        void Range(RectTransform panel, int index, string name, Func<float> get, Action<float> set) =>
            UiKit.Slider(UiKit.Box(SettingRow(panel, index, name), "Slider", UiKit.Right, new Vector2(-12, 0), new Vector2(576, 60)), get(), v => { set(v); SettingsChanged(); });

        static RectTransform SettingRow(RectTransform panel, int index, string name)
        {
            var row = UiKit.Box(panel, name, UiKit.Top, new Vector2(0, -136 - index * 104), new Vector2(1008, 92));
            UiKit.Label(UiKit.Box(row, "Name", UiKit.Left, Vector2.zero, new Vector2(380, 60)), name, 36, Palette.Text, TextAlignmentOptions.Left);
            return row;
        }

        public void ShowSettings(Action back) { _settingsBack = back; Only(_settings); }
        void CloseSettings() { SaveData.Current.Write(); _settingsBack?.Invoke(); }

        /// <summary>Handles the Android back button. Returns false when there was nothing to go back from.</summary>
        public bool Back()
        {
            if (_settings.gameObject.activeSelf) { CloseSettings(); return true; }
            if (_pause.gameObject.activeSelf) { Resume(); return true; }
            if (_select.gameObject.activeSelf || _results.gameObject.activeSelf) { GoHome(); return true; }
            return false;
        }
    }
}
