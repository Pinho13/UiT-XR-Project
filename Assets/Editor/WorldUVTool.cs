using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Prepares the primitive-built level geometry for lightmapping.
    ///
    /// Generate World UVs: every static-candidate primitive Cube gets a mesh whose UV0 is a box projection in
    /// metres (1 UV unit = 1 m on every face, from the object's lossyScale), plus a lightmap UV2 unwrapped at the
    /// object's real proportions. Built-in Cylinders and Spheres keep their UV0 but also get a proper UV2.
    /// Meshes are shared per rounded scale and saved under Assets/Meshes/Generated/&lt;SceneName&gt;/.
    ///
    /// Apply Static Flags: marks immovable architecture and furniture as static (Contribute GI, occlusion,
    /// batching, reflection probe). Small props receive GI from light probes instead of lightmaps.
    ///
    /// Skipped everywhere: prefab instances, TextMeshPro and UI, grabbable or physics objects, and anything a
    /// project script references by Transform, GameObject or Renderer (door hinges, jumpscare props, covers ...).
    /// </summary>
    public static class WorldUVTool
    {
        const string k_Root = "Assets/Meshes/Generated";
        const float k_ScaleRounding = 100f; // round scales to 1 cm so similar objects share one mesh
        const float k_SmallPropSize = 0.5f; // objects smaller than this (largest side, m) use light probes for GI

        [MenuItem("Tools/Visuals/Generate World UVs")]
        public static void GenerateWorldUVsMenu()
        {
            var scene = SceneManager.GetActiveScene();
            var count = GenerateWorldUVs(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[WorldUVTool] Generated world UVs for {count} renderers in {scene.name}.");
        }

        [MenuItem("Tools/Visuals/Apply Static Flags")]
        public static void ApplyStaticFlagsMenu()
        {
            var scene = SceneManager.GetActiveScene();
            var count = ApplyStaticFlags(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[WorldUVTool] Marked {count} objects static in {scene.name}.");
        }

        [MenuItem("Tools/Visuals/Prepare Scene For Bake (UVs + Static)")]
        public static void PrepareMenu()
        {
            GenerateWorldUVsMenu();
            ApplyStaticFlagsMenu();
        }

        // ------------------------------------------------------------------ eligibility

        /// <summary>Returns every renderer in the scene that is safe to treat as immovable scenery.</summary>
        public static List<MeshRenderer> CollectSceneryRenderers(Scene scene)
        {
            var driven = CollectDrivenObjects(scene);
            var result = new List<MeshRenderer>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (IsScenery(mr, driven))
                        result.Add(mr);
                }
            }
            return result;
        }

        /// <summary>Objects that project scripts reference by Transform, GameObject or Renderer: they move or toggle.</summary>
        static HashSet<Transform> CollectDrivenObjects(Scene scene)
        {
            var driven = new HashSet<Transform>();
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || !IsProjectScript(mb.GetType()))
                        continue;
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference || it.name == "m_Script" ||
                            it.name == "m_GameObject")
                            continue;
                        var obj = it.objectReferenceValue;
                        if (obj is GameObject go) driven.Add(go.transform);
                        else if (obj is Transform t) driven.Add(t);
                        else if (obj is Renderer r) driven.Add(r.transform);
                    }
                }
            }
            return driven;
        }

        static bool IsProjectScript(Type type)
        {
            var asm = type.Assembly.GetName().Name;
            return asm == "Assembly-CSharp" || asm == "Assembly-CSharp-firstpass";
        }

        static bool IsScenery(MeshRenderer mr, HashSet<Transform> driven)
        {
            var go = mr.gameObject;
            if (PrefabUtility.IsPartOfPrefabInstance(go))
                return false;
            var mf = mr.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                return false;

            for (var t = go.transform; t != null; t = t.parent)
            {
                if (driven.Contains(t))
                    return false;
                if (t.GetComponent<Rigidbody>() != null || t.GetComponent<Animator>() != null ||
                    t.GetComponent<Animation>() != null || t.GetComponent<Canvas>() != null)
                    return false;
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var type = c.GetType();
                    if (InheritsFrom(type, "TMP_Text"))
                        return false;
                    if (InheritsFrom(type, "XRBaseInteractable") && !InheritsFrom(type, "BaseTeleportationInteractable"))
                        return false;
                    // Project scripts on the object itself (or its parents) other than passive containers mean it may move.
                    if (c is MonoBehaviour && IsProjectScript(type) && !IsPassiveContainer(type.Name))
                        return false;
                }
            }
            return true;
        }

        // Scripts that sit on a parent but don't move the static parts under them (their moving parts are found
        // through their serialized references instead).
        static bool IsPassiveContainer(string typeName)
        {
            switch (typeName)
            {
                case "SwingDoor":
                case "JumpscareDoor":
                case "ExitGate":
                case "KeypadLock":
                case "EscapeZone":
                case "GameManager":
                    return true;
                default:
                    return false;
            }
        }

        static bool InheritsFrom(Type type, string baseName)
        {
            for (var t = type; t != null; t = t.BaseType)
                if (t.Name == baseName)
                    return true;
            return false;
        }

        // ------------------------------------------------------------------ UV generation

        public static int GenerateWorldUVs(Scene scene)
        {
            var folder = $"{k_Root}/{scene.name}";
            EnsureFolder(folder);

            var cache = new Dictionary<string, Mesh>();
            var used = new HashSet<string>();
            var count = 0;

            AssetDatabase.StartAssetEditing();
            try
            {
            foreach (var mr in CollectSceneryRenderers(scene))
            {
                var mf = mr.GetComponent<MeshFilter>();
                var kind = PrimitiveKind(mf.sharedMesh);
                if (kind == null)
                    continue;

                var s = mr.transform.lossyScale;
                var scale = new Vector3(Round(Mathf.Abs(s.x)), Round(Mathf.Abs(s.y)), Round(Mathf.Abs(s.z)));
                if (scale.x <= 0f || scale.y <= 0f || scale.z <= 0f)
                    continue;

                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var key = $"{kind}_{scale.x.ToString("0.00", inv)}x{scale.y.ToString("0.00", inv)}x{scale.z.ToString("0.00", inv)}";
                var path = $"{folder}/{key}.asset";
                used.Add(path);

                if (!cache.TryGetValue(key, out var mesh))
                {
                    mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (mesh == null)
                    {
                        mesh = BuildMesh(BuiltinMesh(kind), kind, scale);
                        mesh.name = key;
                        AssetDatabase.CreateAsset(mesh, path);
                    }
                    else if (mesh.bounds.size != BuiltinMesh(kind).bounds.size)
                    {
                        // Built from the wrong source mesh: rebuild in place so references and GUID stay.
                        var rebuilt = BuildMesh(BuiltinMesh(kind), kind, scale);
                        rebuilt.name = key;
                        EditorUtility.CopySerialized(rebuilt, mesh);
                        EditorUtility.SetDirty(mesh);
                        Object.DestroyImmediate(rebuilt);
                    }
                    cache[key] = mesh;
                }

                if (mf.sharedMesh != mesh)
                {
                    Undo.RecordObject(mf, "Generate World UVs");
                    mf.sharedMesh = mesh;
                }
                count++;
            }

            // Remove generated meshes this scene no longer uses.
            foreach (var guid in AssetDatabase.FindAssets("t:Mesh", new[] { folder }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (!used.Contains(p))
                    AssetDatabase.DeleteAsset(p);
            }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
            }

            AssetDatabase.SaveAssets();
            return count;
        }

        static float Round(float v) => Mathf.Round(v * k_ScaleRounding) / k_ScaleRounding;

        /// <summary>"Cube", "Cylinder" or "Sphere" for built-in primitives and for meshes this tool generated, else null.</summary>
        static string PrimitiveKind(Mesh mesh)
        {
            var path = AssetDatabase.GetAssetPath(mesh);
            string name = null;
            if (path == "Library/unity default resources")
                name = mesh.name;
            else if (path.StartsWith(k_Root + "/"))
                name = mesh.name.Split('_')[0];
            return name == "Cube" || name == "Cylinder" || name == "Sphere" ? name : null;
        }

        static readonly Dictionary<string, Mesh> s_Builtins = new Dictionary<string, Mesh>();

        static Mesh BuiltinMesh(string kind)
        {
            if (s_Builtins.TryGetValue(kind, out var m) && m != null)
                return m;
            // "Cylinder.fbx" and "Sphere.fbx" are legacy meshes twice the size of the real primitives:
            // GameObject.CreatePrimitive uses the "New-" ones.
            m = Resources.GetBuiltinResource<Mesh>(kind == "Cube" ? "Cube.fbx" : "New-" + kind + ".fbx");
            s_Builtins[kind] = m;
            return m;
        }

        /// <summary>
        /// Builds a unit-size mesh whose UV2 is unwrapped at the real (scaled) proportions and, for cubes,
        /// whose UV0 is a metric box projection.
        /// </summary>
        static Mesh BuildMesh(Mesh source, string kind, Vector3 scale)
        {
            // Unwrap a copy that has the object's real size so lightmap charts get correct proportions.
            var scaled = Object.Instantiate(source);
            var verts = scaled.vertices;
            for (var i = 0; i < verts.Length; i++)
                verts[i] = Vector3.Scale(verts[i], scale);
            scaled.vertices = verts;
            scaled.RecalculateBounds();

            var settings = new UnwrapParam();
            UnwrapParam.SetDefaults(out settings);
            settings.packMargin = 0.02f;
            Unwrapping.GenerateSecondaryUVSet(scaled, settings);

            // Bring the vertices back to unit size; the transform applies the scale.
            verts = scaled.vertices;
            for (var i = 0; i < verts.Length; i++)
                verts[i] = new Vector3(verts[i].x / scale.x, verts[i].y / scale.y, verts[i].z / scale.z);
            scaled.vertices = verts;

            if (kind == "Cube")
            {
                var normals = scaled.normals;
                var uv = new Vector2[verts.Length];
                for (var i = 0; i < verts.Length; i++)
                {
                    var p = Vector3.Scale(verts[i], scale); // metres, centred on the object
                    var n = normals[i];
                    var ax = Mathf.Abs(n.x);
                    var ay = Mathf.Abs(n.y);
                    var az = Mathf.Abs(n.z);
                    if (ax >= ay && ax >= az)
                        uv[i] = new Vector2(n.x > 0f ? -p.z : p.z, p.y);    // side faces: U horizontal, V up
                    else if (az >= ay)
                        uv[i] = new Vector2(n.z > 0f ? -p.x : p.x, p.y);
                    else
                        uv[i] = new Vector2(p.x, n.y > 0f ? p.z : -p.z);   // top / bottom
                }
                scaled.uv = uv;
                scaled.RecalculateTangents();
            }

            scaled.RecalculateBounds();
            scaled.UploadMeshData(false);
            return scaled;
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
                return;
            var parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        // ------------------------------------------------------------------ static flags

        public static int ApplyStaticFlags(Scene scene)
        {
            const StaticEditorFlags flags = StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic |
                                            StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic |
                                            StaticEditorFlags.ReflectionProbeStatic;
            var count = 0;
            foreach (var mr in CollectSceneryRenderers(scene))
            {
                var go = mr.gameObject;
                var mat = mr.sharedMaterial;

                // Transparent surfaces (glass) don't occlude and shouldn't block or receive baked light.
                var transparent = mat != null && mat.renderQueue >= 2450;
                var f = transparent ? StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic : flags;
                if (GameObjectUtility.GetStaticEditorFlags(go) != f)
                {
                    Undo.RecordObject(go, "Apply Static Flags");
                    GameObjectUtility.SetStaticEditorFlags(go, f);
                }

                if (!transparent)
                {
                    var size = mr.bounds.size;
                    var largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
                    var smallProp = largest < k_SmallPropSize || PrimitiveKind(mr.GetComponent<MeshFilter>().sharedMesh) == "Sphere";
                    var gi = smallProp ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
                    if (mr.receiveGI != gi)
                    {
                        Undo.RecordObject(mr, "Apply Static Flags");
                        mr.receiveGI = gi;
                    }
                }
                count++;
            }
            return count;
        }
    }
}
