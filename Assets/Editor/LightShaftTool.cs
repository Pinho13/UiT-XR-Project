using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Adds a faint shaft of moonlight falling through the classroom window: the window opening extruded
    /// along the moonlight's direction, drawn with the "UiT/Light Shaft" shader.
    /// </summary>
    public static class LightShaftTool
    {
        const string k_MeshPath = "Assets/Meshes/Generated/Map/MoonShaft_Classroom.asset";
        const string k_MaterialPath = "Assets/Materials/Map/M_LightShaft_Moon.mat";
        const string k_WindowPath = "Room1_Classroom/Architecture/Window_Glass";
        const string k_ParentPath = "Room1_Classroom/Lighting";
        const string k_ShaftName = "Moon Shaft";
        const float k_Length = 3.2f;
        const float k_Inset = 0.06f;

        [MenuItem("UiT/Build Light Shafts")]
        public static void Build()
        {
            var window = GameObject.Find(k_WindowPath);
            var parent = GameObject.Find(k_ParentPath);
            var moon = GameObject.Find("Map_Lighting/Moonlight");
            if (window == null || parent == null || moon == null)
            {
                Debug.LogWarning("Classroom window, lighting group or moonlight not found.");
                return;
            }

            var old = parent.transform.Find(k_ShaftName);
            if (old != null)
                Undo.DestroyObjectImmediate(old.gameObject);

            // The window sits in a wall facing +X; the shaft starts on its inner face.
            var bounds = window.GetComponent<Renderer>().bounds;
            var x = bounds.max.x;
            var y0 = bounds.min.y + k_Inset;
            var y1 = bounds.max.y - k_Inset;
            var z0 = bounds.min.z + k_Inset;
            var z1 = bounds.max.z - k_Inset;
            var direction = moon.transform.forward;
            if (direction.x < 0.1f)
                direction = new Vector3(0.6f, -0.7f, 0f).normalized;
            var offset = direction * k_Length;

            var opening = new[]
            {
                new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1), new Vector3(x, y0, z1)
            };

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(k_MeshPath);
            if (mesh == null)
            {
                mesh = new Mesh { name = "MoonShaft_Classroom" };
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(k_MeshPath));
                AssetDatabase.CreateAsset(mesh, k_MeshPath);
            }
            mesh.Clear();

            // Four sides; each its own quad so it gets a flat normal and its own 0-1 across coordinate.
            var vertices = new Vector3[16];
            var uvs = new Vector2[16];
            var triangles = new int[24];
            var centre = (opening[0] + opening[2]) * 0.5f;
            for (var side = 0; side < 4; side++)
            {
                var a = opening[side] - centre;
                var b = opening[(side + 1) % 4] - centre;
                var v = side * 4;
                vertices[v] = a;
                vertices[v + 1] = b;
                vertices[v + 2] = b + offset;
                vertices[v + 3] = a + offset;
                uvs[v] = new Vector2(0, 0);
                uvs[v + 1] = new Vector2(1, 0);
                uvs[v + 2] = new Vector2(1, 1);
                uvs[v + 3] = new Vector2(0, 1);
                var t = side * 6;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var material = AssetDatabase.LoadAssetAtPath<Material>(k_MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("UiT/Light Shaft"));
                AssetDatabase.CreateAsset(material, k_MaterialPath);
            }
            material.SetColor("_Color", new Color(0.42f, 0.52f, 0.7f));
            material.SetFloat("_Intensity", 0.06f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);

            var shaft = new GameObject(k_ShaftName);
            Undo.RegisterCreatedObjectUndo(shaft, "Moon shaft");
            shaft.transform.SetParent(parent.transform, false);
            shaft.transform.position = centre;
            shaft.transform.rotation = Quaternion.identity;
            shaft.transform.localScale = Vector3.one;
            shaft.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = shaft.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(shaft.scene);
            AssetDatabase.SaveAssets();
        }
    }
}
