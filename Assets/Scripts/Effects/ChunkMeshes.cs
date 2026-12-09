using System.Collections.Generic;
using UnityEngine;

namespace UiTEscapeRoom.Effects
{
    /// <summary>
    /// Procedural shapes for debris: irregular rubble chunks, whole bricks with chipped corners, and wood
    /// splinters. Each kind has several variants made once and shared, so pieces never look all the same.
    /// </summary>
    /// <remarks>
    /// All meshes are about one unit across (bricks and splinters are unit boxes along their long axis) and
    /// centred on the origin: scale the transform to the size wanted. Faces are flat shaded, UVs are box
    /// projected in object space, and vertex colours are white so a material tint shows through.
    /// </remarks>
    public static class ChunkMeshes
    {
        const int k_ChunkVariants = 14;
        const int k_BrickVariants = 6;
        const int k_SplinterVariants = 10;

        static Mesh[] s_Chunks;
        static Mesh[] s_Bricks;
        static Mesh[] s_Splinters;

        /// <summary>A random irregular chunk of rubble.</summary>
        public static Mesh Chunk() => Pick(ref s_Chunks, k_ChunkVariants, BuildChunk);

        /// <summary>A random whole brick with small chips, one unit along each axis.</summary>
        public static Mesh Brick() => Pick(ref s_Bricks, k_BrickVariants, BuildBrick);

        /// <summary>A random wood splinter, one unit long along Z.</summary>
        public static Mesh Splinter() => Pick(ref s_Splinters, k_SplinterVariants, BuildSplinter);

        static Mesh Pick(ref Mesh[] cache, int count, System.Func<int, Mesh> build)
        {
            if (cache == null)
            {
                cache = new Mesh[count];
                for (var i = 0; i < count; i++)
                    cache[i] = build(i);
            }
            return cache[Random.Range(0, count)];
        }

        // ---- Shapes ----------------------------------------------------------------------------------

        static Mesh BuildChunk(int seed)
        {
            var rnd = new System.Random(1000 + seed);
            var points = new List<Vector3>();
            switch (seed % 3)
            {
                case 0:
                    // A battered box: every corner pushed in or out by its own amount.
                    foreach (var c in BoxCorners())
                        points.Add(Vector3.Scale(c, new Vector3(R(rnd, 0.6f, 1.1f), R(rnd, 0.5f, 1f), R(rnd, 0.6f, 1.1f))) * 0.5f);
                    break;
                case 1:
                    // A wedge: a lopsided triangle pushed through.
                    for (var side = -1; side <= 1; side += 2)
                    {
                        var shift = R(rnd, -0.15f, 0.15f);
                        points.Add(new Vector3(R(rnd, -0.55f, -0.35f), R(rnd, -0.45f, -0.3f), side * 0.5f * R(rnd, 0.7f, 1f)));
                        points.Add(new Vector3(R(rnd, 0.35f, 0.55f), R(rnd, -0.45f, -0.25f), side * 0.5f * R(rnd, 0.7f, 1f)));
                        points.Add(new Vector3(R(rnd, -0.2f, 0.3f) + shift, R(rnd, 0.3f, 0.5f), side * 0.5f * R(rnd, 0.6f, 1f)));
                    }
                    break;
                default:
                    // A shard: a skewed pyramid on a four-sided base.
                    points.Add(new Vector3(R(rnd, -0.5f, -0.3f), -0.35f, R(rnd, -0.5f, -0.3f)));
                    points.Add(new Vector3(R(rnd, 0.3f, 0.5f), -0.35f, R(rnd, -0.5f, -0.2f)));
                    points.Add(new Vector3(R(rnd, 0.2f, 0.5f), -0.3f, R(rnd, 0.3f, 0.5f)));
                    points.Add(new Vector3(R(rnd, -0.5f, -0.2f), -0.35f, R(rnd, 0.2f, 0.5f)));
                    points.Add(new Vector3(R(rnd, -0.25f, 0.25f), R(rnd, 0.3f, 0.55f), R(rnd, -0.25f, 0.25f)));
                    points.Add(new Vector3(R(rnd, -0.2f, 0.2f), R(rnd, 0.1f, 0.3f), R(rnd, 0.2f, 0.45f)));
                    break;
            }
            return Hull(points, "Chunk_" + seed);
        }

        static Mesh BuildBrick(int seed)
        {
            var rnd = new System.Random(2000 + seed);
            // A box with one or two corners knocked off and slightly uneven faces.
            var points = new List<Vector3>();
            var chipped = new HashSet<int> { rnd.Next(8) };
            if (rnd.NextDouble() < 0.6)
                chipped.Add(rnd.Next(8));
            var corners = BoxCorners();
            for (var i = 0; i < corners.Length; i++)
            {
                var c = corners[i] * 0.5f;
                if (!chipped.Contains(i))
                {
                    points.Add(c + new Vector3(R(rnd, -0.01f, 0.01f), R(rnd, -0.02f, 0.02f), R(rnd, -0.01f, 0.01f)));
                    continue;
                }
                // Replace the corner with three points along its edges.
                var d = R(rnd, 0.12f, 0.3f);
                points.Add(c - new Vector3(Mathf.Sign(c.x) * d, 0f, 0f));
                points.Add(c - new Vector3(0f, Mathf.Sign(c.y) * d * 1.5f, 0f));
                points.Add(c - new Vector3(0f, 0f, Mathf.Sign(c.z) * d));
            }
            return Hull(points, "Brick_" + seed);
        }

