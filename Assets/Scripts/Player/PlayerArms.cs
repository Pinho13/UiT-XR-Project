using UnityEngine;
using UnityEngine.Rendering;

namespace UiTEscapeRoom.Player
{
    /// <summary>
    /// Draws a pair of sleeved arms from estimated shoulders to the hand models' wrists.
    /// </summary>
    /// <remarks>
    /// There is no body tracking, so the shoulders are placed below and behind the head, turned with a body
    /// that follows the head's yaw lazily. Each arm is a two-bone chain: the elbow is solved from the shoulder
    /// and wrist, bent toward where the forearm would be if it continued straight out of the hand, so the
    /// sleeve meets the wrist cleanly. If a hand reaches further than the arm, the arm stretches rather than
    /// coming apart. The arms are built at runtime from simple tapered tubes in the low-poly style.
    /// </remarks>
    [DefaultExecutionOrder(100)] // After HandPoseDriver has placed the hands.
    public class PlayerArms : MonoBehaviour
    {
        [System.Serializable]
        public class Side
        {
            [Tooltip("The hand model of this side.")]
            public HandPoseDriver hand;

            [Tooltip("Wrist bone of the hand model (J_Left / J_Right).")]
            public Transform wrist;

            [Tooltip("A bone the hand points toward from the wrist, e.g. the middle finger's first joint.")]
            public Transform knuckle;

            [HideInInspector] public Transform upperArm;
            [HideInInspector] public Transform forearm;
            [HideInInspector] public Transform shoulderBall;
            [HideInInspector] public Transform elbowBall;
            [HideInInspector] public Transform cuff;
            [HideInInspector] public Transform wristBall;
        }

        [SerializeField, Tooltip("The player's head (the main camera).")]
        Transform m_Head;

        [SerializeField]
        Side m_Left = new Side();

        [SerializeField]
        Side m_Right = new Side();

        [SerializeField, Tooltip("Sleeve material.")]
        Material m_Material;

        [Header("Body")]
        [SerializeField, Tooltip("Shoulder height below the eyes, in metres.")]
        float m_ShoulderDrop = 0.24f;

        [SerializeField, Tooltip("Half the distance between the shoulders, in metres.")]
        float m_ShoulderHalfWidth = 0.18f;

        [SerializeField, Tooltip("How far the shoulders sit behind the eyes, in metres.")]
        float m_ShoulderBack = 0.09f;

        [SerializeField, Tooltip("How quickly the body turns to face where the head looks.")]
        float m_BodyTurnSpeed = 4f;

        [Header("Arm")]
        [SerializeField]
        float m_UpperArmLength = 0.3f;

        [SerializeField]
        float m_ForearmLength = 0.27f;

        [SerializeField, Tooltip("Sleeve radius at the shoulder, elbow and wrist.")]
        Vector3 m_Radii = new Vector3(0.05f, 0.042f, 0.036f);

        [SerializeField, Tooltip("How far the sleeve reaches past the wrist bone into the hand, hiding the seam.")]
        float m_CuffOverlap = 0.012f;

        [SerializeField, Tooltip("Length of the cuff that stays in line with the hand, behind the wrist bone.")]
        float m_CuffLength = 0.07f;

        [SerializeField, Range(0f, 1f), Tooltip("How much the elbow follows the hand's direction (vs. simply hanging down).")]
        float m_FollowHand = 0.7f;

        const int k_Sides = 12;
        Vector3 m_BodyForward;
        bool m_Built;

        void Awake()
        {
            if (m_Head == null && Camera.main != null)
                m_Head = Camera.main.transform;
        }

