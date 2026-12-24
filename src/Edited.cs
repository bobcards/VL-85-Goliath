using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HeavyLift
{
    // Lets anyone reshape the body: parts found in the "Goliath_edit" folder next to the mod replace the built-in ones.
    static class Edited
    {
        static string Folder => Path.Combine(Path.GetDirectoryName(typeof(Edited).Assembly.Location), "Goliath_edit");
        public static byte[] File(string name) { var p = Path.Combine(Folder, name); if (!System.IO.File.Exists(p)) return null; Plugin.Log.LogInfo("Using edited " + name); return System.IO.File.ReadAllBytes(p); }

        class Shape { public List<int[]> faces = new List<int[]>(); }
        public static void Apply(Dictionary<string, Mesh> meshes)
        {
            var path = Path.Combine(Folder, "Goliath_edited.obj"); if (!System.IO.File.Exists(path)) return;
            try
            {
                var v = new List<Vector3>(); var t = new List<Vector2>(); var n = new List<Vector3>(); var shapes = new Dictionary<string, Shape>(); Shape cur = null;
                float P(string s) => float.Parse(s, CultureInfo.InvariantCulture); int I(string s, int c) { int i = int.Parse(s, CultureInfo.InvariantCulture); return i < 0 ? c + i : i - 1; }
                foreach (var line in System.IO.File.ReadLines(path))
                {
                    var w = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length < 2) continue;
                    if (w[0] == "v") v.Add(new Vector3(-P(w[1]), P(w[2]), P(w[3])));            // the game counts sideways the other way round
                    else if (w[0] == "vt") t.Add(new Vector2(P(w[1]), P(w[2])));
                    else if (w[0] == "vn") n.Add(new Vector3(-P(w[1]), P(w[2]), P(w[3])));
                    else if (w[0] == "o" || w[0] == "g") { var k = Match(line.Substring(1).Trim(), meshes.Keys); if (k == null) { cur = null; Plugin.Log.LogWarning($"Edited model: '{line.Substring(1).Trim()}' is not a part name, skipped"); } else if (!shapes.TryGetValue(k, out cur)) shapes[k] = cur = new Shape(); }
                    else if (w[0] == "f" && cur != null)
                    {
                        var c = w.Skip(1).Select(x => { var q = x.Split('/'); return new[] { I(q[0], v.Count), q.Length > 1 && q[1] != "" ? I(q[1], t.Count) : -1, q.Length > 2 && q[2] != "" ? I(q[2], n.Count) : -1 }; }).ToArray();
                        for (int i = 1; i + 1 < c.Length; i++) { cur.faces.Add(c[0]); cur.faces.Add(c[i + 1]); cur.faces.Add(c[i]); }
                    }
                }
                int used = 0;
                foreach (var s in shapes)
                {
                    if (s.Value.faces.Count == 0) continue; var seen = new Dictionary<(int, int, int), int>(); var a = new List<Vector3>(); var b = new List<Vector3>(); var u = new List<Vector2>(); var tri = new List<int>(); bool smooth = false;
                    foreach (var f in s.Value.faces)
                    {
                        var key = (f[0], f[1], f[2]); if (!seen.TryGetValue(key, out int i)) { seen[key] = i = a.Count; a.Add(v[f[0]]); u.Add(f[1] < 0 ? new Vector2(0.42f, 0.7f) : t[f[1]]); if (f[2] < 0) { smooth = true; b.Add(Vector3.up); } else b.Add(n[f[2]].normalized); }
                        tri.Add(i);
                    }
                    var m = new Mesh { name = meshes[s.Key].name }; if (a.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    m.SetVertices(a); m.SetNormals(b); m.SetUVs(0, u); m.SetTriangles(tri, 0); if (smooth) m.RecalculateNormals(); meshes[s.Key] = m; used++;
                }
                Plugin.Log.LogInfo($"Edited model loaded: {used} of {meshes.Count} parts replaced.");
            }
            catch (Exception x) { Plugin.Log.LogError("The edited model could not be read, so the built-in body is used: " + x.Message); }
        }
        // Blender may add ".001" or the mesh's name behind the part's name.
        static string Match(string s, IEnumerable<string> keys) => keys.FirstOrDefault(k => k.Replace(' ', '_') == s.Replace(' ', '_')) ?? keys.OrderByDescending(k => k.Length).FirstOrDefault(k => { var a = k.Replace(' ', '_'); var b = s.Replace(' ', '_'); return b.StartsWith(a + ".") || b.StartsWith(a + "_" + a); });
    }
}
