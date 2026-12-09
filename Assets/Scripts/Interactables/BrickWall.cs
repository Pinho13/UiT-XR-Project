using System.Collections;
using System.Collections.Generic;
using UiTEscapeRoom.Effects;
using UnityEngine;
using UnityEngine.Events;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A hand-laid brick wall the hammer can break, brick by brick.
    /// </summary>
    /// <remarks>
    /// The wall is built from its settings when it loads (and in the editor, for previewing): bricks in running
    /// bond, each with its own colour, slight tilt and depth so it looks laid by hand, with recessed mortar.
    /// It renders as one mesh and collides as one mesh, both rebuilt when bricks go.
    ///
    /// The wall's local frame: X along the wall, Y up, and the front face at Z = 0 facing -Z (toward the
    /// player). The origin is the bottom centre of the front face.
    ///
    /// A hit damages the bricks around where it lands (more and further with a harder swing). Damaged bricks
    /// crack and sink a little; broken ones burst into chunks. Any brick left with nothing under it then
    /// drops out whole, row by row, so a hole opens upward the way a real wall gives. Once enough of the
    /// passage area is gone the middle of the wall caves in.
    /// </remarks>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
    public class BrickWall : MonoBehaviour, IHammerTarget
    {
        [Header("Shape")]
        [SerializeField, Tooltip("Width and height of the wall, in metres.")]
        Vector2 m_Size = new Vector2(3.4f, 2.8f);

        [SerializeField, Tooltip("Brick length, height and depth, in metres (without mortar).")]
        Vector3 m_Brick = new Vector3(0.23f, 0.068f, 0.105f);

        [SerializeField, Tooltip("Mortar joint thickness, in metres.")]
        float m_Mortar = 0.01f;

        [SerializeField, Tooltip("Changes the random look: colours, tilts and loose bricks.")]
        int m_Seed = 7;

        [Header("Look")]
        [SerializeField, Tooltip("Brick colours; each brick picks one and varies it slightly.")]
        Color[] m_BrickColors =
        {
            new Color(0.62f, 0.24f, 0.15f), new Color(0.68f, 0.3f, 0.18f), new Color(0.55f, 0.19f, 0.12f),
            new Color(0.7f, 0.38f, 0.25f), new Color(0.42f, 0.16f, 0.11f),
        };

        [SerializeField]
        Color m_MortarColor = new Color(0.52f, 0.5f, 0.46f);

        [SerializeField, Tooltip("Material using vertex colours (e.g. URP Particles/Lit, opaque).")]
        Material m_Material;

        [Header("Breaking")]
        [SerializeField, Tooltip("Off for walls that only show hits (dust and chips) but never lose bricks.")]
        bool m_Breakable = true;

        [SerializeField, Tooltip("Bricks at the ends are keyed into the walls beside them and never drop.")]
        bool m_KeyedEnds = true;

        [SerializeField, Tooltip("Area that has to open for the player to pass: centre X, bottom Y, width, height.")]
        Rect m_Passage = new Rect(-0.55f, 0f, 1.1f, 2.05f);

        [SerializeField, Range(0.05f, 1f), Tooltip("Share of passage bricks to knock out before the rest caves in.")]
        float m_CollapseAt = 0.25f;

        [SerializeField, Tooltip("Loose and missing bricks at the start, around this local point (hints where to hit).")]
        Vector2 m_LooseSpot = new Vector2(0.1f, 1.3f);

        [SerializeField, Tooltip("Number of bricks already missing at the loose spot.")]
        int m_MissingAtStart = 2;

        [SerializeField, Tooltip("Number of bricks already cracked around the loose spot.")]
        int m_CrackedAtStart = 6;

        [SerializeField]
        UnityEvent m_OnOpened = new UnityEvent();

        class Brick
        {
            public int row;
            public float x0, x1;          // cell extent along the wall (with mortar)
            public Vector3 centre;        // local centre of the brick itself
            public Vector3 size;          // brick size
            public Quaternion tilt;
            public Color color;
            public int health;
            public bool alive = true;
            public bool cracked;
            public bool keyed;
            public bool inPassage;
        }

        readonly List<Brick> m_Bricks = new List<Brick>();
        readonly List<List<Brick>> m_Rows = new List<List<Brick>>();
        Mesh m_Mesh;
        Mesh m_CollisionMesh;
        int m_PassageTotal;
        int m_PassageGone;

        public bool isOpen { get; private set; }

        public UnityEvent onOpened => m_OnOpened;

        public Vector2 size => m_Size;

        void OnEnable()
        {
            Build();
        }

        void OnValidate()
        {
            if (isActiveAndEnabled)
                Build();
        }

        void OnDestroy()
        {
            DestroyMesh(m_Mesh);
            DestroyMesh(m_CollisionMesh);
        }

        static void DestroyMesh(Mesh mesh)
        {
            if (mesh == null)
                return;
            if (Application.isPlaying)
                Destroy(mesh);
            else
                DestroyImmediate(mesh);
        }

        // ---- Building --------------------------------------------------------------------------------

        void Build()
        {
            isOpen = false;
            m_Bricks.Clear();
            m_Rows.Clear();
            var rnd = new System.Random(m_Seed);

            var cellH = m_Brick.y + m_Mortar;
            var cellL = m_Brick.x + m_Mortar;
            var rows = Mathf.Max(1, Mathf.FloorToInt(m_Size.y / cellH));
            var half = m_Size.x * 0.5f;
            m_PassageTotal = 0;
            m_PassageGone = 0;

            for (var r = 0; r < rows; r++)
            {
                var row = new List<Brick>();
                m_Rows.Add(row);
                // Running bond: every other row starts with a half brick.
                var x = -half;
                var first = true;
                while (x < half - 0.02f)
                {
                    var length = first && r % 2 == 1 ? cellL * 0.5f : cellL;
                    first = false;
                    var x1 = Mathf.Min(half, x + length);
                    if (half - x1 < cellL * 0.25f)
                        x1 = half; // don't leave a sliver at the end
                    var brick = new Brick
                    {
                        row = r,
                        x0 = x,
                        x1 = x1,
                        keyed = m_KeyedEnds && (x <= -half + 0.001f || x1 >= half - 0.001f),
                        health = rnd.NextDouble() < 0.4 ? 2 : 1,
                    };
                    var len = (x1 - x) - m_Mortar;
                    var depthJitter = R(rnd, -0.004f, 0.004f);
                    brick.size = new Vector3(len * R(rnd, 0.985f, 1f), m_Brick.y * R(rnd, 0.96f, 1f), m_Brick.z);
                    brick.centre = new Vector3((x + x1) * 0.5f, r * cellH + m_Mortar * 0.5f + m_Brick.y * 0.5f, m_Brick.z * 0.5f + depthJitter);
                    brick.tilt = Quaternion.Euler(R(rnd, -0.6f, 0.6f), R(rnd, -0.8f, 0.8f), R(rnd, -0.5f, 0.5f));
                    var baseColor = m_BrickColors.Length > 0 ? m_BrickColors[rnd.Next(m_BrickColors.Length)] : Color.red;
                    var shade = R(rnd, 0.85f, 1.12f);
                    brick.color = new Color(baseColor.r * shade, baseColor.g * shade * R(rnd, 0.95f, 1.05f), baseColor.b * shade, 1f);
                    brick.inPassage = InPassage(brick.centre);
                    if (brick.inPassage)
                        m_PassageTotal++;
                    row.Add(brick);
                    m_Bricks.Add(brick);
                    x = x1;
                }
            }

            ApplyStartDamage(rnd);
            Rebuild();
        }

        void ApplyStartDamage(System.Random rnd)
        {
            if (!m_Breakable)
                return;
            var spot = new Vector3(m_LooseSpot.x, m_LooseSpot.y, 0f);
            var byDistance = new List<Brick>(m_Bricks);
            byDistance.Sort((a, b) => Flat(a.centre - spot).CompareTo(Flat(b.centre - spot)));
            var missing = 0;
            var cracked = 0;
            foreach (var brick in byDistance)
            {
                if (missing < m_MissingAtStart && !brick.keyed)
                {
                    brick.alive = false;
                    missing++;
                    if (brick.inPassage)
                        m_PassageGone++;
                    continue;
                }
                if (cracked < m_CrackedAtStart && rnd.NextDouble() < 0.75)
                {
                    Crack(brick);
                    cracked++;
                }
                if (missing >= m_MissingAtStart && cracked >= m_CrackedAtStart)
                    break;
            }
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.y * 1.6f).sqrMagnitude;

        static float R(System.Random rnd, float min, float max) => min + (float)rnd.NextDouble() * (max - min);

        bool InPassage(Vector3 centre)
        {
            // The passage has an arched top so the collapse looks natural.
            var halfW = m_Passage.width * 0.5f;
            var dx = centre.x - m_Passage.x;
            if (Mathf.Abs(dx) > halfW || centre.y < m_Passage.y)
                return false;
            var shoulder = m_Passage.y + m_Passage.height - halfW * 0.6f;
            if (centre.y <= shoulder)
                return true;
            var arch = Mathf.Sqrt(Mathf.Max(0f, 1f - (dx / halfW) * (dx / halfW))) * halfW * 0.6f;
            return centre.y <= shoulder + arch;
        }

        void Crack(Brick brick)
        {
            brick.cracked = true;
            brick.color *= 0.72f;
            brick.color.a = 1f;
            brick.centre.z += 0.006f;
            brick.tilt *= Quaternion.Euler(Random.Range(-3f, 3f), Random.Range(-4f, 4f), Random.Range(-2.5f, 2.5f));
        }

        // ---- Mesh ------------------------------------------------------------------------------------

        void Rebuild()
        {
            if (m_Mesh == null)
            {
                m_Mesh = new Mesh { name = "Brick Wall", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m_Mesh.MarkDynamic();
            }
            if (m_CollisionMesh == null)
                m_CollisionMesh = new Mesh { name = "Brick Wall Collision", hideFlags = HideFlags.DontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };

            var vertices = new List<Vector3>(m_Bricks.Count * 60);
            var normals = new List<Vector3>(m_Bricks.Count * 60);
            var uvs = new List<Vector2>(m_Bricks.Count * 60);
            var colors = new List<Color>(m_Bricks.Count * 60);
            var triangles = new List<int>(m_Bricks.Count * 90);
            var colVerts = new List<Vector3>(m_Bricks.Count * 8);
            var colTris = new List<int>(m_Bricks.Count * 36);
            var cellH = m_Brick.y + m_Mortar;

            foreach (var brick in m_Bricks)
            {
                if (!brick.alive)
                    continue;

                // Mortar bed: fills the joint around the brick, set back from the face.
                var cellCentre = new Vector3((brick.x0 + brick.x1) * 0.5f, brick.row * cellH + cellH * 0.5f, m_Brick.z * 0.5f + 0.004f);
                var cellSize = new Vector3(brick.x1 - brick.x0, cellH, m_Brick.z * 0.9f);
                AddBox(vertices, normals, uvs, colors, triangles, cellCentre, Quaternion.identity, cellSize, m_MortarColor, 0f, true);

                // The brick, with bevelled front edges.
                AddBox(vertices, normals, uvs, colors, triangles, brick.centre, brick.tilt, brick.size, brick.color, 0.006f, false);

                AddCollisionBox(colVerts, colTris, cellCentre, new Vector3(cellSize.x, cellSize.y, m_Brick.z));
            }

            m_Mesh.Clear();
            m_Mesh.SetVertices(vertices);
            m_Mesh.SetNormals(normals);
            m_Mesh.SetUVs(0, uvs);
            m_Mesh.SetColors(colors);
            m_Mesh.SetTriangles(triangles, 0);
            m_Mesh.RecalculateBounds();
            m_Mesh.RecalculateTangents();

            m_CollisionMesh.Clear();
            m_CollisionMesh.SetVertices(colVerts);
            m_CollisionMesh.SetTriangles(colTris, 0);
            m_CollisionMesh.RecalculateBounds();

            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            if (m_Material != null)
                GetComponent<MeshRenderer>().sharedMaterial = m_Material;
            var meshCollider = GetComponent<MeshCollider>();
            meshCollider.sharedMesh = null;
            meshCollider.sharedMesh = colVerts.Count > 0 ? m_CollisionMesh : null;
        }

        /// <summary>
        /// Adds a box. With a bevel, the front (-Z) face is inset and joined to the sides by slanted faces.
        /// Mortar beds only need their front and sides.
        /// </summary>
        static void AddBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t,
            Vector3 centre, Quaternion rotation, Vector3 size, Color color, float bevel, bool skipBack)
        {
            var h = size * 0.5f;
            Vector3 P(float x, float y, float z) => centre + rotation * new Vector3(x, y, z);

            var b = Mathf.Min(bevel, Mathf.Min(h.x, h.y) * 0.5f);
            // Corners: front face at -h.z (inset by the bevel), the rest of the box behind it.
            var f00 = P(-h.x + b, -h.y + b, -h.z);
            var f10 = P(h.x - b, -h.y + b, -h.z);
            var f11 = P(h.x - b, h.y - b, -h.z);
            var f01 = P(-h.x + b, h.y - b, -h.z);
            var m00 = P(-h.x, -h.y, -h.z + b);
            var m10 = P(h.x, -h.y, -h.z + b);
            var m11 = P(h.x, h.y, -h.z + b);
            var m01 = P(-h.x, h.y, -h.z + b);
            var k00 = P(-h.x, -h.y, h.z);
            var k10 = P(h.x, -h.y, h.z);
            var k11 = P(h.x, h.y, h.z);
            var k01 = P(-h.x, h.y, h.z);

            Quad(v, n, uv, c, t, f00, f01, f11, f10, color);                 // front
            if (b > 0f)
            {
                var edge = color * 0.92f;
                edge.a = 1f;
                Quad(v, n, uv, c, t, m00, m01, f01, f00, edge);             // left bevel
                Quad(v, n, uv, c, t, f10, f11, m11, m10, edge);             // right bevel
                Quad(v, n, uv, c, t, m00, f00, f10, m10, edge);             // bottom bevel
                Quad(v, n, uv, c, t, f01, m01, m11, f11, edge);             // top bevel
            }
            Quad(v, n, uv, c, t, k00, k01, m01, m00, color);                 // left
            Quad(v, n, uv, c, t, m10, m11, k11, k10, color);                 // right
            Quad(v, n, uv, c, t, k00, m00, m10, k10, color);                 // bottom
            Quad(v, n, uv, c, t, m01, k01, k11, m11, color);                 // top
            if (!skipBack)
                Quad(v, n, uv, c, t, k10, k11, k01, k00, color);             // back
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t,
            Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color color)
        {
            var normal = Vector3.Cross(b - a, e - a).normalized;
            var start = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            for (var i = 0; i < 4; i++)
            {
                n.Add(normal);
                c.Add(color);
            }
            uv.Add(ChunkMeshes.BoxUV(a, normal) * 4f);
            uv.Add(ChunkMeshes.BoxUV(b, normal) * 4f);
            uv.Add(ChunkMeshes.BoxUV(d, normal) * 4f);
            uv.Add(ChunkMeshes.BoxUV(e, normal) * 4f);
            t.Add(start); t.Add(start + 1); t.Add(start + 2);
            t.Add(start); t.Add(start + 2); t.Add(start + 3);
        }

        static void AddCollisionBox(List<Vector3> v, List<int> t, Vector3 centre, Vector3 size)
        {
            var h = size * 0.5f;
            var s = v.Count;
            for (var i = 0; i < 8; i++)
                v.Add(centre + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z));
            int[] faces =
            {
                0, 2, 3, 0, 3, 1, // front
                4, 5, 7, 4, 7, 6, // back
                0, 4, 6, 0, 6, 2, // left
                1, 3, 7, 1, 7, 5, // right
                0, 1, 5, 0, 5, 4, // bottom
                2, 6, 7, 2, 7, 3, // top
            };
            foreach (var f in faces)
                t.Add(s + f);
        }

        // ---- Hits ------------------------------------------------------------------------------------

        public void OnHammerHit(HammerHit hit)
        {
            if (!m_Breakable || isOpen)
            {
                ImpactEffects.Hit(Surface.Brick, hit.point, hit.normal, hit.strength * 0.7f);
                return;
            }

            var local = transform.InverseTransformPoint(hit.point);
            var radius = Mathf.Lerp(0.09f, 0.19f, hit.strength);
            var damage = hit.strong ? 1 : 0;

            // The brick struck directly, then the others around it.
            Brick struck = null;
            var best = float.MaxValue;
            foreach (var brick in m_Bricks)
            {
                if (!brick.alive)
                    continue;
                var d = Flat(brick.centre - local);
                if (d < best)
                {
                    best = d;
                    struck = brick;
                }
            }

            var broken = new List<Brick>();
            var crackedAny = false;
            if (struck != null)
            {
                foreach (var brick in m_Bricks)
                {
                    if (!brick.alive)
                        continue;
                    var dx = (brick.centre.x - local.x) / (radius * 1.4f);
                    var dy = (brick.centre.y - local.y) / radius;
                    var falloff = 1f - Mathf.Sqrt(dx * dx + dy * dy);
                    if (brick != struck && falloff <= 0f)
                        continue;

                    var hurt = brick == struck
                        ? damage + (hit.strength > 0.75f ? 1 : 0)
                        : (Random.value < 0.2f + falloff * hit.strength * 1.2f ? damage : 0);
                    if (hurt <= 0)
                    {
                        if (brick == struck && !brick.cracked)
                        {
                            Crack(brick);
                            crackedAny = true;
                        }
                        continue;
                    }

                    brick.health -= hurt;
                    if (brick.health <= 0 && !brick.keyed)
                        broken.Add(brick);
                    else if (!brick.cracked)
                    {
                        Crack(brick);
                        crackedAny = true;
                    }
                }
            }

            foreach (var brick in broken)
                Shatter(brick, hit);

            var normal = hit.normal;
            ImpactEffects.Hit(Surface.Brick, hit.point, normal, hit.strength, broken.Count > 0);
            // Mortar dust trickles out of the joints above the hit.
            ImpactEffects.DustTrickle(Surface.Brick, hit.point + transform.up * 0.12f + normal * 0.02f, broken.Count > 0 ? 12 : 5);
            CameraShake.Add(broken.Count > 0 ? 0.28f : 0.14f);

            if (broken.Count > 0 || crackedAny)
            {
                Rebuild();
                if (broken.Count > 0)
                    StartCoroutine(DropUnsupported(hit.velocity));
            }
        }

        void Shatter(Brick brick, HammerHit hit)
        {
            brick.alive = false;
            if (brick.inPassage)
                m_PassageGone++;

            var world = transform.TransformPoint(brick.centre);
            var size = Vector3.Scale(brick.size, transform.lossyScale);
            var push = (-transform.forward * 0.4f + hit.velocity.normalized * 0.6f).normalized;
            var material = m_Material != null ? m_Material : ImpactEffects.chipMaterial;

            // Two to four irregular chunks, never the same twice.
            var pieces = Random.Range(2, 5);
            for (var i = 0; i < pieces; i++)
            {
                var along = transform.right * ((i + 0.5f) / pieces - 0.5f) * size.x;
                var scale = new Vector3(size.x / pieces * Random.Range(0.9f, 1.3f), size.y * Random.Range(0.8f, 1.1f), size.z * Random.Range(0.6f, 1f));
                var velocity = push * Random.Range(0.4f, 1.6f) * (0.6f + hit.strength) + Random.insideUnitSphere * 0.5f;
                Debris.Spawn(ChunkMeshes.Chunk(), material, Tint(brick.color), world + along, transform.rotation * Random.rotation,
                    scale, 0.5f / pieces, velocity, Random.insideUnitSphere * 9f, Surface.Brick);
            }
        }

        Color Tint(Color c)
        {
            // Debris uses the vertex-coloured material with white vertices, so the tint carries the colour.
            var shade = Random.Range(0.9f, 1.05f);
            return new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
        }

        /// <summary>
        /// Drops every brick left with nothing under it, a row at a time from the bottom up, so the hole grows
        /// upward with a short cascade.
        /// </summary>
        IEnumerator DropUnsupported(Vector3 hitVelocity)
        {
            yield return new WaitForSeconds(0.06f);
            for (var r = 1; r < m_Rows.Count; r++)
            {
                var dropped = 0;
                foreach (var brick in m_Rows[r])
                {
                    if (!brick.alive || brick.keyed || Supported(brick))
                        continue;
                    brick.alive = false;
                    if (brick.inPassage)
                        m_PassageGone++;
                    DropWhole(brick, hitVelocity);
                    dropped++;
                }
                if (dropped > 0)
                {
                    Rebuild();
                    yield return new WaitForSeconds(Random.Range(0.04f, 0.09f));
                }
            }

            if (!isOpen && m_PassageTotal > 0 && m_PassageGone >= m_PassageTotal * m_CollapseAt)
                StartCoroutine(Collapse());
        }

        bool Supported(Brick brick)
        {
            if (brick.row == 0)
                return true;
            var below = m_Rows[brick.row - 1];
            foreach (var other in below)
            {
                if (!other.alive)
                    continue;
                var overlap = Mathf.Min(brick.x1, other.x1) - Mathf.Max(brick.x0, other.x0);
                if (overlap > (brick.x1 - brick.x0) * 0.2f)
                    return true;
            }
            return false;
        }

        void DropWhole(Brick brick, Vector3 push)
        {
            var world = transform.TransformPoint(brick.centre);
            var size = Vector3.Scale(brick.size, transform.lossyScale);
            var material = m_Material != null ? m_Material : ImpactEffects.chipMaterial;
            var velocity = -transform.forward * Random.Range(0.2f, 0.9f) + push.normalized * 0.2f + Random.insideUnitSphere * 0.15f;

            // Now and then a falling brick breaks in two on the way out.
            if (Random.value < 0.25f)
            {
                for (var i = -1; i <= 1; i += 2)
                {
                    var piece = new Vector3(size.x * Random.Range(0.42f, 0.55f), size.y, size.z);
                    Debris.Spawn(ChunkMeshes.Brick(), material, Tint(brick.color), world + transform.right * i * size.x * 0.25f,
                        transform.rotation * brick.tilt, piece, 0.9f, velocity, Random.insideUnitSphere * 4f, Surface.Brick);
                }
                return;
            }

            Debris.Spawn(ChunkMeshes.Brick(), material, Tint(brick.color), world, transform.rotation * brick.tilt, size, 1.8f,
                velocity, Random.insideUnitSphere * 3f, Surface.Brick);
        }

        /// <summary>The passage area gives way: its bricks tumble out, top first, in a cloud of dust.</summary>
        IEnumerator Collapse()
        {
            isOpen = true;
            var centre = transform.TransformPoint(new Vector3(m_Passage.x, m_Passage.y + m_Passage.height * 0.5f, 0f));
            ImpactEffects.Collapse(Surface.Brick, centre, -transform.forward, new Vector2(m_Passage.width, m_Passage.height));
            CameraShake.Add(0.65f);

            var falling = new List<Brick>();
            foreach (var brick in m_Bricks)
                if (brick.alive && brick.inPassage)
                    falling.Add(brick);
            falling.Sort((a, b) => b.row.CompareTo(a.row));

            var spawned = 0;
            for (var i = 0; i < falling.Count; i++)
            {
                var brick = falling[i];
                brick.alive = false;
                m_PassageGone++;
                // Only some bricks become debris; the dust hides the rest and it keeps the physics light.
                if (spawned < 70 && Random.value < 0.75f)
                {
                    DropWhole(brick, -transform.forward * 2f);
                    spawned++;
                }
                if (i % 8 == 7)
                {
                    Rebuild();
                    yield return new WaitForSeconds(0.025f);
                }
            }
            Rebuild();

            // Whatever hung above the opening follows.
            yield return DropUnsupported(-transform.forward);
            m_OnOpened.Invoke();
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.6f);
            Gizmos.DrawWireCube(new Vector3(m_Passage.x, m_Passage.y + m_Passage.height * 0.5f, 0f), new Vector3(m_Passage.width, m_Passage.height, 0.02f));
        }
    }
}
