using System.Collections;
using Emberveil.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Emberveil
{
    /// <summary>The whole flow: title, hero select, match, results. The only component placed in the scene by hand.</summary>
    public sealed class Game : MonoBehaviour
    {
        public enum Screen { Title, Select, Match, Ending, Results }

        static readonly Vector3 Stage = GroundHeight.Place(MapLayout.BasePosition(0) + new Vec2(2f, -3f));

        public Screen Current { get; private set; }
        public MatchRunner Runner { get; private set; }
        public Hud Hud { get; private set; }
        public Menus Menus { get; private set; }

        CameraRig _rig;
        CombatFx _fx;
        BarsRenderer _bars;
        GroundMarkers _markers;
        Tutorial _tutorial;
        CanvasGroup _hudGroup;
        UnitView _display;
        GameObject _pedestal;
        int _hero;

        /// <summary>When set before a match starts, a bot plays the hero on screen.</summary>
        public bool Autopilot;

        /// <summary>Menus and the pause hardly move, so more pictures a second than this would only warm the phone.</summary>
        const int MenuFrameRate = 60;
        bool _playing;
        int FrameRate => _playing ? SaveData.Current.frameRate : Mathf.Min(SaveData.Current.frameRate, MenuFrameRate);

        void Awake()
        {
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;
            _hero = SaveData.Current.lastHero;

            _rig = Camera.main.gameObject.AddComponent<CameraRig>();
            new GameObject("Sound").AddComponent<Sfx>().transform.SetParent(transform);

            Runner = Child("Match").AddComponent<MatchRunner>();
            Runner.Rig = _rig;
            Runner.Happened += React;
            _markers = Child("Markers").AddComponent<GroundMarkers>();

            // Components read their references in Awake, so the object stays inactive until they are set.
            var effects = Child("Effects");
            effects.SetActive(false);
            _fx = effects.AddComponent<CombatFx>();
            _fx.Runner = Runner;
            _fx.Rig = _rig;
            effects.SetActive(true);

            Child("Skill Lights").AddComponent<SkillLights>().Rig = _rig;
            Child("Contact Shadows").AddComponent<ContactShadows>().Runner = Runner;
            _bars = Child("Bars").AddComponent<BarsRenderer>();
            _bars.Runner = Runner;
            _bars.Camera = _rig.Camera;

            BuildInterface();
            ApplySettings();
        }

        GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go;
        }

        void BuildInterface()
        {
            var events = Child("Events");
            events.AddComponent<EventSystem>();
            events.AddComponent<InputSystemUIInputModule>();

            var canvasObject = Child("Interface");
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvasObject.AddComponent<GraphicRaycaster>();

            var safe = UiKit.Fill(canvasObject.transform, "Safe Area");
            safe.gameObject.AddComponent<SafeArea>();
            var hud = UiKit.Fill(safe, "Hud");
            _hudGroup = UiKit.Group(hud);
            Hud = hud.gameObject.AddComponent<Hud>();
            Hud.Build(Runner, _markers, _rig);
            Hud.PausePressed = Pause;
            _tutorial = Child("Tutorial").AddComponent<Tutorial>();
            _tutorial.Build(Runner, Hud);

            Menus = UiKit.Fill(safe, "Menus").gameObject.AddComponent<Menus>();
            Menus.Build(Runner);
            Menus.Play = () => Menus.Through(EnterSelect);
            Menus.GoHome = () => Menus.Through(EnterTitle);
            Menus.HeroChosen = ChooseHero;
            Menus.StartMatch = Menus.PlayAgain = () => Menus.Through(EnterMatch);
            Menus.Resume = Resume;
            Menus.LeaveMatch = () => { Runner.SetPaused(false); Menus.Through(EnterTitle); };
            Menus.SettingsChanged = ApplySettings;
        }

        void Start() => EnterTitle();

        void Update()
        {
            bool playing = Current == Screen.Ending || (Current == Screen.Match && !Runner.Paused);
            if (playing != _playing) { _playing = playing; Application.targetFrameRate = FrameRate; }
            if (Current == Screen.Match) Sfx.Listener = _rig.Focus;
            if (Current == Screen.Match && Runner.Sim != null) Ambience.Hear(_rig.Focus, Runner.Sim.Nav.Phase == 1, Time.deltaTime); else Ambience.Hush();
            if (Current == Screen.Title) _rig.Pose(new Vector3(Mathf.Sin(Time.time * 0.045f) * 26f, 15f, -19f), new Vector3(Mathf.Sin(Time.time * 0.045f) * 26f + 5f, 0f, 1.5f), 42f);
            if (Current == Screen.Select && _display != null)
            {
                _display.transform.rotation = Quaternion.Euler(0f, 168f + Mathf.Sin(Time.time * 0.5f) * 14f, 0f);
                _display.Pose();
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) Back();
        }

        void Back()
        {
            if (Menus.Back()) return;
            if (Current == Screen.Match) Pause();
            else if (Current == Screen.Title) Application.Quit();
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) return;
            // Android may close the app while it is in the background, so nothing should wait to be saved.
            SaveData.Current.Write();
            if (Current == Screen.Match) Pause();
        }

        // ---- Screens -----------------------------------------------------------------------

        void ShowHud(bool on)
        {
            _hudGroup.gameObject.SetActive(on);
            _bars.gameObject.SetActive(on);
            if (!on) _markers.Refresh(Runner.Sim != null && Runner.Player != null ? Runner : null);
        }

        void LeaveMatch()
        {
            Time.timeScale = 1f;
            StopAllCoroutines();
            Runner.End();
            _fx.Clear();
            _tutorial.Stop();
            if (_display != null) { Destroy(_display.gameObject); _display = null; }
            if (_pedestal != null) { Destroy(_pedestal); _pedestal = null; }
        }

        void EnterTitle()
        {
            LeaveMatch();
            Current = Screen.Title;
            ShowHud(false);
            // A real match between bots plays behind the title.
            Sfx.Listener = Vector3.up * 1000f;
            Runner.Begin(new MatchConfig { Seed = Random.Range(1, 100000) });
            Runner.FastForward(50f);
            _fx.WarmUp(new Vector3(Mathf.Sin(Time.time * 0.045f) * 26f + 5f, 0.5f, 1.5f));
            Menus.ShowTitle();
            Sfx.Music("music_title");
        }

        void EnterSelect()
        {
            LeaveMatch();
            Current = Screen.Select;
            ShowHud(false);
            _rig.Pose(Stage + new Vector3(1.5f, 2.5f, -9.4f), Stage + new Vector3(1.5f, 0.98f, 0f), 30f, true);
            _pedestal = Instantiate(Resources.Load<GameObject>("World/pedestal"), Stage, Quaternion.identity, transform);
            Menus.ShowSelect(_hero);
            ChooseHero(_hero);
            Sfx.Music("music_title");
        }

        public void ChooseHero(int hero)
        {
            _hero = hero;
            if (_display != null) Destroy(_display.gameObject);
            _display = UnitView.Create(UnitLook.Hero(hero).Prefab, transform);
            UnitLook.ShowFullDetail(_display.gameObject, UnitLook.Hero(hero).Prefab);
            _display.Exhibit(UnitLook.Hero(hero), Stage + Vector3.up * 0.36f);
            Menus.ShowHero(hero);
        }

        void EnterMatch()
        {
            LeaveMatch();
            SaveData save = SaveData.Current;
            save.lastHero = _hero;
            save.Write();
            Current = Screen.Match;
            Menus.HideAll();
            _rig.Release();
            Runner.Begin(new MatchConfig { Seed = Random.Range(1, 1000000), PlayerSlot = _hero, Autopilot = Autopilot, BotLevels = new[] { BotLevel.Normal, (BotLevel)save.difficulty } });
            ShowHud(true);
            Hud.Begin();
            _tutorial.Begin(!save.tutorialDone);
            Sfx.Music("music_battle");
        }

        void Pause()
        {
            if (Current != Screen.Match || Runner.Paused) return;
            Runner.SetPaused(true);
            Menus.ShowPause();
        }

        void Resume() { Menus.HideAll(); Runner.SetPaused(false); }

        void React(SimEvent e)
        {
            if (e.Type != SimEventType.MatchEnd) return;
            if (Current == Screen.Match) StartCoroutine(Ending(e.Index));
            else if (Current == Screen.Title) StartCoroutine(RestartBackdrop());
        }

        IEnumerator RestartBackdrop() { yield return new WaitForSeconds(3f); Menus.Through(EnterTitle); }

        IEnumerator Ending(int winner)
        {
            Current = Screen.Ending;
            bool won = winner == Runner.Player.Team;
            SaveData save = SaveData.Current;
            save.matches++;
            save.heroMatches[_hero]++;
            if (won) { save.wins++; save.heroWins[_hero]++; }
            save.bestKills = Mathf.Max(save.bestKills, Runner.Player.Kills);
            save.tutorialDone = true;
            save.Write();

            ShowHud(false);
            _tutorial.Stop();
            Sfx.Music(null);
            Vector3 core = GroundHeight.Place(MapLayout.CorePosition(1 - winner));
            _rig.Pose(core + new Vector3(0f, 14f, -15f), core + Vector3.up * 1.5f, 40f);
            Time.timeScale = 0.4f;
            yield return new WaitForSecondsRealtime(1.8f);
            Time.timeScale = 1f;
            Sfx.Ui(won ? "victory" : "defeat");
            yield return new WaitForSecondsRealtime(1.6f);
            Current = Screen.Results;
            Menus.ShowResults(won, Runner.Sim);
        }

        void ApplySettings()
        {
            SaveData s = SaveData.Current;
            GraphicsTier.Apply(s.quality, FrameRate);
            Sfx.EffectsVolume = s.effects;
            Sfx.MusicVolume = s.music;
            _rig.ShakeEnabled = s.shake;
        }
    }
}
