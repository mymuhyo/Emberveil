// Puts the player beside the first middle tower of the other side, calm and unhurt. HP: share of health the tower keeps.
var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); var s=g.Runner.Sim;
Emberveil.Sim.Unit tower=null; float best=1e9f;
foreach (var u in s.Units) if (u.Kind==Emberveil.Sim.UnitKind.Tower && u.Team==g.Runner.Player.Team) { float d=Emberveil.Sim.Vec2.Distance(u.Position,new Emberveil.Sim.Vec2(-20f,0f)); if (d<best) { best=d; tower=u; } }
g.Runner.Player.Position=tower.Position+new Emberveil.Sim.Vec2(1.5f,-5f); g.Runner.Player.Hp=g.Runner.Player.Stats.Health;
tower.Hp=tower.Stats.Health*HPf; return tower.Hp+" "+tower.Position.X+" "+tower.Alive;
