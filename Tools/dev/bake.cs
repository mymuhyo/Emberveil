UnityEditor.AssetDatabase.Refresh(); var t=System.Diagnostics.Stopwatch.StartNew(); var sb=new System.Text.StringBuilder();
var bake=typeof(Emberveil.EditorTools.HeroBaker).GetMethod("Bake",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
foreach(var job in "JOBS".Split(';')){ var p=job.Split(','); System.Func<int,string> a=i=>p.Length>i&&p[i]!=""?p[i]:null; bake.Invoke(null,new object[]{p[0],a(1),a(2),p.Length>3?int.Parse(p[3]):5200}); sb.Append(p[0]+" "+t.ElapsedMilliseconds/1000+"s; "); }
UnityEditor.AssetDatabase.SaveAssets(); Emberveil.EditorTools.AssetKit.BuildClips(); UnityEditor.AssetDatabase.SaveAssets(); return sb.ToString();
