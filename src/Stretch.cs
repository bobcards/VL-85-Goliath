using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;

namespace HeavyLift
{
    // Makes the Tarantula body bigger by moving every point of every body mesh through one shared rule,
    // so panels, doors, landing gear and collision shapes stay joined. The cockpit keeps its size.
    static class Stretch
    {
        public const float Wide = 1.0f, Tall = 0.5f, Long = 4.0f;       // metres added
        const float X0 = 1.7f;                                          // inside this half-width the body is widened
        const float Y0 = -2.6f, Y1 = -0.9f;                             // wall height that is made taller
        const float Z0 = -2.9f, Z1 = 3.3f;                              // middle section that is made longer
        const float TaperBack = 6.0f, TaperFront = 10.4f;               // width and height blend back to the cockpit's

        // Old position on the aircraft -> new position (x right, y up, z forward).
        public static Vector3 F(Vector3 p)
        {
            float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TaperBack, TaperFront, p.z));
            float x = p.x + Mathf.Sign(p.x) * Mathf.Min(Mathf.Abs(p.x) / X0, 1f) * Wide * 0.5f * t;
            float y = p.y + Mathf.InverseLerp(Y0, Y1, p.y) * Tall * t;
            float k = Long / (Z1 - Z0), z = p.z + Mathf.Clamp(p.z, Z0, Z1) * k;
            return new Vector3(x, y, z);
        }

        static readonly string[] Rigid = { "rampStrut", "wingStrut" };  // the game scales these itself

        public static void Apply(Transform root)
        {
            var all = root.GetComponentsInChildren<Transform>(true).Where(t => t != root).ToArray();
            var toRoot = root.worldToLocalMatrix;
            var old = all.ToDictionary(t => t, t => toRoot * t.localToWorldMatrix); old[root] = Matrix4x4.identity;
            foreach (var t in all) t.position = root.TransformPoint(F(old[t].GetColumn(3)));   // parents come first in this list

            var cache = new Dictionary<Mesh, List<(Matrix4x4 a, Matrix4x4 b, Mesh m)>>(); var raw = new Dictionary<Mesh, Mesh>(); int changed = 0, kept = 0;
            Mesh Bend(Mesh m, Transform t)
            {
                var a = old[t]; var b = (toRoot * t.localToWorldMatrix).inverse;
                if (cache.TryGetValue(m, out var l)) { foreach (var e in l) if (e.a == a && e.b == b) return e.m; } else cache[m] = l = new List<(Matrix4x4, Matrix4x4, Mesh)>();
                if (!raw.TryGetValue(m, out var r)) raw[m] = r = Readable(m);
                var v = r.vertices; float most = 0;
                for (int i = 0; i < v.Length; i++) { var n = b.MultiplyPoint3x4(F(a.MultiplyPoint3x4(v[i]))); most = Mathf.Max(most, (n - v[i]).sqrMagnitude); v[i] = n; }
                Mesh o = m;
                if (most > 1e-6f) { o = UnityEngine.Object.Instantiate(r); o.name = m.name + "_big"; o.vertices = v; o.RecalculateBounds(); changed++; } else kept++;
                l.Add((a, b, o)); return o;
            }
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null && !Rigid.Any(mf.name.StartsWith)) mf.sharedMesh = Bend(mf.sharedMesh, mf.transform);
            foreach (var mc in root.GetComponentsInChildren<MeshCollider>(true)) if (mc.sharedMesh != null) mc.sharedMesh = Bend(mc.sharedMesh, mc.transform);
            foreach (var bc in root.GetComponentsInChildren<BoxCollider>(true))
            {
                var a = old[bc.transform]; var b = (toRoot * bc.transform.localToWorldMatrix).inverse; var box = new Bounds(); bool first = true;
                for (int i = 0; i < 8; i++)
                {
                    var c = bc.center + Vector3.Scale(bc.size * 0.5f, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2 & 1) * 2 - 1)); var n = b.MultiplyPoint3x4(F(a.MultiplyPoint3x4(c)));
                    if (first) { box = new Bounds(n, Vector3.zero); first = false; } else box.Encapsulate(n);
                }
                bc.center = box.center; bc.size = box.size;
            }
            // The ramp struts have a longest length before they are dropped.
            foreach (var ramp in root.GetComponentsInChildren<CargoRamp>(true))
            {
                R.Set(ramp, "hingeSpring", R.Get<float>(ramp, "hingeSpring") * 1.4f); R.Set(ramp, "hingeDamp", R.Get<float>(ramp, "hingeDamp") * 1.4f); R.Set(ramp, "hingeStrength", R.Get<float>(ramp, "hingeStrength") * 1.4f);
                foreach (var f in AccessTools.GetDeclaredFields(typeof(CargoRamp)))
                    if (f.GetValue(ramp) is Array arr && arr.GetType().GetElementType().Name == "Strut")
                        for (int i = 0; i < arr.Length; i++) { var s = arr.GetValue(i); R.Set(s, "maxLength", R.Get<float>(s, "maxLength") * 1.3f); arr.SetValue(s, i); }
            }
            foreach (var r in raw.Values) UnityEngine.Object.Destroy(r);
            Plugin.Log.LogInfo($"Body stretched: {changed} meshes reshaped, {kept} left as they were.");
        }

        // The game's meshes only live on the graphics card, so they are read back from there.
        internal static Mesh Readable(Mesh m)
        {
            if (m.isReadable) return UnityEngine.Object.Instantiate(m);
            var c = new Mesh { name = m.name, indexFormat = m.indexFormat };
            c.SetVertexBufferParams(m.vertexCount, m.GetVertexAttributes());
            for (int s = 0; s < m.vertexBufferCount; s++)
                using (var vb = m.GetVertexBuffer(s)) { var d = new byte[vb.stride * vb.count]; vb.GetData(d); c.SetVertexBufferData(d, 0, 0, d.Length, s, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds); }
            using (var ib = m.GetIndexBuffer()) { var d = new byte[ib.stride * ib.count]; ib.GetData(d); c.SetIndexBufferParams(ib.count, m.indexFormat); c.SetIndexBufferData(d, 0, 0, d.Length, MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds); }
            c.subMeshCount = m.subMeshCount;
            for (int i = 0; i < m.subMeshCount; i++) c.SetSubMesh(i, m.GetSubMesh(i), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            c.bounds = m.bounds; var b = c.bounds; c.RecalculateBounds();
            if ((c.bounds.size - b.size).magnitude > 0.05f * b.size.magnitude + 0.02f) throw new Exception($"mesh {m.name} did not read back correctly ({c.bounds.size} instead of {b.size})");
            return c;
        }
    }
}
