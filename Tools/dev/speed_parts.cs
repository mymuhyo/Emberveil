// Play Mode, in a match: graphics time of the middle lane with single parts switched off in turn. Writes speed_parts.txt after 40 s.
var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); UnityEngine.Application.targetFrameRate=-1; UnityEngine.QualitySettings.vSyncCount=0;
var names=new[]{"all","no fog of war","no birds","no breaking towers","half resolution","no canvas"}; int n=names.Length;
var urp=(UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline; float scale=urp.renderScale;
var birds=UnityEngine.Object.FindAnyObjectByType<Emberveil.Birds>(); var canvases=UnityEngine.Object.FindObjectsByType<UnityEngine.Canvas>();
var towers=new System.Collections.Generic.HashSet<UnityEngine.Material>(); foreach(var r in UnityEngine.Object.FindObjectsByType<UnityEngine.Renderer>()) foreach(var m in r.sharedMaterials) if(m!=null&&m.IsKeywordEnabled("_BREAKS")) towers.Add(m);
g.Runner.Rig.Target=null; var all=new System.Collections.Generic.List<double>[n]; for(int i=0;i<n;i++) all[i]=new System.Collections.Generic.List<double>(); int last=0,was=-1; float t0=UnityEngine.Time.unscaledTime; var ft=new UnityEngine.FrameTiming[1];
System.Action<int> set=k=>{ UnityEngine.Shader.SetGlobalFloat("_EvFog",k==1?0f:1f); if(birds!=null) birds.enabled=k!=2; foreach(var m in towers) if(k==3) m.DisableKeyword("_BREAKS"); else m.EnableKeyword("_BREAKS"); urp.renderScale=k==4?scale*0.5f:scale; foreach(var c in canvases) if(c!=null) c.enabled=k!=5; };
UnityEditor.EditorApplication.CallbackFunction f=null; f=()=>{ if(UnityEngine.Time.frameCount==last) return; last=UnityEngine.Time.frameCount; float t=UnityEngine.Time.unscaledTime-t0; int phase=(int)(t/1.2f), k=phase%n;
 if(phase!=was){ was=phase; set(k); } if(k!=1) UnityEngine.Shader.SetGlobalFloat("_EvFog",1f); else UnityEngine.Shader.SetGlobalFloat("_EvFog",0f);
 g.Runner.Rig.Pose(new UnityEngine.Vector3(0f,22.4f,-16.8f),UnityEngine.Vector3.zero,38f,true);
 UnityEngine.FrameTimingManager.CaptureFrameTimings(); if(t-phase*1.2f>0.4f && UnityEngine.FrameTimingManager.GetLatestTimings(1,ft)>0 && ft[0].gpuFrameTime>0) all[k].Add(ft[0].gpuFrameTime);
 if(t>40f){ UnityEditor.EditorApplication.update-=f; set(0); string s=""; for(int i=0;i<n;i++){ all[i].Sort(); s+=names[i]+" "+(all[i].Count>0?all[i][all[i].Count/2].ToString("F2"):"?")+" ms ("+all[i].Count+")\n"; } System.IO.File.WriteAllText("/home/muhyo/Projects/mlbb_clone/Emberveil/Tools/dev/speed_parts.txt",s); } };
UnityEditor.EditorApplication.update+=f;
return UnityEngine.Screen.width+"x"+UnityEngine.Screen.height+" scale "+scale+" cameras "+UnityEngine.Camera.allCamerasCount+" birds "+(birds!=null)+" breaking materials "+towers.Count+" msaa "+urp.msaaSampleCount+" chip "+UnityEngine.SystemInfo.graphicsDeviceName;