        static Mesh BuildSplinter(int seed)
        {
            var rnd = new System.Random(3000 + seed);
            // A long thin sliver, pointed at one or both ends, along Z.
            var points = new List<Vector3>();
            var rings = new[] { -0.5f, -0.2f, 0.15f, 0.5f };
            var bothPointed = rnd.NextDouble() < 0.5;
            for (var r = 0; r < rings.Length; r++)
            {
                var z = rings[r];
                var taper = r == rings.Length - 1 ? 0.15f : (r == 0 && bothPointed ? 0.25f : 1f);
                var w = R(rnd, 0.6f, 1f) * taper;
                var h = R(rnd, 0.3f, 0.6f) * taper;
                var skew = new Vector2(R(rnd, -0.15f, 0.15f), R(rnd, -0.1f, 0.1f));
                points.Add(new Vector3(-w * 0.5f + skew.x, -h * 0.5f + skew.y, z));
                points.Add(new Vector3(w * 0.5f + skew.x, -h * 0.4f + skew.y, z + R(rnd, -0.05f, 0.05f)));
                points.Add(new Vector3(w * 0.4f + skew.x, h * 0.5f + skew.y, z));
                points.Add(new Vector3(-w * 0.45f + skew.x, h * 0.45f + skew.y, z + R(rnd, -0.05f, 0.05f)));
            }
            // Width and height above are relative: squash to a splinter's proportions.
            for (var i = 0; i < points.Count; i++)
                points[i] = Vector3.Scale(points[i], new Vector3(0.12f, 0.06f, 1f));
            return Hull(points, "Splinter_" + seed);
        }

        static Vector3[] BoxCorners()
        {
            var corners = new Vector3[8];
            for (var i = 0; i < 8; i++)
                corners[i] = new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1);
            return corners;
        }

        static float R(System.Random rnd, float min, float max) => min + (float)rnd.NextDouble() * (max - min);

        // ---- Convex hull -----------------------------------------------------------------------------

        /// <summary>
        /// Builds a flat-shaded mesh of the convex hull of <paramref name="points"/> (a simple gift-wrap over
        /// all triangles; fine for the dozen or so points a chunk has).
        /// </summary>
        public static Mesh Hull(List<Vector3> points, string name)
        {
            var centre = Vector3.zero;
            foreach (var p in points)
                centre += p;
            centre /= points.Count;

            var faces = new List<int[]>();
            var n = points.Count;
            for (var a = 0; a < n; a++)
            for (var b = a + 1; b < n; b++)
            for (var c = b + 1; c < n; c++)
            {
                var normal = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
                if (normal.sqrMagnitude < 1e-10f)
                    continue;
                normal.Normalize();
                var d = Vector3.Dot(normal, points[a]);
                bool front = false, back = false;
                for (var k = 0; k < n && !(front && back); k++)
                {
                    if (k == a || k == b || k == c)
                        continue;
                    var s = Vector3.Dot(normal, points[k]) - d;
                    if (s > 1e-5f) front = true;
                    else if (s < -1e-5f) back = true;
                }
                if (front && back)
                    continue;
                // All other points are on one side: a hull face. Orient it away from the centre.
                if (front || Vector3.Dot(normal, centre) - d > 0f)
                    faces.Add(new[] { a, c, b });
                else
                    faces.Add(new[] { a, b, c });
            }

            // Coplanar points make overlapping triangles; drop duplicates covering the same plane area by
            // keeping each unique triangle once (good enough for these small shapes).
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            var seen = new HashSet<string>();
            foreach (var f in faces)
            {
                var key = Key(f);
                if (!seen.Add(key))
                    continue;
                var p0 = points[f[0]];
                var p1 = points[f[1]];
                var p2 = points[f[2]];
                var nrm = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                var start = vertices.Count;
                foreach (var p in new[] { p0, p1, p2 })
                {
                    vertices.Add(p);
                    normals.Add(nrm);
                    uvs.Add(BoxUV(p, nrm));
                }
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            var colors = new Color32[vertices.Count];
            for (var i = 0; i < colors.Length; i++)
                colors[i] = new Color32(255, 255, 255, 255);
            mesh.colors32 = colors;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        static string Key(int[] f)
        {
            var s = new[] { f[0], f[1], f[2] };
            System.Array.Sort(s);
            return s[0] + "," + s[1] + "," + s[2];
        }

        /// <summary>Object-space box projection: picks the two axes most parallel to the face.</summary>
        public static Vector2 BoxUV(Vector3 p, Vector3 n)
        {
            var a = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            if (a.x >= a.y && a.x >= a.z)
                return new Vector2(p.z, p.y);
            if (a.y >= a.z)
                return new Vector2(p.x, p.z);
            return new Vector2(p.x, p.y);
        }
    }
}
