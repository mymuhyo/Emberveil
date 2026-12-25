var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); var s=g.Runner.Sim; var p=g.Runner.Player;
UnityEngine.Time.timeScale=1f;
p.Level=9; p.Hp=p.Stats.Health; p.Mana=p.Stats.Mana; for(int i=0;i<3;i++) p.Cooldowns[i]=0f; p.Buffs.Clear();
p.Position=new Emberveil.Sim.Vec2(-1.5f,0f); p.Facing=new Emberveil.Sim.Vec2(1f,0f); int n=0;
foreach(var h in s.Heroes){ if(h==p) continue; if(h.Team==p.Team){ h.Position=new Emberveil.Sim.Vec2(-60f,0f); continue;} h.Buffs.Clear(); h.Buffs.Add(new Emberveil.Sim.Buff{Kind=Emberveil.Sim.BuffKind.Root,Until=s.Time+3f}); for(int i=0;i<3;i++) h.Cooldowns[i]=9f; h.AttackTimer=9f; h.Hp=h.Stats.Health=3000; h.Position= n>2 ? new Emberveil.Sim.Vec2(60f,n) : new Emberveil.Sim.Vec2(1.4f+n*1.3f,-1.7f+(n%2)*3.2f); n++; }
p.Input.CastSlot=SLOT; p.Input.Aim=new Emberveil.Sim.Vec2(4f,0f);
float stop=UnityEngine.Time.time+WAITf; UnityEditor.EditorApplication.CallbackFunction f=null; f=()=>{ if(UnityEngine.Time.time>=stop){ UnityEngine.Time.timeScale=0f; UnityEditor.EditorApplication.update-=f; } }; UnityEditor.EditorApplication.update+=f; return 1;
