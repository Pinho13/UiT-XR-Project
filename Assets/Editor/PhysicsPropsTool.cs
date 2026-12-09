using System.Collections.Generic;
using System.Text.RegularExpressions;
using UiTEscapeRoom.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Turns loose props (chairs, bins, the trash bag, the wet floor sign, a box) into physics objects the player
    /// can bump and pick up, and sets up the player's body pusher.
    /// </summary>
    /// <remarks>
    /// Props go on the "Props" layer. The player's character controller ignores them (see
    /// <see cref="PlayerBodyPusher"/>), so they never block walking: a capsule on the "Player Body" layer
    /// shoves them instead. Lightmaps are kept (only batching and
    /// occlusion flags are removed), so no rebake is needed.
    /// </remarks>
    public static class PhysicsPropsTool
    {
        const string k_PropsLayer = "Props";
        const string k_BodyLayer = "Player Body";

        // Base name → mass in kg.
        static readonly Dictionary<string, float> k_Props = new Dictionary<string, float>
        {
            { "Chair", 5f },
            { "Chair_Teacher", 6f },
            { "Meeting_Chair", 4f },
            { "Lounge_Chair", 5f },
            { "SchoolChair", 4f },
            { "Bin", 1.5f },
            { "Recycling_Bin", 2.5f },
            { "TrashBag", 2f },
            { "WetFloorSign", 1.2f },
            { "Cardboard_Boxes_B", 3f },
        };

        [MenuItem("UiT/Build Physics Props")]
        public static void Build()
        {
            var props = EnsureLayer(k_PropsLayer, 9);
            var body = EnsureLayer(k_BodyLayer, 10);
            for (var i = 0; i < 32; i++)
                Physics.IgnoreLayerCollision(body, i, i != props);

            var made = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var baseName = Regex.Replace(t.name, @"[_ ]?\(?\d+\)?$", "");
                if (!k_Props.TryGetValue(baseName, out var mass))
                    continue;
                if (t.parent != null && k_Props.ContainsKey(Regex.Replace(t.parent.name, @"[_ ]?\(?\d+\)?$", "")))
                    continue;
                MakeProp(t.gameObject, mass, props);
                made++;
            }

            SetUpPlayer(props, body);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"Physics props: {made} set up.");
        }

        static void MakeProp(GameObject go, float mass, int layer)
        {
            Undo.RegisterFullObjectHierarchyUndo(go, "Physics prop");

            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                t.gameObject.layer = layer;
                var flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                flags &= ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic |
                           StaticEditorFlags.OccludeeStatic | StaticEditorFlags.NavigationStatic |
                           StaticEditorFlags.OffMeshLinkGeneration);
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags);
            }

            FitChairColliders(go.transform);
            if (go.GetComponentsInChildren<Collider>(true).Length == 0)
                go.AddComponent<BoxCollider>();

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null)
                rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.linearDamping = 1.2f;
            rb.angularDamping = 1.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.maxDepenetrationVelocity = 1.5f;

            // Weight low down, near the legs, so props slide and swing when bumped instead of toppling.
            var extent = PropBounds(go.transform);
            rb.centerOfMass = new Vector3(extent.center.x, extent.min.y + extent.size.y * 0.15f, extent.center.z);

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null)
                grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.useDynamicAttach = true;
            grab.matchAttachPosition = true;
            grab.matchAttachRotation = true;
            grab.throwOnDetach = true;
            grab.throwVelocityScale = 0.8f;
            grab.throwAngularVelocityScale = 0.5f;
            grab.attachEaseInTime = 0.2f;
            grab.smoothPosition = true;
            grab.smoothRotation = true;
            grab.selectMode = InteractableSelectMode.Multiple;
            grab.farAttachMode = UnityEngine.XR.Interaction.Toolkit.Attachment.InteractableFarAttachMode.Far;
            grab.colliders.Clear();
            grab.colliders.AddRange(go.GetComponentsInChildren<Collider>(true));
            EditorUtility.SetDirty(grab);
        }

        /// <summary>
        /// The generated chairs had one tall box covering the space above the seat. Replace it with a seat,
        /// a backrest and a base box, so things can sit on and pass over them.
        /// </summary>
        static void FitChairColliders(Transform chair)
        {
            var seat = chair.Find("Seat");
            if (seat == null)
                return;

            foreach (var col in chair.GetComponents<Collider>())
                Object.DestroyImmediate(col);
            if (seat.GetComponent<Collider>() == null)
                seat.gameObject.AddComponent<BoxCollider>();

            var back = chair.Find("Back");
            if (back != null && back.GetComponent<Collider>() == null)
                back.gameObject.AddComponent<BoxCollider>();

            // Base: everything below the seat, as one box on the root.
            var seatBottom = chair.InverseTransformPoint(seat.GetComponent<Renderer>().bounds.min).y;
            var bounds = new Bounds();
            var any = false;
            foreach (var r in chair.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform == seat || r.transform == back || r.name == "BackBar")
                    continue;
                foreach (var corner in Corners(r.bounds))
                {
                    var local = chair.InverseTransformPoint(corner);
                    if (!any) { bounds = new Bounds(local, Vector3.zero); any = true; }
                    else bounds.Encapsulate(local);
                }
            }
            if (!any)
                return;
            bounds.max = new Vector3(bounds.max.x, Mathf.Max(bounds.min.y + 0.02f, seatBottom), bounds.max.z);
            var box = chair.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        /// <summary>Bounds of all the prop's renderers, in its local space.</summary>
        static Bounds PropBounds(Transform root)
        {
            var bounds = new Bounds();
            var any = false;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var corner in Corners(r.bounds))
                {
                    var local = root.InverseTransformPoint(corner);
                    if (!any) { bounds = new Bounds(local, Vector3.zero); any = true; }
                    else bounds.Encapsulate(local);
                }
            }
            return bounds;
        }

        static IEnumerable<Vector3> Corners(Bounds b)
        {
            for (var i = 0; i < 8; i++)
                yield return new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
        }

        static void SetUpPlayer(int props, int body)
        {
            var controller = Object.FindFirstObjectByType<CharacterController>();
            if (controller == null)
            {
                Debug.LogWarning("Physics props: no player CharacterController found.");
                return;
            }

            // The body pusher makes the player ignore each prop at runtime; no layer exclusion on the controller itself.
            Undo.RecordObject(controller, "Physics props");
            controller.excludeLayers &= ~(1 << props);

            // Don't count props as ground: no standing on chairs.
            foreach (var mb in controller.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb.GetType().Name != "GravityProvider")
                    continue;
                var so = new SerializedObject(mb);
                var mask = so.FindProperty("m_SphereCastLayerMask");
                if (mask != null)
                {
                    mask.intValue &= ~((1 << props) | (1 << body));
                    so.ApplyModifiedProperties();
                }
            }

            var pusher = controller.GetComponentInChildren<PlayerBodyPusher>(true);
            if (pusher == null)
            {
                var go = new GameObject("Body Pusher");
                Undo.RegisterCreatedObjectUndo(go, "Physics props");
                go.transform.SetParent(controller.transform, false);
                go.AddComponent<Rigidbody>().isKinematic = true;
                go.AddComponent<CapsuleCollider>();
                pusher = go.AddComponent<PlayerBodyPusher>();
                var so = new SerializedObject(pusher);
                so.FindProperty("m_Body").objectReferenceValue = controller;
                so.ApplyModifiedProperties();
            }
            pusher.gameObject.layer = body;
        }

        static int EnsureLayer(string name, int preferred)
        {
            var existing = LayerMask.NameToLayer(name);
            if (existing >= 0)
                return existing;

            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            var index = preferred;
            if (!string.IsNullOrEmpty(layers.GetArrayElementAtIndex(index).stringValue))
            {
                for (index = 8; index < 32; index++)
                    if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(index).stringValue))
                        break;
            }
            layers.GetArrayElementAtIndex(index).stringValue = name;
            tagManager.ApplyModifiedProperties();
            return index;
        }
    }
}
