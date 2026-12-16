using System.Collections.Generic;
using UMA;
using UnityEngine;

/// <summary>Procedural "East Asian base face" sculpt for the UMA 3 male face slot (mesh space: X lateral, -Y forward, Z up, metres).</summary>
public static class Sculpt
{
    public static string Report = "";

    static float W(Vector2 p, Vector2 c, float r)
    {
        float d = (p - c).magnitude / r;
        if (d >= 1f) return 0f;
        float a = 1f - d * d;
        return a * a;
    }

    public static MeshModifier Build(SlotDataAsset asset, string slotName)
    {
        var md = asset.meshData;
        var v = md.vertices; var n = md.normals; var tg = md.tangents;
        int N = v.Length;
        var delta = new Vector3[N];
        bool Front(int i) => n[i].y < -0.15f && v[i].y < -0.03f;
        for (int i = 0; i < N; i++)
        {
            if (!Front(i)) continue;
            var p = new Vector2(v[i].x, v[i].z);
            var q = new Vector2(Mathf.Abs(v[i].x), v[i].z);
            delta[i] += new Vector3(0, 0.0050f, 0.0025f) * W(q, new Vector2(0.030f, 1.876f), 0.022f);           // brow ridge back + up
            float lidFade = Mathf.Clamp01((v[i].z - 1.864f) / 0.004f);
            delta[i] += new Vector3(0, -0.0035f, 0) * W(q, new Vector2(0.035f, 1.868f), 0.015f) * lidFade;     // shallower socket above the lid
            delta[i] += new Vector3(0, 0.0030f, 0) * W(p, new Vector2(0f, 1.862f), 0.013f);                    // flatter nasal root
            delta[i] += new Vector3(0, -0.0020f, 0) * W(q, new Vector2(0.032f, 1.835f), 0.018f);               // fuller mid-face
            delta[i] += new Vector3(0, 0, 0.0008f) * W(q, new Vector2(0.049f, 1.856f), 0.008f);                // lifted outer corner
            float rim = Mathf.Clamp01(1f - Mathf.Abs(v[i].z - 1.8625f) / 0.0035f);
            delta[i] += new Vector3(0, 0, -0.0008f) * W(q, new Vector2(0.035f, 1.8625f), 0.016f) * rim;      // lower, fuller upper lid
        }
        // weld by position, smooth the outer eye corner
        var key = new Dictionary<Vector3Int, int>();
        var grp = new int[N];
        var gpos = new List<Vector3>(); var gcount = new List<int>(); var gfront = new List<bool>();
        for (int i = 0; i < N; i++)
        {
            var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1e5f), Mathf.RoundToInt(v[i].y * 1e5f), Mathf.RoundToInt(v[i].z * 1e5f));
            if (!key.TryGetValue(k, out int g)) { g = gpos.Count; key[k] = g; gpos.Add(Vector3.zero); gcount.Add(0); gfront.Add(false); }
            grp[i] = g; gpos[g] += v[i] + delta[i]; gcount[g]++; gfront[g] |= Front(i);
        }
        int G = gpos.Count;
        var pos = new Vector3[G]; var orig = new Vector3[G];
        for (int g = 0; g < G; g++) pos[g] = gpos[g] / gcount[g];
        for (int i = 0; i < N; i++) orig[grp[i]] = v[i];
        var adj = new List<HashSet<int>>(); for (int g = 0; g < G; g++) adj.Add(new HashSet<int>());
        var tris = new List<int>();
        for (int s = 0; s < md.submeshes.Length; s++)
        {
            var t = md.submeshes[s].GetBaseTriangles();
            for (int k = 0; k + 2 < t.Length; k += 3)
            {
                int a = grp[t[k]], b = grp[t[k + 1]], c = grp[t[k + 2]];
                adj[a].Add(b); adj[a].Add(c); adj[b].Add(a); adj[b].Add(c); adj[c].Add(a); adj[c].Add(b);
                tris.Add(a); tris.Add(b); tris.Add(c);
            }
        }
        var sw = new float[G];
        for (int g = 0; g < G; g++) sw[g] = gfront[g] ? W(new Vector2(Mathf.Abs(orig[g].x), orig[g].z), new Vector2(0.050f, 1.855f), 0.013f) : 0f;
        for (int it = 0; it < 8; it++)
        {
            var next = (Vector3[])pos.Clone();
            for (int g = 0; g < G; g++)
            {
                if (sw[g] <= 0f || adj[g].Count == 0) continue;
                var avg = Vector3.zero; foreach (int h in adj[g]) avg += pos[h]; avg /= adj[g].Count;
                next[g] = pos[g] + 0.5f * sw[g] * (avg - pos[g]);
            }
            pos = next;
        }
        // normals: rotate each original normal by the change of its welded area-weighted face normal
        var nOld = new Vector3[G]; var nNew = new Vector3[G];
        for (int k = 0; k < tris.Count; k += 3)
        {
            int a = tris[k], b = tris[k + 1], c = tris[k + 2];
            var fo = Vector3.Cross(orig[b] - orig[a], orig[c] - orig[a]);
            var fn = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            nOld[a] += fo; nOld[b] += fo; nOld[c] += fo; nNew[a] += fn; nNew[b] += fn; nNew[c] += fn;
        }
        var mm = ScriptableObject.CreateInstance<MeshModifier>();
        var dm = new MeshModifier.Modifier { SlotName = slotName, Scale = 1f, adjustments = new VertexDeltaAdjustmentCollection() };
        var nm = new MeshModifier.Modifier { SlotName = slotName, Scale = 1f, adjustments = new VertexNormalAdjustmentCollection() };
        int moved = 0; float maxD = 0f;
        for (int i = 0; i < N; i++)
        {
            int g = grp[i];
            var d = pos[g] - v[i];
            if (d.sqrMagnitude < 1e-12f) continue;
            moved++; maxD = Mathf.Max(maxD, d.magnitude);
            dm.adjustments.Add(new VertexDeltaAdjustment { vertexIndex = i, delta = d });
            var rot = Quaternion.FromToRotation(nOld[g].normalized, nNew[g].normalized);
            var t3 = tg != null && tg.Length == N ? (Vector3)tg[i] : Vector3.right;
            nm.adjustments.Add(new VertexNormalAdjustment { vertexIndex = i, normal = (rot * n[i]).normalized, tangent = rot * t3, rotation = Quaternion.identity, weight = 0.9999f });
        }
        mm.runtimeModifiers.Add(dm);
        mm.runtimeModifiers.Add(nm);
        Report = "verts " + N + " groups " + G + " moved " + moved + " max " + (maxD * 1000f).ToString("F2") + " mm";
        return mm;
    }
}
