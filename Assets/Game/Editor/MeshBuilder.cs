using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace EndlessCrowd
{
    /// <summary>
    /// Builds flat-shaded low-poly meshes. Every triangle gets its own three vertices and one face normal,
    /// which is what gives the faceted look. Winding is fixed from an "outward" hint, so callers never
    /// have to think about clockwise order.
    /// </summary>
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new();
        readonly List<Vector3> normals = new();
        readonly List<int>[] subs;

        public MeshBuilder(int subMeshCount = 1)
        {
            subs = new List<int>[subMeshCount];
            for (int i = 0; i < subMeshCount; i++) subs[i] = new List<int>();
        }

        public void Tri(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, outward) < 0f)
            {
                (b, c) = (c, b);
                n = -n;
            }
            n.Normalize();
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            var list = subs[sub];
            list.Add(i); list.Add(i + 1); list.Add(i + 2);
        }

        /// <summary>a, b, c, d must go round the quad in order (either direction).</summary>
        public void Quad(int sub, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
        {
            Tri(sub, a, b, c, outward);
            Tri(sub, a, c, d, outward);
        }

        public void Box(int sub, Vector3 center, Vector3 size, Quaternion rot)
        {
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => center + rot * new Vector3(x * h.x, y * h.y, z * h.z);
            Quad(sub, P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1), rot * Vector3.right);
            Quad(sub, P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1), rot * Vector3.left);
            Quad(sub, P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1), rot * Vector3.up);
            Quad(sub, P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1), rot * Vector3.down);
            Quad(sub, P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1), rot * Vector3.forward);
            Quad(sub, P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1), rot * Vector3.back);
        }

        /// <summary>A prism whose axis is the local X axis (rotated by <paramref name="rot"/>).</summary>
        public void Cylinder(int sideSub, int capSub, Vector3 center, float radius, float length, int segments,
                             Quaternion rot, int innerCapSub = -1, float innerRatio = 0.55f, float jitter = 0f, int seed = 0)
        {
            var rng = new System.Random(seed);
            var ring = new Vector3[segments];
            for (int i = 0; i < segments; i++)
            {
                float a = (i + 0.5f) / segments * Mathf.PI * 2f;
                float r = radius * (1f + (jitter > 0f ? ((float)rng.NextDouble() * 2f - 1f) * jitter : 0f));
                ring[i] = new Vector3(0f, Mathf.Cos(a) * r, Mathf.Sin(a) * r);
            }

            float half = length * 0.5f;
            var axis = rot * Vector3.right;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                var a0 = center + rot * (ring[i] - Vector3.right * half);
                var b0 = center + rot * (ring[j] - Vector3.right * half);
                var a1 = center + rot * (ring[i] + Vector3.right * half);
                var b1 = center + rot * (ring[j] + Vector3.right * half);
                Quad(sideSub, a0, b0, b1, a1, rot * (ring[i] + ring[j]));
            }

            Cap(capSub, innerCapSub, innerRatio, center + axis * half, ring, rot, axis);
            Cap(capSub, innerCapSub, innerRatio, center - axis * half, ring, rot, -axis);
        }

        void Cap(int sub, int innerSub, float innerRatio, Vector3 capCenter, Vector3[] ring, Quaternion rot, Vector3 outward)
        {
            int n = ring.Length;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                var a = capCenter + rot * ring[i];
                var b = capCenter + rot * ring[j];
                if (innerSub >= 0)
                {
                    var ai = capCenter + rot * (ring[i] * innerRatio);
                    var bi = capCenter + rot * (ring[j] * innerRatio);
                    Quad(sub, ai, a, b, bi, outward);
                    Tri(innerSub, capCenter, ai, bi, outward);
                }
                else
                {
                    Tri(sub, capCenter, a, b, outward);
                }
            }
        }

        /// <summary>A lumpy faceted rock, flattened underneath. Fits roughly inside <paramref name="size"/>.</summary>
        public void Rock(int sub, Vector3 center, Vector3 size, int seed, int rings = 3, int sides = 7)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var pts = new Vector3[rings, sides];
            for (int y = 0; y < rings; y++)
            {
                float phi = Mathf.Lerp(-0.25f, 0.42f, (float)y / Mathf.Max(1, rings - 1)) * Mathf.PI;
                for (int x = 0; x < sides; x++)
                {
                    float th = (x + (y % 2) * 0.5f + (R() - 0.5f) * 0.3f) / sides * Mathf.PI * 2f;
                    float j = 1f + (R() - 0.5f) * 0.35f;
                    var p = new Vector3(Mathf.Cos(phi) * Mathf.Cos(th), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(th)) * j;
                    p.y = Mathf.Max(p.y, -0.45f);
                    pts[y, x] = Vector3.Scale(p, size * 0.5f);
                }
            }
            var top = Vector3.Scale(new Vector3((R() - 0.5f) * 0.3f, 1f, (R() - 0.5f) * 0.3f), size * 0.5f);
            var bottom = Vector3.Scale(new Vector3(0f, -0.45f, 0f), size * 0.5f);

            for (int x = 0; x < sides; x++)
            {
                int nx = (x + 1) % sides;
                var a = pts[0, x]; var b = pts[0, nx];
                Tri(sub, center + bottom, center + a, center + b, (a + b + bottom) / 3f);
                for (int y = 0; y < rings - 1; y++)
                {
                    var p0 = pts[y, x]; var p1 = pts[y, nx]; var p2 = pts[y + 1, nx]; var p3 = pts[y + 1, x];
                    Quad(sub, center + p0, center + p1, center + p2, center + p3, (p0 + p1 + p2 + p3) * 0.25f);
                }
                var t0 = pts[rings - 1, x]; var t1 = pts[rings - 1, nx];
                Tri(sub, center + t0, center + t1, center + top, (t0 + t1 + top) / 3f);
            }
        }

        /// <summary>A three-sided spike (grass blade) standing on <paramref name="basePos"/>.</summary>
        public void Spike(int sub, Vector3 basePos, float radius, float height, Vector3 lean, float yawDeg)
        {
            var apex = basePos + Vector3.up * height + lean;
            var b = new Vector3[3];
            for (int k = 0; k < 3; k++)
            {
                float a = (yawDeg + k * 120f) * Mathf.Deg2Rad;
                b[k] = basePos + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            }
            var centroid = (b[0] + b[1] + b[2] + apex) * 0.25f;
            for (int k = 0; k < 3; k++)
            {
                var p = b[k]; var q = b[(k + 1) % 3];
                Tri(sub, p, q, apex, (p + q + apex) / 3f - centroid);
            }
        }

        /// <summary>An octahedron: flower blossoms, petals, crystal shards.</summary>
        public void Crystal(int sub, Vector3 center, Vector3 size)
        {
            var h = size * 0.5f;
            var px = center + Vector3.right * h.x; var nx = center - Vector3.right * h.x;
            var py = center + Vector3.up * h.y; var ny = center - Vector3.up * h.y;
            var pz = center + Vector3.forward * h.z; var nz = center - Vector3.forward * h.z;
            Vector3[] ring = { px, pz, nx, nz };
            for (int k = 0; k < 4; k++)
            {
                var a = ring[k]; var b = ring[(k + 1) % 4];
                Tri(sub, a, b, py, (a + b + py) / 3f - center);
                Tri(sub, a, b, ny, (a + b + ny) / 3f - center);
            }
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetNormals(normals);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i, false);
            m.RecalculateBounds();
            return m;
        }
    }
}
