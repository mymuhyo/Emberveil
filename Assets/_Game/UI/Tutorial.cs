using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Short tips during the first match. Each waits until its moment comes and leaves once followed.</summary>
    public sealed class Tutorial : MonoBehaviour
    {
        MatchRunner _runner;
        Hud _hud;
        bool _running, _shown, _cast, _attacked, _bought, _toldLow, _toldTower, _toldBridge, _toldBrush;
        int _step;
        float _stepAt;
        Vec2 _start;

        public void Build(MatchRunner runner, Hud hud) { _runner = runner; _hud = hud; runner.Happened += React; }
        void OnDestroy() { if (_runner != null) _runner.Happened -= React; }

        public void Begin()
        {
            _running = true;
            _shown = _cast = _attacked = _bought = _toldLow = _toldTower = _toldBridge = _toldBrush = false;
            _step = 0;
            _start = _runner.Player.Position;
            _stepAt = Time.time + 1f;
        }

        public void Stop() => _running = false;

        void React(SimEvent e)
        {
            if (!_running || _runner.Player == null || e.Source != _runner.Player.Id) return;
            _cast |= e.Type == SimEventType.Cast;
            _attacked |= e.Type == SimEventType.Attack;
            _bought |= e.Type == SimEventType.Buy;
        }

        void Update()
        {
            if (!_running || _runner.Sim == null || _runner.Player == null || _runner.Paused || Time.time < _stepAt) return;
            Unit me = _runner.Player;
            switch (_step)
            {
                case 0: Step("Put your left thumb anywhere on the left side and drag to move.", Vec2.Distance(me.Position, _start) > 5f); break;
                case 1: Step("You start with gold. Tap the suggested item under the map to buy it.", _bought); break;
                case 2: Step("Walk along the sandy path with your minions. They protect you from towers.", me.Position.X > -44f || Mathf.Abs(me.Position.Y) > 14f); break;
                case 3: Step("Hold the large button to attack. Landing the last hit on a minion earns more gold.", _attacked); break;
                case 4: Step("Tap a skill to aim it automatically, or hold and drag to aim it yourself.", _cast); break;
                default: Reminders(me); break;
            }
        }

        void Step(string text, bool done)
        {
            if (!_shown && !done) { _hud.Announcer.Tip(text, 600f); _shown = true; }
            if (!done) return;
            if (_shown) _hud.Announcer.HideTip();
            _shown = false;
            _step++;
            _stepAt = Time.time + 1.2f;
        }

        void Reminders(Unit me)
        {
            if (!me.Alive) return;
            if (!_toldLow && me.HpFraction < 0.35f) Once(ref _toldLow, "Low on health? Step back and tap the house button to return to base and heal.");
            else if (!_toldBridge && _runner.Sim.NextShiftAt - _runner.Sim.Time < 9f) Once(ref _toldBridge, "Glowing bridges change places. Watch the faint outlines on the map to see where they go next.");
            else if (!_toldTower && NearTower(me)) Once(ref _toldTower, "Red circles show tower range. Let your minions go in first so the tower aims at them.");
            else if (!_toldBrush && MapLayout.BrushAt(me.Position) >= 0) Once(ref _toldBrush, "Tall grass hides you from enemies outside it. Attacking reveals you for a moment.");
            if (_toldLow && _toldBridge && _toldTower && _toldBrush) { _running = false; SaveData.Current.tutorialDone = true; }
        }

        void Once(ref bool flag, string text) { flag = true; _hud.Announcer.Tip(text, 7f); _stepAt = Time.time + 9f; }

        bool NearTower(Unit me)
        {
            foreach (var u in _runner.Sim.Units)
                if (u.IsStructure && u.Alive && u.Team != me.Team && Vec2.Distance(u.Position, me.Position) < u.AttackRange + 3f) return true;
            return false;
        }
    }
}