        void OnEnable()
        {
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDisable()
        {
            Application.onBeforeRender -= OnBeforeRender;
        }

        void LateUpdate()
        {
            Solve(Time.deltaTime);
        }

        void OnBeforeRender()
        {
            // The controllers update once more right before rendering; follow them so the wrists never separate.
            Solve(0f);
        }

        /// <summary>
        /// Builds the arm meshes if needed and places them for the current head and hand poses.
        /// </summary>
        public void Solve(float deltaTime)
        {
            if (m_Head == null)
                return;
            if (!m_Built)
                Build();

            var up = Vector3.up;
            var headForward = Vector3.ProjectOnPlane(m_Head.forward, up);
            if (headForward.sqrMagnitude < 1e-4f)
                headForward = Vector3.ProjectOnPlane(-m_Head.up, up); // Looking straight up or down.
            headForward.Normalize();

            if (m_BodyForward.sqrMagnitude < 0.5f)
                m_BodyForward = headForward;
            else if (deltaTime > 0f)
                m_BodyForward = Vector3.Slerp(m_BodyForward, headForward, 1f - Mathf.Exp(-m_BodyTurnSpeed * deltaTime)).normalized;

            var bodyRight = Vector3.Cross(up, m_BodyForward);
            var neck = m_Head.position - up * m_ShoulderDrop - m_BodyForward * m_ShoulderBack;

            SolveSide(m_Left, neck - bodyRight * m_ShoulderHalfWidth, -bodyRight);
            SolveSide(m_Right, neck + bodyRight * m_ShoulderHalfWidth, bodyRight);
        }

        void SolveSide(Side side, Vector3 shoulder, Vector3 outward)
        {
            if (side.wrist == null || side.upperArm == null)
                return;

            var visible = side.hand == null || side.hand.isActiveAndEnabled;
            var root = side.upperArm.parent.gameObject;
            if (root.activeSelf != visible)
                root.SetActive(visible);
            if (!visible)
                return;

            // The cuff carries straight on out of the back of the hand, so the wrist always disappears into it;
            // the forearm bends to meet the cuff.
            var handForward = side.knuckle != null ? (side.knuckle.position - side.wrist.position).normalized : side.wrist.forward;
            var cuffEnd = side.wrist.position + handForward * m_CuffOverlap;
            var wrist = side.wrist.position - handForward * m_CuffLength;
            PlaceSegment(side.cuff, wrist, cuffEnd);
            side.wristBall.position = wrist;

            var a = m_UpperArmLength;
            var b = Mathf.Max(m_ForearmLength - m_CuffLength, 0.05f);
            var toWrist = wrist - shoulder;
            var d = toWrist.magnitude;
            var dir = d > 1e-4f ? toWrist / d : Vector3.down;

            // Bend toward the forearm the hand implies, mixed with a relaxed elbow that hangs down and out.
            var handElbow = wrist - handForward * b;
            var relaxed = shoulder + (Vector3.down * 0.8f + outward * 0.35f - m_BodyForward * 0.15f) * a;
            var pole = Vector3.Lerp(relaxed, handElbow, m_FollowHand) - shoulder;
            pole -= dir * Vector3.Dot(pole, dir);
            if (pole.sqrMagnitude < 1e-6f)
                pole = Vector3.ProjectOnPlane(Vector3.down, dir);
            pole.Normalize();

            Vector3 elbow;
            if (d >= a + b)
            {
                // Out of reach: straighten and stretch both bones so the arm still meets the hand.
                elbow = shoulder + dir * (d * a / (a + b));
            }
            else
            {
                d = Mathf.Max(d, Mathf.Abs(a - b) + 0.01f);
                var x = (a * a - b * b + d * d) / (2f * d);
                var h = Mathf.Sqrt(Mathf.Max(a * a - x * x, 0f));
                elbow = shoulder + dir * x + pole * h;
            }

            PlaceSegment(side.upperArm, shoulder, elbow);
            PlaceSegment(side.forearm, elbow, wrist);
            side.shoulderBall.position = shoulder;
            side.elbowBall.position = elbow;
        }

        static void PlaceSegment(Transform segment, Vector3 from, Vector3 to)
        {
            var delta = to - from;
            var length = delta.magnitude;
            if (length < 1e-4f)
                return;
            segment.position = from;
            segment.rotation = Quaternion.LookRotation(delta / length, Mathf.Abs(Vector3.Dot(delta / length, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up);
            segment.localScale = new Vector3(1f, 1f, length);
        }

        void Build()
        {
            m_Built = true;
            var upper = BuildTube("Upper Arm", new[] { 0f, 0.2f, 0.75f, 1f }, new[] { m_Radii.x, m_Radii.x * 1.03f, m_Radii.y * 1.02f, m_Radii.y });
            // The forearm swells a little below the elbow; the cuff is slightly wider and rolled at the end.
            var fore = BuildTube("Forearm", new[] { 0f, 0.25f, 1f }, new[] { m_Radii.y, m_Radii.y * 1.05f, m_Radii.z });
            var cuff = BuildTube("Cuff", new[] { 0f, 0.7f, 0.82f, 0.96f, 1f },
                new[] { m_Radii.z, m_Radii.z * 1.04f, m_Radii.z * 1.14f, m_Radii.z * 1.14f, m_Radii.z * 1.06f });
            var ball = BuildBall("Joint");

            BuildSide(m_Left, "Left", upper, fore, cuff, ball);
            BuildSide(m_Right, "Right", upper, fore, cuff, ball);
        }

        void BuildSide(Side side, string name, Mesh upper, Mesh fore, Mesh cuff, Mesh ball)
        {
            var root = new GameObject($"{name} Arm").transform;
            root.SetParent(transform, false);
            if (!Application.isPlaying)
                root.gameObject.hideFlags = HideFlags.DontSave;
            side.upperArm = CreatePart("Upper Arm", root, upper, Vector3.one);
            side.forearm = CreatePart("Forearm", root, fore, Vector3.one);
            side.shoulderBall = CreatePart("Shoulder", root, ball, Vector3.one * m_Radii.x * 2.1f);
            side.elbowBall = CreatePart("Elbow", root, ball, Vector3.one * m_Radii.y * 2.05f);
            side.cuff = CreatePart("Cuff", root, cuff, Vector3.one);
            side.wristBall = CreatePart("Wrist", root, ball, Vector3.one * m_Radii.z * 2.02f);
        }

        Transform CreatePart(string name, Transform parent, Mesh mesh, Vector3 scale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = m_Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off; // Would only cut holes in the flashlight beam.
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            return go.transform;
        }

        /// <summary>
        /// A tube along +Z from 0 to 1 with the given radius at each station; stretched along Z at runtime.
        /// </summary>
        static Mesh BuildTube(string name, float[] stations, float[] radii)
        {
            var rings = stations.Length;
            var vertices = new Vector3[rings * (k_Sides + 1)];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            for (var r = 0; r < rings; r++)
            {
                // Slope of the radius, so tapered sections still shade smoothly.
                var prev = Mathf.Max(r - 1, 0);
                var next = Mathf.Min(r + 1, rings - 1);
                var slope = (radii[next] - radii[prev]) / Mathf.Max(stations[next] - stations[prev], 1e-4f) * 0.3f;
                for (var s = 0; s <= k_Sides; s++)
                {
                    var angle = s * Mathf.PI * 2f / k_Sides;
                    var radial = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    var i = r * (k_Sides + 1) + s;
                    vertices[i] = radial * radii[r] + Vector3.forward * stations[r];
                    normals[i] = (radial - Vector3.forward * slope).normalized;
                    uvs[i] = new Vector2(s / (float)k_Sides, stations[r]);
                }
            }

            var triangles = new int[(rings - 1) * k_Sides * 6];
            var t = 0;
            for (var r = 0; r < rings - 1; r++)
            for (var s = 0; s < k_Sides; s++)
            {
                var a = r * (k_Sides + 1) + s;
                var b = a + k_Sides + 1;
                triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
                triangles[t++] = a + 1; triangles[t++] = b + 1; triangles[t++] = b;
            }

            var mesh = new Mesh { name = name, vertices = vertices, normals = normals, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.bounds = new Bounds(new Vector3(0f, 0f, 0.5f), new Vector3(0.2f, 0.2f, 1.2f)); // Covers the stretched tube.
            return mesh;
        }

        /// <summary>A unit-diameter low-poly sphere.</summary>
        static Mesh BuildBall(string name)
        {
            const int rings = 8;
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (var r = 0; r <= rings; r++)
            {
                var phi = Mathf.PI * r / rings;
                for (var s = 0; s <= k_Sides; s++)
                {
                    var theta = s * Mathf.PI * 2f / k_Sides;
                    vertices.Add(new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta)) * 0.5f);
                }
            }
            for (var r = 0; r < rings; r++)
            for (var s = 0; s < k_Sides; s++)
            {
                var a = r * (k_Sides + 1) + s;
                var b = a + k_Sides + 1;
                triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        /// <summary>Removes the built arms (used after editor previews).</summary>
        public void Clear()
        {
            foreach (var side in new[] { m_Left, m_Right })
            {
                if (side.upperArm != null)
                {
                    var root = side.upperArm.parent.gameObject;
                    if (Application.isPlaying) Destroy(root); else DestroyImmediate(root);
                }
                side.upperArm = side.forearm = side.shoulderBall = side.elbowBall = side.cuff = side.wristBall = null;
            }
            m_Built = false;
        }
    }
}
