using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// An object the <see cref="Hammer"/> can smash. When it breaks it is replaced by box-shaped fragments
    /// that fall with physics and can each be grabbed and thrown.
    /// Works best on box-shaped objects (planks, glass panes, crates, wall panels).
    /// </summary>
    public class Breakable : MonoBehaviour, IHammerTarget
    {
        [SerializeField, Tooltip("Strong hammer hits needed before it breaks.")]
        int m_HitsToBreak = 1;

        [SerializeField, Tooltip("Approximate fragment size in meters.")]
        float m_FragmentSize = 0.25f;

        [SerializeField, Tooltip("Maximum fragments along one axis.")]
        int m_MaxFragmentsPerAxis = 5;

        [SerializeField, Tooltip("Total mass shared by all fragments, in kg.")]
        float m_TotalMass = 4f;

        [SerializeField, Tooltip("Speed (m/s) at which fragments are pushed away from the hit point.")]
        float m_ExplosionForce = 2.5f;

        [SerializeField, Tooltip("How much of the hammer's velocity is passed on to the fragments.")]
        float m_ImpactTransfer = 0.3f;

        [SerializeField, Tooltip("Material for the fragments. Uses the object's own material if empty.")]
        Material m_FragmentMaterial;

        [SerializeField, Tooltip("Played at the hit point when it breaks (3D sound).")]
        AudioClip m_BreakClip;

        [SerializeField, Tooltip("Played on a strong hit that does not break it yet.")]
        AudioClip m_CrackClip;

        int m_Hits;

        public bool isBroken { get; private set; }

        public void OnHammerHit(HammerHit hit)
        {
            if (isBroken)
                return;
            if (hit.strong)
            {
                Hit(hit.point, hit.velocity);
                Effects.CameraShake.Add(isBroken ? 0.3f : 0.15f);
            }
            else
            {
                Effects.ImpactEffects.Hit(Effects.Surface.Hard, hit.point, hit.normal, hit.strength * 0.6f);
            }
        }

        /// <summary>
        /// Registers a strong hammer hit: breaks the object once enough hits have landed.
        /// </summary>
        public void Hit(Vector3 hitPoint, Vector3 hitVelocity)
        {
            if (isBroken)
                return;

            m_Hits++;
            if (m_Hits >= m_HitsToBreak)
            {
                Break(hitPoint, hitVelocity);
            }
            else
            {
                if (m_CrackClip != null)
                    AudioSource.PlayClipAtPoint(m_CrackClip, hitPoint);
            }
        }

        /// <summary>
        /// Replaces the object with grabbable fragments.
        /// </summary>
        public void Break(Vector3 hitPoint, Vector3 hitVelocity)
        {
            if (isBroken)
                return;

            isBroken = true;

            var meshFilter = GetComponent<MeshFilter>();
            var localBounds = meshFilter != null && meshFilter.sharedMesh != null
                ? meshFilter.sharedMesh.bounds
                : new Bounds(Vector3.zero, Vector3.one);

            var scale = transform.lossyScale;
            var worldSize = Vector3.Scale(localBounds.size, new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
            var counts = new Vector3Int(Divisions(worldSize.x), Divisions(worldSize.y), Divisions(worldSize.z));
            var cellLocal = new Vector3(localBounds.size.x / counts.x, localBounds.size.y / counts.y, localBounds.size.z / counts.z);
            var cellWorld = new Vector3(worldSize.x / counts.x, worldSize.y / counts.y, worldSize.z / counts.z);
            var fragmentMass = m_TotalMass / (counts.x * counts.y * counts.z);

            var material = m_FragmentMaterial;
            if (material == null && TryGetComponent<Renderer>(out var ownRenderer))
                material = ownRenderer.sharedMaterial;

            // Stop the original from colliding with its own fragments.
            foreach (var ownCollider in GetComponentsInChildren<Collider>())
                ownCollider.enabled = false;

            var container = new GameObject(name + "_Fragments").transform;
            container.SetParent(transform.parent, false);

            for (var x = 0; x < counts.x; x++)
            for (var y = 0; y < counts.y; y++)
            for (var z = 0; z < counts.z; z++)
            {
                var localCenter = localBounds.min + Vector3.Scale(new Vector3(x + 0.5f, y + 0.5f, z + 0.5f), cellLocal);
                CreateFragment(container, transform.TransformPoint(localCenter), cellWorld, material, fragmentMass, hitPoint, hitVelocity);
            }

            if (m_BreakClip != null)
                AudioSource.PlayClipAtPoint(m_BreakClip, hitPoint);

            Game.GameManager.TryAddScore(25, "Smashed!");
            gameObject.SetActive(false);
        }

        int Divisions(float size)
        {
            return Mathf.Clamp(Mathf.CeilToInt(size / Mathf.Max(0.01f, m_FragmentSize)), 1, Mathf.Max(1, m_MaxFragmentsPerAxis));
        }

        void CreateFragment(Transform parent, Vector3 position, Vector3 size, Material material, float mass, Vector3 hitPoint, Vector3 hitVelocity)
        {
            var fragment = GameObject.CreatePrimitive(PrimitiveType.Cube);
            fragment.name = "Fragment";
            fragment.layer = gameObject.layer;
            fragment.transform.SetParent(parent, true);
            fragment.transform.SetPositionAndRotation(position, transform.rotation * Quaternion.Euler(Random.insideUnitSphere * 8f));
            fragment.transform.localScale = size * Random.Range(0.8f, 0.95f);

            if (material != null)
                fragment.GetComponent<Renderer>().sharedMaterial = material;

            var body = fragment.AddComponent<Rigidbody>();
            body.mass = Mathf.Max(0.05f, mass);
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            // Fragments can be picked up and thrown like any other grabbable.
            var grab = fragment.AddComponent<XRGrabInteractable>();
            grab.useDynamicAttach = true;

            body.AddExplosionForce(m_ExplosionForce, hitPoint, 1.5f, 0.1f, ForceMode.VelocityChange);
            body.AddForce(hitVelocity * m_ImpactTransfer, ForceMode.VelocityChange);
        }
    }
}
