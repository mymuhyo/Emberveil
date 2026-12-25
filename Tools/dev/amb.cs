// Play Mode: which place sounds play now, and how strong every place is by the map alone, day and night.
var sb=new System.Text.StringBuilder(); var names=new[]{"forest","ruin","river","base","maw","rim","night"}; var l=new float[7];
foreach (var p in new[]{("north wood",-20f,34f),("south ruin",-12f,-22f),("river",0f,-9f),("base",-66f,0f),("maw",0f,21f),("middle lane",-25f,0f),("edge",-30f,48f)}) foreach (bool night in new[]{false,true}) {
 Emberveil.Ambience.Weigh(new Emberveil.Sim.Vec2(p.Item2,p.Item3),night,l); sb.Append(p.Item1+(night?" night: ":" day: ")); for(int i=0;i<7;i++) if(l[i]>0.02f) sb.Append(names[i]+" "+l[i].ToString("F2")+"  "); sb.Append("| "); }
sb.Append("PLAYING: "); foreach (var s in UnityEngine.Object.FindObjectsByType<UnityEngine.AudioSource>()) if (s.isPlaying && s.clip!=null) sb.Append(s.clip.name+" "+s.volume.ToString("F3")+(s.loop?" loop":"")+"  ");
sb.Append("CLIPS: "+UnityEngine.Resources.LoadAll<UnityEngine.AudioClip>("Audio").Length); return sb.ToString();
