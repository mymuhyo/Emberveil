namespace Emberveil.Sim
{
    public sealed partial class MatchSim
    {
        static float SightRange(Unit u) => u.IsHero ? 13f : u.IsStructure ? 11f : 9f;

        void UpdateVision()
        {
            foreach (var u in Units) u.Brush = u.IsHero && u.Alive ? MapLayout.BrushAt(u.Position) : -1;

            foreach (var target in Units)
                for (int team = 0; team < 2; team++)
                    target.VisibleTo[team] = target.Alive && (target.Team == team || target.IsStructure || IsSeenBy(target, team));
        }

        bool IsSeenBy(Unit target, int team)
        {
            bool hidden = target.Brush >= 0 && target.RevealedUntil <= Time;
            foreach (var viewer in Units)
            {
                if (viewer.Team != team || !viewer.Alive) continue;
                float sight = SightRange(viewer);
                if (Vec2.SqrDistance(viewer.Position, target.Position) > sight * sight) continue;
                if (!hidden || viewer.Brush == target.Brush) return true;
            }
            return false;
        }

        /// <summary>True while a unit in brush is out of the other team's sight.</summary>
        public bool IsHidden(Unit u) => u.Alive && u.Brush >= 0 && !u.VisibleTo[1 - u.Team];

        void Reveal(Unit u) => u.RevealedUntil = Time + 1.2f;
    }
}
