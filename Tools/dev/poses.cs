var g=UnityEngine.Object.FindAnyObjectByType<Emberveil.Game>(); UnityEngine.Time.timeScale=0f; g.Menus.gameObject.SetActive(true);
foreach(var c in UnityEngine.Object.FindObjectsByType<UnityEngine.Canvas>(UnityEngine.FindObjectsSortMode.None)) c.enabled=false;
var old=UnityEngine.GameObject.Find("Compare"); if(old!=null) UnityEngine.Object.DestroyImmediate(old); var root=new UnityEngine.GameObject("Compare").transform;
var names="CLIPS".Split(','); int n=6; var sb=new System.Text.StringBuilder();
for(int r=0;r<names.Length;r++){ var clip=Emberveil.ClipLibrary.Get(names[r],BODY); sb.Append(clip.name+" "+clip.length.ToString("F2")+"s; ");
 for(int i=0;i<n;i++){ var o=UnityEngine.Object.Instantiate(UnityEngine.Resources.Load<UnityEngine.GameObject>("Characters/HERO"),root); var a=o.GetComponent<UnityEngine.Animator>(); if(a) UnityEngine.Object.DestroyImmediate(a);
  o.AddComponent<UnityEngine.Animator>(); clip.SampleAnimation(o,clip.length*(clip.isLooping? i/(float)n : i/(n-1f))); o.transform.position=new UnityEngine.Vector3((i-2.5f)*3.1f,80f-r*4.2f,0f); o.transform.rotation=UnityEngine.Quaternion.Euler(0f,180f+TURNf,0f);} }
g.Runner.Rig.Target=null; float mid=80f-(names.Length-1)*2.1f+1.3f; g.Runner.Rig.Pose(new UnityEngine.Vector3(0f,mid+3f,-34f),new UnityEngine.Vector3(0f,mid,0f),names.Length*7.2f,true); return sb.ToString();
