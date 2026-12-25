using Emberveil.Sim;
using UnityEngine;

namespace Emberveil
{
    /// <summary>Short tips during the first match. Each waits until its moment comes and leaves once followed.
    /// What the places of the forest are for is told once, also to players who know the basics.</summary>
    public sealed class Tutorial : MonoBehaviour
    {
        MatchRunner _runner;
        Hud _hud;
        bool _running, _places, _shown, _cast, _attacked, _bought, _toldLow, _toldTower, _toldBridge, _toldBrush, _toldHeight;
        int _step;
        float _stepAt;
        Vec2 _start;

        public void Build(MatchRunner runner, Hud hud) { _runner = runner; _hud = hud; runner.Happened += React; }
        void OnDestroy() { if (_runner != null) _runner.Happened -= React; }

        /// <param name="basics">Also teach how to move, fight and buy.</param>
        public void Begin(bool basics)
        {
            _running = basics;
            _places = true;
            _shown = _cast = _attacked = _bought = _toldLow = _toldTower = _toldBridge = _toldBrush = _toldHeight = false;
            _step = 0;
            _start = _runner.Player.Position;
            _stepAt = Time.time + 1f;
        }

        public void Stop() => _running = _places = false;

        void React(SimEvent e)
        {
            if (!_running || _runner.Player == null || e.Source != _runner.Player.Id) return;
            _cast |= e.Type == SimEventType.Cast;
            _attacked |= e.Type == SimEventType.Attack;
            _bought |= e.Type == SimEventType.Buy;
        }

        void Update()
        {
            if (!_running && !_places || _runner.Sim == null || _runner.Player == null || _runner.Paused || Time.time < _stepAt) return;
            Unit me = _runner.Player;
            if (_places && me.Alive && (!_running || _step > 4) && TellPlace(me)) return;
            if (!_running) return;
            switch (_step)
            {
                case 0: Step("Put your left thumb anywhere on the left side and drag to move.", Vec2.Distance(me.Position, _start) > 5f); break;
                case 1: Step("You start with gold. Tap the suggested item under the map to buy it.", _bought); break;
                case 2: Step("Walk along the sandy path with your minions. They protect you from towers.", Vec2.Distance(me.Position, MapLayout.BasePosition(me.Team)) > MapLayout.BaseRadius + 3f); break;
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
            else if (!_toldBridge && _runner.Sim.NextShiftAt - _runner.Sim.Time < 9f) Once(ref _toldBridge, "Glowing bridges and gates change with the tide. Faint blue marks on the map show where the next ones open.");
            else if (!_toldTower && NearTower(me)) Once(ref _toldTower, "Red circles show tower range. Let your minions go in first so the tower aims at them.");
            else if (!_toldBrush && MapLayout.BrushAt(me.Position) >= 0) Once(ref _toldBrush, "Tall grass hides you from enemies outside it. Attacking reveals you for a moment.");
            else if (!_toldHeight && MapLayout.LevelAt(me.Position) != 0)
                Once(ref _toldHeight, "High ground sees down, but nobody sees up from below. Walls block sight for everyone.");
            if (_toldLow && _toldBridge && _toldTower && _toldBrush && _toldHeight) { _running = false; SaveData.Current.tutorialDone = true; }
        }

        /// <summary>Says what a place is for when the player first comes near one.</summary>
        bool TellPlace(Unit me)
        {
            int told = SaveData.Current.placesTold;
            if (told == AllPlaces) return _places = false;
            foreach (var spot in _runner.Sim.Spots)
            {
                int bit = 1 << (int)spot.Kind;
                if ((told & bit) != 0 || Vec2.Distance(spot.Position, me.Position) > 11f || spot.Kind == SpotKind.Rune && _runner.Sim.Time < spot.KnownReadyAt[me.Team]) continue;
                return Tell(bit, spot.Kind switch
                {
                    SpotKind.Stone => "A watch stone. Stand beside it for two seconds, and it shows your team everything around it.",
                    SpotKind.Spring => "A healing spring. Step into the water to win back health and mana. It needs a minute to fill again.",
                    _ => "A tide rune. The first hero to touch it gets its power. New ones rise whenever the tide turns.",
                });
            }
            if ((told & ElderPlace) != 0) return false;
            foreach (var u in _runner.Sim.Units)
                if (u.Alive && u.Kind == UnitKind.Camp && u.Camp == CampKind.Elder && u.VisibleTo[me.Team] && Vec2.Distance(u.Position, me.Position) < 11f)
                    return Tell(ElderPlace, "The forest elder. Defeat it, and your hits burn and slow. Whoever defeats you takes that power.");
            return false;
        }

        const int ElderPlace = 8, AllPlaces = 15;

        bool Tell(int bit, string text)
        {
            SaveData.Current.placesTold |= bit;
            SaveData.Current.Write();
            _hud.Announcer.Tip(text, 8f);
            _stepAt = Time.time + 10f;
            return true;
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
