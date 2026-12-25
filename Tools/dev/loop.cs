// Play Mode, in a match: time and garbage of each part of MatchRunner.Update, called on its own.
var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); var r=g.Runner; var sim=r.Sim; var sb=new System.Text.StringBuilder(); r.SetPaused(true);
System.Action<string,int,System.Action> time=(name,n,act)=>{ act(); System.GC.Collect(); long m=System.GC.GetTotalMemory(false); int gc0=System.GC.CollectionCount(0); var w=System.Diagnostics.Stopwatch.StartNew(); for(int i=0;i<n;i++) act(); w.Stop(); long used=System.GC.GetTotalMemory(false)-m; sb.Append(name+": "+(w.Elapsed.TotalMilliseconds/n).ToString("F3")+" ms, "+(System.GC.CollectionCount(0)==gc0?(used/n)+" B":"collected")+"\n"); };
var F=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance; var fog=typeof(Emberveil.MatchRunner).GetField("_fog",F).GetValue(r); var floors=(Emberveil.FloorLight[])typeof(Emberveil.MatchRunner).GetField("_floors",F).GetValue(r);
var sight=new Emberveil.Sim.SightMap(); int team=r.Player.Team; var fogLook=typeof(Emberveil.FogView).GetMethod("Look",F); var args=new object[]{sim,team};
time("fog: what the team sees (10 a second)",30,()=>sight.Look(sim,team));
time("fog: all of the lookup (10 a second)",30,()=>fogLook.Invoke(fog,args));
time("fog: easing and upload (every picture)",60,()=>((Emberveil.FogView)fog).Show(sim,team,0.0001f));
time("spots (every picture)",100,()=>{ foreach (var s in r.Spots) s.Show(sim.Spots[s.Index],team,sim.Time,0.01f); });
time("maw (every picture)",100,()=>r.Maw.Show(sim,r.Boss,0.01f));
time("floors (every picture)",100,()=>{ foreach (var f in floors) f.Show(sim,0.01f); });
time("units (every picture)",100,()=>{ foreach (var v in r.Views) v.Refresh(0.5f,0.001f,team,UnityEngine.Time.time); });
time("rules step (30 a second)",90,()=>sim.Step());
var vision=typeof(Emberveil.Sim.MatchSim).GetMethod("UpdateVision",F); time("rules: vision (10 a second, inside the step)",30,()=>vision.Invoke(sim,null));
sb.Append("units "+sim.Units.Count+" views "+r.Views.Count+" "+UnityEditor.Compilation.CompilationPipeline.codeOptimization); r.SetPaused(false); return sb.ToString();
