using System;
using System.Collections.Generic;
using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Runs the simulation at its fixed rate and keeps one view per unit in step with it.</summary>
    public sealed class MatchRunner : MonoBehaviour
    {
        public MatchSim Sim { get; private set; }
        public Unit Player { get; private set; }
        public UnitView PlayerView { get; private set; }
        public bool Paused { get; private set; }
        public float Speed = 1f;
        public CameraRig Rig;

        /// <summary>Raised for every simulation event, right after the step that caused it.</summary>
        public event Action<SimEvent> Happened;

        public readonly List<UnitView> Views = new List<UnitView>();
        readonly Dictionary<int, UnitView> _byId = new Dictionary<int, UnitView>();
        readonly Dictionary<string, Stack<UnitView>> _pool = new Dictionary<string, Stack<UnitView>>();
        BridgeView[] _bridges;
        public SpotView[] Spots { get; private set; } = Array.Empty<SpotView>();
        WorldLook _look;
        MawView _maw;
        FloorLight[] _floors = Array.Empty<FloorLight>();
        readonly FogView _fog = new FogView();
        /// <summary>The boss while it lives, whether the player sees it or not.</summary>
        public UnitView Boss { get; private set; }
        public MawView Maw => _maw;
        float _debt;

        public UnitView ViewOf(int id) => _byId.TryGetValue(id, out var view) ? view : null;
        public int ViewerTeam => Player != null ? Player.Team : -1;

        public void Begin(MatchConfig config)
        {
            End();
            Sim = new MatchSim(config);
            Player = config.PlayerSlot >= 0 ? Sim.Heroes[config.PlayerSlot] : null;
            _bridges = FindObjectsByType<BridgeView>();
            Spots = FindObjectsByType<SpotView>();
            _look = FindAnyObjectByType<WorldLook>();
            _maw = FindAnyObjectByType<MawView>();
            _floors = FindObjectsByType<FloorLight>(FindObjectsInactive.Include);
            ShowPhase(Sim.Nav.Phase, true);
            _fog.Begin();
            _debt = 0f;
            Paused = false;
            AddMissingViews();
            PlayerView = Player != null ? ViewOf(Player.Id) : null;
            if (PlayerView != null) PlayerView.MarkAs(true);
            if (Rig == null) return;
            Rig.Target = PlayerView != null ? PlayerView.transform : null;
            Rig.Snap(PlayerView != null ? PlayerView.Position : Vector3.zero);
        }

        /// <summary>Advances quickly without showing anything, to start in the middle of the action.</summary>
        public void FastForward(float seconds)
        {
            bool running = Sim.Winner < 0;
            for (int i = Mathf.RoundToInt(seconds / MatchSim.Dt); i > 0 && Sim.Winner < 0; i--) Sim.Step();
            ShowPhase(Sim.Nav.Phase, true);
            foreach (var view in Views) { view.Sync(); view.Sync(); }
            _fog.Begin();
            AddMissingViews();
            // Skipped steps play no effects, but the end of the match must still be announced.
            if (running && Sim.Winner >= 0)
                foreach (var e in Sim.Events)
                    if (e.Type == SimEventType.MatchEnd) { React(e); Happened?.Invoke(e); break; }
        }

        public void End()
        {
            foreach (var view in Views) Release(view);
            Views.Clear();
            _byId.Clear();
            Sim = null;
            // Menus always show the arena by day.
            if (_look != null) _look.SetPhase(0, true);
            foreach (var spot in Spots) if (spot != null) spot.Rest();
            if (_maw != null) _maw.Rest();
            foreach (var floor in _floors) floor.Rest();
            FogView.Lift();
            Player = null;
            PlayerView = null;
            if (Rig != null) Rig.Target = null;
        }

        void OnDestroy() => FogView.Lift();

        public void SetPaused(bool paused)
        {
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
        }

        void Update()
        {
            if (Sim == null) return;
            if (!Paused)
            {
                _debt += Mathf.Min(Time.deltaTime, 0.1f) * Speed;
                while (_debt >= MatchSim.Dt)
                {
                    _debt -= MatchSim.Dt;
                    Step();
                    if (Sim == null) return;
                }
            }
            float alpha = _debt / MatchSim.Dt;
            foreach (var spot in Spots) spot.Show(Sim.Spots[spot.Index], ViewerTeam, Sim.Time, Time.deltaTime);
            Boss = Views.Find(view => view.Unit.Kind == UnitKind.Boss && view.Unit.Alive);
            if (_maw != null) _maw.Show(Sim, Boss, Paused ? 0f : Time.deltaTime);
            foreach (var floor in _floors) floor.Show(Sim, Paused ? 0f : Time.deltaTime);
            _fog.Show(Sim, ViewerTeam, Paused ? 0f : Time.deltaTime);
            int shown = 0;
            for (int i = Views.Count - 1; i >= 0; i--)
            {
                UnitView view = Views[i];
                view.Hidden = view.Unit.Team == ViewerTeam && Sim.IsHidden(view.Unit);
                if (view.Unit.IsStructure)
                {
                    Unit target = view.Unit.TargetId >= 0 ? Sim.Find(view.Unit.TargetId) : null;
                    view.AimAt = target != null && target.Alive ? GroundHeight.Place(target.Position) : (Vector3?)null;
                }
                view.Refresh(alpha, Time.deltaTime, ViewerTeam, Time.time);
                // Grass bends and water ripples only around heroes the player may see, or they would give enemies away.
                if (view.Unit.IsHero && view.Unit.Alive && view.Shown && shown < _heroPlaces.Length) {
                    _heroPlaces[shown++] = new Vector4(view.Position.x, view.Position.y, view.Position.z, 1f);
                    Birds.Startle(view.Position, 2.6f);
                }
                if (!view.Gone) continue;
                Views.RemoveAt(i);
                _byId.Remove(view.Unit.Id);
                Release(view);
            }
            while (shown < _heroPlaces.Length) _heroPlaces[shown++] = Vector4.zero;
            Shader.SetGlobalVectorArray(HeroPlaces, _heroPlaces);
        }

        static readonly int HeroPlaces = Shader.PropertyToID("_EvHeroes");
        readonly Vector4[] _heroPlaces = new Vector4[10];

        void Step()
        {
            if (Sim.Winner >= 0) { foreach (var view in Views) view.Sync(); return; }
            Sim.Step();
            AddMissingViews();
            foreach (var view in Views) view.Sync();
            foreach (var e in Sim.Events)
            {
                React(e);
                Happened?.Invoke(e);
                if (Sim == null) return;
            }
        }

        /// <summary>Moves the bridges, the gates and the light of the arena to one side of the tide.</summary>
        void ShowPhase(int phase, bool instant)
        {
            foreach (var bridge in _bridges) bridge.SetPhase(phase, instant);
            if (_look != null) _look.SetPhase(phase, instant);
        }

        void AddMissingViews()
        {
            foreach (var unit in Sim.Units)
            {
                if (_byId.ContainsKey(unit.Id)) continue;
                string prefab = UnitLook.For(unit).Prefab;
                UnitView view = _pool.TryGetValue(prefab, out var spare) && spare.Count > 0 ? spare.Pop() : UnitView.Create(prefab, transform);
                view.Bind(unit);
                Views.Add(view);
                _byId[unit.Id] = view;
            }
        }

        void Release(UnitView view)
        {
            view.gameObject.SetActive(false);
            if (!_pool.TryGetValue(view.name, out var spare)) _pool[view.name] = spare = new Stack<UnitView>();
            spare.Push(view);
        }

        void React(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Attack: ViewOf(e.Source)?.OnAttack(e.Value); break;
                case SimEventType.Cast: ViewOf(e.Source)?.OnCast(e.Index, e.Value); break;
                case SimEventType.AttackHit: ViewOf(e.Target)?.OnHit(Color.white, e.Flag); break;
                case SimEventType.AbilityHit: ViewOf(e.Target)?.OnHit(Palette.Ember, true); break;
                case SimEventType.BridgeShift: ShowPhase(e.Index, false); break;
                case SimEventType.MatchEnd:
                    foreach (var view in Views)
                        if (view.Unit.IsHero && view.Unit.Alive) view.PlayOnce(view.Unit.Team == e.Index ? "Skeletons_Taunt_Longer" : "Hit_B", 0.8f);
                    break;
            }
        }
    }
}
