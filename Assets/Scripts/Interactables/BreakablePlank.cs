using System.Collections;
using System.Collections.Generic;
using UiTEscapeRoom.Effects;
using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A plank nailed across something at both ends. Each hammer hit splinters and loosens it; the last one
    /// snaps it where it was hit, and the two halves swing down from their nails before some drop off.
    /// </summary>
    /// <remarks>
    /// The plank is generated: rough sawn wood along local X, with nail heads near each end. Its local frame:
    /// X along the plank, Y across it, and the front face at -Z facing the player.
    /// </remarks>
    [ExecuteAlways]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider))]
    public class BreakablePlank : MonoBehaviour, IHammerTarget
    {
        [SerializeField, Tooltip("Length, width and thickness, in metres.")]
        Vector3 m_Size = new Vector3(3.8f, 0.16f, 0.03f);

        [SerializeField, Tooltip("Distance of the nails from each end, in metres.")]
        float m_NailInset = 0.07f;

        [SerializeField]
        Color m_WoodColor = new Color(0.55f, 0.4f, 0.27f);

        [SerializeField]
        Color m_NailColor = new Color(0.16f, 0.15f, 0.14f);

        [SerializeField, Tooltip("Vertex-coloured material (e.g. URP Particles/Lit, opaque).")]
        Material m_Material;

        [SerializeField, Tooltip("Strong hits it takes to snap.")]
        int m_Hits = 2;

        [SerializeField]
        int m_Seed = 1;

        Mesh m_Mesh;
        int m_Taken;
        Vector3 m_RestPosition;
        Quaternion m_RestRotation;
        Coroutine m_Wobble;

        public bool isBroken { get; private set; }

        void OnEnable()
        {
            m_Mesh = BuildBoard(m_Size, 0f, 0f, true, true, m_Seed, m_WoodColor, m_NailColor, m_NailInset, m_Mesh);
            m_Mesh.hideFlags = HideFlags.DontSave;
            GetComponent<MeshFilter>().sharedMesh = m_Mesh;
            if (m_Material != null)
                GetComponent<MeshRenderer>().sharedMaterial = m_Material;
            var box = GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(m_Size.x, m_Size.y, m_Size.z);
        }

        void OnValidate()
        {
            if (isActiveAndEnabled)
                OnEnable();
        }

        void Start()
        {
            m_RestPosition = transform.localPosition;
            m_RestRotation = transform.localRotation;
        }

        void OnDestroy()
        {
            if (m_Mesh == null)
                return;
            if (Application.isPlaying)
                Destroy(m_Mesh);
            else
                DestroyImmediate(m_Mesh);
        }

        public void OnHammerHit(HammerHit hit)
        {
            if (isBroken)
                return;

            if (hit.strong)
                m_Taken += hit.strength > 0.85f ? 2 : 1;

            if (m_Taken >= m_Hits)
            {
                Snap(hit);
                return;
            }

            ImpactEffects.Hit(Surface.Wood, hit.point, hit.normal, hit.strength);
            CameraShake.Add(hit.strong ? 0.16f : 0.08f);
            if (hit.strong)
                SpawnSplinters(hit, Random.Range(1, 3));

            // Spring back from the blow, and sit a little looser each time.
            if (m_Wobble != null)
                StopCoroutine(m_Wobble);
            m_Wobble = StartCoroutine(Wobble(hit));
        }

        IEnumerator Wobble(HammerHit hit)
        {
            var local = transform.InverseTransformPoint(hit.point);
            var side = Mathf.Clamp(local.x / (m_Size.x * 0.5f), -1f, 1f);
            var push = transform.parent != null ? transform.parent.InverseTransformDirection(hit.velocity.normalized) : hit.velocity.normalized;
            var amount = Mathf.Lerp(0.008f, 0.02f, hit.strength);
            if (hit.strong)
            {
                // Loosened: it settles at a slight new angle, pivoting about the far nail.
                m_RestRotation *= Quaternion.Euler(0f, 0f, -side * Random.Range(0.8f, 1.8f));
                m_RestPosition += Vector3.down * 0.004f;
            }

            for (var t = 0f; t < 0.45f; t += Time.deltaTime)
            {
                var spring = Mathf.Sin(t * 55f) * Mathf.Exp(-t * 9f);
                transform.localPosition = m_RestPosition + push * amount * spring;
                transform.localRotation = m_RestRotation * Quaternion.Euler(0f, side * spring * 2.5f, 0f);
                yield return null;
            }
            transform.localPosition = m_RestPosition;
            transform.localRotation = m_RestRotation;
            m_Wobble = null;
        }

        void Snap(HammerHit hit)
        {
            isBroken = true;
            if (m_Wobble != null)
                StopCoroutine(m_Wobble);

            ImpactEffects.Hit(Surface.Wood, hit.point, hit.normal, 1f, true);
            CameraShake.Add(0.32f);
            SpawnSplinters(hit, Random.Range(4, 7));

            // Break where it was hit, but not right at a nail.
            var local = transform.InverseTransformPoint(hit.point);
            var half = m_Size.x * 0.5f;
            var at = Mathf.Clamp(local.x, -half + 0.35f, half - 0.35f);

            var material = GetComponent<MeshRenderer>().sharedMaterial;
            MakeHalf(-half, at, true, hit, material);
            MakeHalf(at, half, false, hit, material);

            GetComponent<MeshRenderer>().enabled = false;
            GetComponent<Collider>().enabled = false;
        }

        /// <summary>
        /// One broken half: hinged on its nail so it swings down, with a jagged end where it snapped.
        /// </summary>
        void MakeHalf(float from, float to, bool nailAtStart, HammerHit hit, Material material)
        {
            var length = to - from;
            var piece = new GameObject(name + (nailAtStart ? "_A" : "_B"));
            piece.transform.SetParent(transform.parent, false);
            piece.transform.position = transform.TransformPoint(new Vector3((from + to) * 0.5f, 0f, 0f));
            piece.transform.rotation = transform.rotation;
            piece.transform.localScale = transform.localScale;

            var seed = m_Seed * 31 + (nailAtStart ? 1 : 2);
            var mesh = BuildBoard(new Vector3(length, m_Size.y, m_Size.z), nailAtStart ? 0f : 1f, nailAtStart ? 1f : 0f,
                nailAtStart, !nailAtStart, seed, m_WoodColor, m_NailColor, m_NailInset, null);
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;

            var box = piece.AddComponent<BoxCollider>();
            box.size = new Vector3(length * 0.92f, m_Size.y * 0.9f, m_Size.z * 0.7f);
            Debris.IgnorePlayer(box);
            // Don't catch on what it was nailed to (posts, other planks, the wall behind).
            foreach (var near in Physics.OverlapBox(piece.transform.position, Vector3.Scale(box.size * 0.5f, piece.transform.lossyScale) + Vector3.one * 0.03f, piece.transform.rotation))
            {
                if (near != box && !near.isTrigger)
                    Physics.IgnoreCollision(box, near, true);
            }

            var body = piece.AddComponent<Rigidbody>();
            body.mass = 1.5f * length;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.angularDamping = 0.15f;

            // Hinge on the nail, turning in the plane of the barricade.
            var hinge = piece.AddComponent<HingeJoint>();
            var nailX = (nailAtStart ? -1f : 1f) * (length * 0.5f - m_NailInset);
            hinge.anchor = new Vector3(nailX, 0f, 0f);
            hinge.axis = Vector3.forward;
            hinge.autoConfigureConnectedAnchor = true;
            hinge.enableCollision = false;

            body.AddForceAtPosition(hit.velocity * 0.6f + Vector3.down, hit.point, ForceMode.VelocityChange);

            var settle = piece.AddComponent<SnappedPlank>();
            settle.Begin(Random.value < 0.6f ? Random.Range(1.2f, 3.5f) : -1f);
        }

        void SpawnSplinters(HammerHit hit, int count)
        {
            var material = GetComponent<MeshRenderer>().sharedMaterial;
            for (var i = 0; i < count; i++)
            {
                var length = Random.Range(0.06f, 0.22f);
                var size = new Vector3(Random.Range(0.6f, 1.4f), Random.Range(0.6f, 1.3f), 1f) * length;
                var rotation = transform.rotation * Quaternion.Euler(Random.Range(-25f, 25f), 90f + Random.Range(-30f, 30f), Random.Range(0f, 360f));
                var velocity = (hit.normal * 1.5f + Random.insideUnitSphere + Vector3.up * 0.5f) * Random.Range(0.6f, 1.4f);
                var color = m_WoodColor * Random.Range(0.85f, 1.25f);
                color.a = 1f;
                Debris.Spawn(ChunkMeshes.Splinter(), material, color, hit.point + hit.normal * 0.02f, rotation, size, 0.03f,
                    velocity, Random.insideUnitSphere * 14f, Surface.Wood);
            }
        }

        // ---- Mesh ------------------------------------------------------------------------------------

        /// <summary>
        /// A rough board along X. <paramref name="jagStart"/> / <paramref name="jagEnd"/> (0..1) turn the ends
        /// into torn, splintered ends instead of sawn ones. Nail heads go near the ends that keep a nail.
        /// </summary>
        static Mesh BuildBoard(Vector3 size, float jagStart, float jagEnd, bool nailStart, bool nailEnd, int seed,
            Color wood, Color nail, float nailInset, Mesh mesh)
        {
            var rnd = new System.Random(seed);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var c = new List<Color>();
            var t = new List<int>();

            var hx = size.x * 0.5f;
            var hy = size.y * 0.5f;
            var hz = size.z * 0.5f;
            var tone = 0.9f + (float)rnd.NextDouble() * 0.2f;
            var woodTone = new Color(wood.r * tone, wood.g * tone, wood.b * tone, 1f);

            // The ends: a straight saw cut, or a ragged zigzag of splinters.
            var startProfile = EndProfile(rnd, jagStart, hy);
            var endProfile = EndProfile(rnd, jagEnd, hy);
            var steps = startProfile.Length;

            // Front and back faces as strips across the width, with the end profile setting each strip's length.
            for (var side = -1; side <= 1; side += 2)
            {
                var z = side * hz;
                var normal = new Vector3(0f, 0f, side);
                for (var i = 0; i < steps - 1; i++)
                {
                    var y0 = -hy + size.y * i / (steps - 1);
                    var y1 = -hy + size.y * (i + 1) / (steps - 1);
                    var a = new Vector3(-hx - startProfile[i], y0, z);
                    var b = new Vector3(-hx - startProfile[i + 1], y1, z);
                    var d = new Vector3(hx + endProfile[i + 1], y1, z);
                    var e = new Vector3(hx + endProfile[i], y0, z);
                    if (side < 0)
                        Quad(v, n, uv, c, t, a, b, d, e, normal, woodTone);
                    else
                        Quad(v, n, uv, c, t, e, d, b, a, normal, woodTone);
                }
            }

            // Long edges (top and bottom).
            var edgeTone = woodTone * 0.9f;
            edgeTone.a = 1f;
            Quad(v, n, uv, c, t, new Vector3(-hx - startProfile[0], -hy, hz), new Vector3(-hx - startProfile[0], -hy, -hz),
                new Vector3(hx + endProfile[0], -hy, -hz), new Vector3(hx + endProfile[0], -hy, hz), Vector3.down, edgeTone);
            var last = steps - 1;
            Quad(v, n, uv, c, t, new Vector3(-hx - startProfile[last], hy, -hz), new Vector3(-hx - startProfile[last], hy, hz),
                new Vector3(hx + endProfile[last], hy, hz), new Vector3(hx + endProfile[last], hy, -hz), Vector3.up, edgeTone);

            // End faces follow the profile, lighter where the wood is freshly torn.
            for (var i = 0; i < steps - 1; i++)
            {
                var y0 = -hy + size.y * i / (steps - 1);
                var y1 = -hy + size.y * (i + 1) / (steps - 1);
                var torn = new Color(Mathf.Min(1f, wood.r * 1.35f), Mathf.Min(1f, wood.g * 1.35f), Mathf.Min(1f, wood.b * 1.3f), 1f);
                var startTone = jagStart > 0f ? torn : edgeTone * 0.85f;
                var endTone = jagEnd > 0f ? torn : edgeTone * 0.85f;
                startTone.a = endTone.a = 1f;
                var s0 = -hx - startProfile[i];
                var s1 = -hx - startProfile[i + 1];
                Quad(v, n, uv, c, t, new Vector3(s0, y0, hz), new Vector3(s1, y1, hz), new Vector3(s1, y1, -hz), new Vector3(s0, y0, -hz),
                    Vector3.Cross(new Vector3(s1 - s0, y1 - y0, 0f), Vector3.forward).normalized * -1f, startTone);
                var e0 = hx + endProfile[i];
                var e1 = hx + endProfile[i + 1];
                Quad(v, n, uv, c, t, new Vector3(e0, y0, -hz), new Vector3(e1, y1, -hz), new Vector3(e1, y1, hz), new Vector3(e0, y0, hz),
                    Vector3.Cross(new Vector3(e1 - e0, y1 - y0, 0f), Vector3.forward).normalized, endTone);
            }

            // Nail heads, two near each kept end.
            if (nailStart)
                AddNails(v, n, uv, c, t, -hx + nailInset, hy, hz, nail, rnd);
            if (nailEnd)
                AddNails(v, n, uv, c, t, hx - nailInset, hy, hz, nail, rnd);

            if (mesh == null)
                mesh = new Mesh { name = "Plank" };
            mesh.Clear();
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>How far each point across the end sticks out: zero for a saw cut, ragged spikes when torn.</summary>
        static float[] EndProfile(System.Random rnd, float jag, float hy)
        {
            const int steps = 7;
            var profile = new float[steps];
            if (jag <= 0f)
                return profile;
            for (var i = 0; i < steps; i++)
            {
                var spike = i % 2 == 0 ? (float)rnd.NextDouble() * 0.12f : 0.02f + (float)rnd.NextDouble() * 0.03f;
                profile[i] = spike * jag;
            }
            return profile;
        }

        static void AddNails(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t,
            float x, float hy, float hz, Color nail, System.Random rnd)
        {
            for (var k = -1; k <= 1; k += 2)
            {
                var centre = new Vector3(x + ((float)rnd.NextDouble() - 0.5f) * 0.02f, k * hy * 0.45f, -hz - 0.002f);
                const float r = 0.008f;
                // A small square cap, slightly bent, on the front face.
                Quad(v, n, uv, c, t,
                    centre + new Vector3(-r, -r, 0.001f), centre + new Vector3(-r, r, 0f),
                    centre + new Vector3(r, r, -0.001f), centre + new Vector3(r, -r, 0f), Vector3.back, nail);
            }
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color> c, List<int> t,
            Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 normal, Color color)
        {
            var start = v.Count;
            v.Add(a); v.Add(b); v.Add(d); v.Add(e);
            for (var i = 0; i < 4; i++)
            {
                n.Add(normal);
                c.Add(color);
            }
            // Grain runs along the plank: stretch U along X.
            uv.Add(new Vector2(a.x * 1.2f, (a.y + a.z) * 4f));
            uv.Add(new Vector2(b.x * 1.2f, (b.y + b.z) * 4f));
            uv.Add(new Vector2(d.x * 1.2f, (d.y + d.z) * 4f));
            uv.Add(new Vector2(e.x * 1.2f, (e.y + e.z) * 4f));
            t.Add(start); t.Add(start + 1); t.Add(start + 2);
            t.Add(start); t.Add(start + 2); t.Add(start + 3);
        }
    }

    /// <summary>
    /// A snapped plank half hanging from its nail. After a while the nail may pull out and the half drops.
    /// </summary>
    public class SnappedPlank : MonoBehaviour
    {
        float m_DropAt = -1f;
        bool m_Ticked;

        /// <summary>Drop after <paramref name="seconds"/>, or never when negative.</summary>
        public void Begin(float seconds)
        {
            m_DropAt = seconds < 0f ? -1f : Time.time + seconds;
        }

        void Update()
        {
            if (m_DropAt < 0f || Time.time < m_DropAt)
                return;
            m_DropAt = -1f;
            var hinge = GetComponent<HingeJoint>();
            if (hinge != null)
                Destroy(hinge);
            ImpactEffects.DebrisTick(transform.position, 0.4f, Surface.Wood);
        }

        void OnCollisionEnter(Collision collision)
        {
            if (m_Ticked && collision.relativeVelocity.magnitude < 1f)
                return;
            m_Ticked = true;
            ImpactEffects.DebrisTick(collision.GetContact(0).point, Mathf.InverseLerp(0.5f, 4f, collision.relativeVelocity.magnitude), Surface.Wood);
        }
    }
}
