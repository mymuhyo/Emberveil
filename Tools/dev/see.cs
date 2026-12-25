// Shoots rays from a hero's chest and head to the camera through the real scene, on every floor cell, in both tides.
var skip = new[] { "grass", "crowns", "oak", "mist", "shafts", "motes", "clouds", "horizon", "flowers", "glow", "water", "scene_tall", "statue" };  // the last two open up for heroes, like crowns
var holder = new UnityEngine.GameObject("see") { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
bool back = UnityEngine.Physics.queriesHitBackfaces; UnityEngine.Physics.queriesHitBackfaces = true;
int meshes = 0;
var names = new System.Collections.Generic.Dictionary<string, int>();
var spots = new System.Text.StringBuilder();
int floor = 0, none = 0, half = 0, listed = 0;
try {
  foreach (var f in UnityEngine.Object.FindObjectsByType<UnityEngine.MeshFilter>(UnityEngine.FindObjectsSortMode.None)) {
    if (f.sharedMesh == null) continue;
    string n = (f.sharedMesh.name + " " + f.name).ToLowerInvariant();
    if (System.Array.Exists(skip, s => n.Contains(s))) continue;
    var g = new UnityEngine.GameObject(f.sharedMesh.name) { hideFlags = UnityEngine.HideFlags.HideAndDontSave };
    g.transform.SetParent(holder.transform, false);
    g.transform.SetPositionAndRotation(f.transform.position, f.transform.rotation); g.transform.localScale = f.transform.lossyScale;
    g.AddComponent<UnityEngine.MeshCollider>().sharedMesh = f.sharedMesh; meshes++;
  }
  UnityEngine.Physics.SyncTransforms();
  var toCamera = UnityEngine.Quaternion.Euler(53f, 0f, 0f) * UnityEngine.Vector3.back;
  int count = Emberveil.Sim.MapGrid.Width * Emberveil.Sim.MapGrid.Height;
  for (int i = 0; i < count; i++) {
    if (Emberveil.Sim.MapGrid.KindOf(i, 0) != Emberveil.Sim.GroundKind.Floor && Emberveil.Sim.MapGrid.KindOf(i, 1) != Emberveil.Sim.GroundKind.Floor) continue;
    floor++;
    var feet = Emberveil.GroundHeight.Place(Emberveil.Sim.MapGrid.CenterOf(i));
    UnityEngine.RaycastHit a, b;
    bool chest = UnityEngine.Physics.Raycast(feet + UnityEngine.Vector3.up * 0.8f, toCamera, out a, 27f), head = UnityEngine.Physics.Raycast(feet + UnityEngine.Vector3.up * 1.6f, toCamera, out b, 27f);
    if (chest) { string n = a.collider.name.Split('_')[0] + "_" + (a.collider.name.Contains("_") ? a.collider.name.Split('_')[1] : ""); names[n] = (names.TryGetValue(n, out int c) ? c : 0) + 1; }
    if (chest && head) { none++; if (listed++ < 40) spots.Append($"({feet.x:0},{feet.z:0} {b.collider.name}) "); }
    else if (chest) half++;
  }
} finally { UnityEngine.Physics.queriesHitBackfaces = back; UnityEngine.Object.DestroyImmediate(holder); }
var sb = new System.Text.StringBuilder($"meshes {meshes} floor {floor} hidden {none} chest only {half} | ");
foreach (var p in names) sb.Append(p.Key + ":" + p.Value + " ");
return sb + "| " + spots;
