using System.Collections.Generic;
using UnityEngine;

namespace UiTEscapeRoom.Effects
{
    /// <summary>
    /// A loose piece of rubble or wood: falls with physics, clacks when it lands, and freezes once it has
    /// settled so a floor full of debris costs nothing.
    /// </summary>
    /// <remarks>
    /// The player's body walks through debris (it only gets in the way of the hammer, the floor and other
    /// pieces). Only a limited number of pieces stay in the world; the oldest shrink away when it is full.
    /// </remarks>
    public class Debris : MonoBehaviour
    {
        const int k_MaxPieces = 170;
        const float k_SettleTime = 4f;

        static readonly LinkedList<Debris> s_Pieces = new LinkedList<Debris>();
        static readonly List<Collider> s_PlayerColliders = new List<Collider>();
        static MaterialPropertyBlock s_Block;
        static bool s_LookedForPlayer;

        Rigidbody m_Body;
        Surface m_Surface;
        float m_Born;
        float m_LastTick;
        float m_StillSince = -1f;
        LinkedListNode<Debris> m_Node;
        bool m_Shrinking;
        float m_ShrinkStart;
        Vector3 m_FullScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // Play mode can start without a domain reload: drop anything left from the last session.
            s_Pieces.Clear();
            s_PlayerColliders.Clear();
            s_LookedForPlayer = false;
        }

        /// <summary>
        /// Spawns a piece of debris.
        /// </summary>
        /// <param name="mesh">Shape, e.g. from <see cref="ChunkMeshes"/>.</param>
        /// <param name="material">Material; its _BaseColor is tinted per piece by <paramref name="color"/>.</param>
        /// <param name="size">World size of the piece (the mesh is about one unit across).</param>
        /// <param name="mass">Mass in kilograms.</param>
        public static Debris Spawn(Mesh mesh, Material material, Color color, Vector3 position, Quaternion rotation,
            Vector3 size, float mass, Vector3 velocity, Vector3 angularVelocity, Surface surface)
        {
            var go = new GameObject("Debris");
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size;

            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            s_Block ??= new MaterialPropertyBlock();
            s_Block.Clear();
            s_Block.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(s_Block);

            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            IgnorePlayer(collider);

            var body = go.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.02f, mass);
            body.linearDamping = 0.05f;
            body.angularDamping = 0.3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.maxDepenetrationVelocity = 2f;
            body.linearVelocity = velocity;
            body.angularVelocity = angularVelocity;

            var debris = go.AddComponent<Debris>();
            debris.m_Body = body;
            debris.m_Surface = surface;
            debris.m_Born = Time.time;
            debris.m_FullScale = size;
            debris.m_Node = s_Pieces.AddLast(debris);

            // Make room: the oldest pieces shrink away.
            var excess = s_Pieces.Count - k_MaxPieces;
            for (var node = s_Pieces.First; node != null && excess > 0; node = node.Next)
            {
                if (node.Value == null || node.Value.m_Shrinking)
                    continue;
                node.Value.StartShrinking();
                excess--;
            }
            return debris;
        }

        /// <summary>Lets the player's body pass through <paramref name="collider"/>.</summary>
        public static void IgnorePlayer(Collider collider)
        {
            if (!s_LookedForPlayer)
            {
                s_LookedForPlayer = true;
                foreach (var controller in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
                    s_PlayerColliders.Add(controller);
            }
            foreach (var player in s_PlayerColliders)
            {
                if (player != null)
                    Physics.IgnoreCollision(collider, player, true);
            }
        }

        void StartShrinking()
        {
            m_Shrinking = true;
            m_ShrinkStart = Time.time;
            if (m_Body != null)
                m_Body.isKinematic = true;
            foreach (var col in GetComponents<Collider>())
                col.enabled = false;
        }

        void Update()
        {
            if (m_Shrinking)
            {
                var t = (Time.time - m_ShrinkStart) / 0.6f;
                transform.localScale = m_FullScale * Mathf.Max(0f, 1f - t);
                if (t >= 1f)
                    Destroy(gameObject);
                return;
            }

            // Once still for a while, stop simulating: the piece becomes part of the floor.
            if (m_Body == null)
                return;
            if (m_Body.IsSleeping() || m_Body.linearVelocity.sqrMagnitude < 0.0004f)
            {
                if (m_StillSince < 0f)
                    m_StillSince = Time.time;
                else if (Time.time - m_StillSince > k_SettleTime && Time.time - m_Born > k_SettleTime)
                {
                    Destroy(m_Body);
                    m_Body = null;
                }
            }
            else
            {
                m_StillSince = -1f;
            }
        }

        void OnCollisionEnter(Collision collision)
        {
            var speed = collision.relativeVelocity.magnitude;
            if (speed < 0.8f || Time.time - m_LastTick < 0.12f)
                return;
            m_LastTick = Time.time;
            ImpactEffects.DebrisTick(collision.GetContact(0).point, Mathf.InverseLerp(0.8f, 5f, speed), m_Surface);
        }

        void OnDestroy()
        {
            if (m_Node != null && m_Node.List != null)
                s_Pieces.Remove(m_Node);
        }
    }
}
