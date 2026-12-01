using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MuzafferHoca.AR
{
    /// <summary>Prosedürel mesh yardımcıları.</summary>
    public static class ARMeshUtil
    {
        static readonly HashSet<(int, int, int)> s_Seen = new();
        static readonly List<int> s_Front = new();
        static readonly List<int> s_Back = new();

        /// <summary>
        /// Aynı köşeleri hem ön hem ters sargıyla kullanan "çift taraflı" yaprak/taç yaprak mesh'lerinde
        /// RecalculateNormals ön/arka normalleri birbirini sıfırlar (mobil GPU'da siyah/NaN/titreme).
        /// Bu yardımcı ters sargılı kopya üçgenleri bulur, onları ters normalli ayrı köşelere taşır ve
        /// doğru normaller üretir. Kopya üçgen yoksa düz RecalculateNormals ile aynıdır.
        /// </summary>
        public static void RecalculateNormalsDoubleSided(Mesh mesh)
        {
            if (mesh == null) return;
            if (mesh.subMeshCount != 1) { mesh.RecalculateNormals(); return; }

            int[] tris = mesh.triangles;
            s_Seen.Clear(); s_Front.Clear(); s_Back.Clear();
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                int lo = Mathf.Min(a, Mathf.Min(b, c));
                int hi = Mathf.Max(a, Mathf.Max(b, c));
                int mid = a + b + c - lo - hi;
                var list = s_Seen.Add((lo, mid, hi)) ? s_Front : s_Back;
                list.Add(a); list.Add(b); list.Add(c);
            }

            if (s_Back.Count == 0)
            {
                mesh.RecalculateNormals();
                return;
            }

            mesh.SetTriangles(s_Front, 0);
            mesh.RecalculateNormals();

            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            Vector2[] uv = mesh.uv;
            Color[] col = mesh.colors;
            int vc = v.Length;

            var v2 = new Vector3[vc * 2];
            var n2 = new Vector3[vc * 2];
            for (int i = 0; i < vc; i++)
            {
                v2[i] = v[i]; v2[i + vc] = v[i];
                n2[i] = n[i]; n2[i + vc] = -n[i];
            }

            if (vc * 2 > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = v2;
            mesh.normals = n2;
            if (uv != null && uv.Length == vc)
            {
                var uv2 = new Vector2[vc * 2];
                for (int i = 0; i < vc; i++) { uv2[i] = uv[i]; uv2[i + vc] = uv[i]; }
                mesh.uv = uv2;
            }
            if (col != null && col.Length == vc)
            {
                var c2 = new Color[vc * 2];
                for (int i = 0; i < vc; i++) { c2[i] = col[i]; c2[i + vc] = col[i]; }
                mesh.colors = c2;
            }

            var all = new List<int>(s_Front.Count + s_Back.Count);
            all.AddRange(s_Front);
            for (int i = 0; i < s_Back.Count; i++) all.Add(s_Back[i] + vc);
            mesh.SetTriangles(all, 0);
            mesh.RecalculateBounds();

            s_Seen.Clear(); s_Front.Clear(); s_Back.Clear();
        }
    }
}
