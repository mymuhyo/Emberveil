// Edit mode: how many meshes and triangles the world has (whole detail, and the simplest detail level where a mesh has levels).
var rows = new System.Collections.Generic.List<(long, string)>(); long full = 0, low = 0; int n = 0; long maw = 0; int mawN = 0;
foreach (var r in UnityEngine.Object.FindObjectsByType<UnityEngine.MeshRenderer>(UnityEngine.FindObjectsInactive.Exclude)) {
  var f = r.GetComponent<UnityEngine.MeshFilter>(); if (f == null || f.sharedMesh == null) continue; var m = f.sharedMesh; long t = 0, l = 0;
  for (int i = 0; i < m.subMeshCount; i++) { t += m.GetIndexCount(i) / 3; l += (m.lodCount > 1 ? m.GetLod(i, m.lodCount - 1).indexCount : m.GetIndexCount(i)) / 3; }
  n++; full += t; low += l; rows.Add((t, r.name + (m.lodCount > 1 ? "(levels)" : "")));
  if (r.GetComponentInParent<Emberveil.MawView>() != null || r.name.StartsWith("Stone Bridge")) { maw += t; mawN++; }
}
rows.Sort((a, b) => b.Item1.CompareTo(a.Item1)); string s = ""; for (int i = 0; i < 14; i++) s += rows[i].Item2 + ":" + rows[i].Item1 + " ";
return "meshes " + n + " triangles " + full + " simplest " + low + " maw " + mawN + "/" + maw + " | " + s;
