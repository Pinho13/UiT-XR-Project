using System.Collections.Generic;
using System.IO;
using UiTEscapeRoom.Interactables;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Adds find hints (<see cref="Findable"/>) to the things the player has to look for: an outline that glows
    /// when the flashlight finds them and a quiet chime from them while the player is near.
    /// </summary>
    public static class FindHintsTool
    {
        const string k_MeshFolder = "Assets/Meshes/Outlines";
        const string k_MaterialPath = "Assets/Materials/Hints/M_FindOutline.mat";
        const string k_ChimePath = "Assets/Audio/Hints/FindChime.wav";

        static readonly string[] k_Targets =
        {
            "Assets/Prefabs/Interactables/HammerPiece_Head.prefab",
            "Assets/Prefabs/Interactables/HammerPiece_Handle.prefab",
            "Assets/Prefabs/Interactables/HammerPiece_Grip.prefab",
        };

        [MenuItem("UiT/Set Up Find Hints")]
        public static void SetUp()
        {
            var material = OutlineMaterial();
            var chime = AssetDatabase.LoadAssetAtPath<AudioClip>(k_ChimePath);
            foreach (var path in k_Targets)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                var outlines = AddOutlines(root.transform, material, Path.GetFileNameWithoutExtension(path));
                var findable = root.GetComponent<Findable>();
                if (findable == null)
                    findable = root.AddComponent<Findable>();
                var so = new SerializedObject(findable);
                SetOutlines(so, outlines);
                so.FindProperty("m_Chime").objectReferenceValue = chime;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("Find hints set up.");
        }

        /// <summary>Fills a Findable's outline list.</summary>
        public static void SetOutlines(SerializedObject findable, List<Renderer> outlines)
        {
            var list = findable.FindProperty("m_Outlines");
            list.arraySize = outlines.Count;
            for (var i = 0; i < outlines.Count; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = outlines[i];
        }

        /// <summary>
        /// Gives every mesh under <paramref name="root"/> an outline child (replacing any from before) and
        /// returns their renderers.
        /// </summary>
        public static List<Renderer> AddOutlines(Transform root, Material material, string name)
        {
            foreach (var old in root.GetComponentsInChildren<Transform>(true))
            {
                if (old != null && old.name == "Find Outline")
                    Object.DestroyImmediate(old.gameObject);
            }

            var outlines = new List<Renderer>();
            var index = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.GetComponent<TMPro.TMP_Text>() != null)
                    continue;
                var mesh = SmoothedCopy(filter.sharedMesh, $"{k_MeshFolder}/{name}_{index++}.asset");
                outlines.Add(MakeOutline(filter.transform, mesh, material));
            }
            return outlines;
        }

        /// <summary>An outline renderer as a child of <paramref name="parent"/>, using <paramref name="mesh"/>.</summary>
        public static Renderer MakeOutline(Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject("Find Outline", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return renderer;
        }

        public static Material OutlineMaterial()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(k_MaterialPath));
            var mat = AssetDatabase.LoadAssetAtPath<Material>(k_MaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("UiT/Find Outline"));
                AssetDatabase.CreateAsset(mat, k_MaterialPath);
            }
            mat.SetColor("_Color", new Color(1f, 0.72f, 0.32f, 0.9f));
            mat.SetFloat("_Width", 0.006f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// A copy of <paramref name="source"/> as one submesh with smoothed normals (vertices at the same place
        /// share one normal), so pushing it out along its normals leaves no gaps at hard edges. Saved at
        /// <paramref name="path"/>.
        /// </summary>
        public static Mesh SmoothedCopy(Mesh source, string path)
        {
            var vertices = source.vertices;
            var normals = source.normals;
            var triangles = source.triangles;
            if (normals == null || normals.Length != vertices.Length)
            {
                var temp = Object.Instantiate(source);
                temp.RecalculateNormals();
                normals = temp.normals;
                Object.DestroyImmediate(temp);
            }

            var sums = new Dictionary<Vector3Int, Vector3>();
            foreach (var key in Keys(vertices))
                sums[key] = Vector3.zero;
            var keys = Keys(vertices);
            for (var i = 0; i < vertices.Length; i++)
                sums[keys[i]] += normals[i];
            var smooth = new Vector3[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var n = sums[keys[i]];
                smooth[i] = n.sqrMagnitude > 1e-8f ? n.normalized : normals[i];
            }

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            mesh.indexFormat = vertices.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = vertices;
            mesh.normals = smooth;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            mesh.UploadMeshData(false);
            return Save(mesh, path);
        }

        /// <summary>A box of the given size centred on the origin, with normals pointing out of its corners.</summary>
        public static Mesh SmoothBox(Vector3 size, string path)
        {
            var h = size * 0.5f;
            var vertices = new Vector3[8];
            for (var i = 0; i < 8; i++)
                vertices[i] = new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
            var normals = new Vector3[8];
            for (var i = 0; i < 8; i++)
                normals[i] = new Vector3(Mathf.Sign(vertices[i].x), Mathf.Sign(vertices[i].y), Mathf.Sign(vertices[i].z)).normalized;
            // Outward faces (clockwise seen from outside, Unity's front face).
            int[] faces =
            {
                0, 2, 3, 0, 3, 1, // -z
                4, 5, 7, 4, 7, 6, // +z
                0, 4, 6, 0, 6, 2, // -x
                1, 3, 7, 1, 7, 5, // +x
                0, 1, 5, 0, 5, 4, // -y
                2, 6, 7, 2, 7, 3, // +y
            };
            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path), vertices = vertices, normals = normals, triangles = faces };
            mesh.RecalculateBounds();
            return Save(mesh, path);
        }

        static Mesh Save(Mesh mesh, string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Vector3Int[] Keys(Vector3[] vertices)
        {
            var keys = new Vector3Int[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
                keys[i] = Vector3Int.RoundToInt(vertices[i] * 10000f);
            return keys;
        }
    }
}
