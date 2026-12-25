// Edit mode: tries sleeping poses for the boss and pictures them from the match camera and from near the ground.
var prefab = UnityEngine.Resources.Load<UnityEngine.GameObject>("Characters/boss");
var hide = UnityEngine.HideFlags.HideAndDontSave;
var cg = new UnityEngine.GameObject("cam") { hideFlags = hide }; var cam = cg.AddComponent<UnityEngine.Camera>(); cam.farClipPlane = 200;
var rt = new UnityEngine.RenderTexture(640, 480, 24, UnityEngine.RenderTextureFormat.ARGB32, UnityEngine.RenderTextureReadWrite.sRGB); rt.antiAliasing = 4; cam.targetTexture = rt;
var sheet = new UnityEngine.Texture2D(1920, 960, UnityEngine.TextureFormat.RGB24, false);
var report = "";
for (int i = 0; i < 3; i++) {
  var go = UnityEngine.Object.Instantiate(prefab); go.hideFlags = hide;
  var j = new System.Collections.Generic.Dictionary<string, UnityEngine.Transform>(); foreach (var t in go.GetComponentsInChildren<UnityEngine.Transform>()) j[t.name] = t;
  if (i == 0) foreach (var n in new[] { "hips", "chest", "head", "upperarm.l", "lowerarm.l", "hand.l", "upperleg.l", "lowerleg.l", "foot.l", "toes.l" }) report += n + j[n].position.ToString("0.00") + " ";
  void Bend(string n, float pitch) => j[n].rotation = UnityEngine.Quaternion.AngleAxis(pitch, UnityEngine.Vector3.right) * j[n].rotation;
  void Point(string n, string next, UnityEngine.Vector3 way) => j[n].rotation = UnityEngine.Quaternion.FromToRotation(j[next].position - j[n].position, way) * j[n].rotation;
  float[][] bends = { new float[] { -8, 16, 20, 2 }, new float[] { -14, 12, 16, 12 }, new float[] { 0, 18, 14, -12 } };
  void Turn(string n, float yaw, float roll) => j[n].rotation = UnityEngine.Quaternion.Euler(0, yaw, roll) * j[n].rotation;
  Bend("hips", bends[i][0]); Bend("spine", bends[i][1]); Bend("chest", bends[i][2]); Turn("chest", 8, 5); Bend("head", bends[i][3]); Turn("head", 16, 12);
  foreach (var s in new[] { -1f, 1f }) {
    string e = (j["upperarm.l"].position.x < 0f) == (s < 0f) ? ".l" : ".r";
    var foot = j["foot" + e].rotation; float near = s < 0f ? 1f : 0.8f;
    Point("upperleg" + e, "lowerleg" + e, new UnityEngine.Vector3(s * 0.85f, i == 1 ? 0.35f : 0.12f, 0.60f));
    Point("lowerleg" + e, "foot" + e, new UnityEngine.Vector3(-s * 0.45f, i == 1 ? -0.65f : -0.45f, 0.65f));
    j["foot" + e].rotation = UnityEngine.Quaternion.Euler(-20, s * 12f, 0) * foot;
    Point("upperarm" + e, "lowerarm" + e, new UnityEngine.Vector3(s * 0.62f, -0.62f, 0.48f * near));
    Point("lowerarm" + e, "hand" + e, s < 0f ? new UnityEngine.Vector3(0.62f, -0.55f, 0.55f) : new UnityEngine.Vector3(-0.15f, -0.62f, 0.76f));
  }
  var skin = go.GetComponentInChildren<UnityEngine.SkinnedMeshRenderer>(); var mesh = new UnityEngine.Mesh(); skin.BakeMesh(mesh, true);
  float low = 9f; foreach (var v in mesh.vertices) low = UnityEngine.Mathf.Min(low, v.y);
  var still = new UnityEngine.GameObject("still", typeof(UnityEngine.MeshFilter), typeof(UnityEngine.MeshRenderer)) { hideFlags = hide };
  still.GetComponent<UnityEngine.MeshFilter>().sharedMesh = mesh; still.GetComponent<UnityEngine.MeshRenderer>().sharedMaterial = skin.sharedMaterial; UnityEngine.Object.DestroyImmediate(go);
  var at = Emberveil.GroundHeight.Place(new Emberveil.Sim.Vec2(0, 24));
  still.transform.localScale = UnityEngine.Vector3.one * 2.5f; still.transform.rotation = UnityEngine.Quaternion.Euler(0, 180, 0); still.transform.position = at + UnityEngine.Vector3.down * low * 2.5f;
  for (int k = 0; k < 2; k++) {
    cam.fieldOfView = k == 0 ? 26 : 34; cam.transform.rotation = UnityEngine.Quaternion.Euler(k == 0 ? 53 : 18, k == 0 ? 0 : 25, 0); cam.transform.position = at + UnityEngine.Vector3.up * 1.6f - cam.transform.forward * (k == 0 ? 22f : 15f);
    cam.Render(); UnityEngine.RenderTexture.active = rt; sheet.ReadPixels(new UnityEngine.Rect(0, 0, 640, 480), i * 640, 480 - k * 480);
  }
  UnityEngine.Object.DestroyImmediate(still); UnityEngine.Object.DestroyImmediate(mesh);
}
UnityEngine.RenderTexture.active = null; sheet.Apply(); System.IO.File.WriteAllBytes("Tools/dev/shots/pose.png", UnityEngine.ImageConversion.EncodeToPNG(sheet));
UnityEngine.Object.DestroyImmediate(cg); UnityEngine.Object.DestroyImmediate(sheet); rt.Release();
return report;
