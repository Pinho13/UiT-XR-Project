using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Turns the plain green exit-sign blocks into lit signs: a pale housing with a glowing panel on each side
    /// showing the running figure, a door and an arrow.
    /// </summary>
    public static class SignageTool
    {
        const string k_TexturePath = "Assets/Textures/Signs/ExitSign.png";
        const string k_PanelMaterialPath = "Assets/Materials/Map/M_ExitSign_Panel.mat";
        const string k_HousingMaterialPath = "Assets/Materials/Map/M_ExitSign_Housing.mat";
        const string k_OldMaterialPath = "Assets/Materials/Map/M_Emissive_ExitSign.mat";
        const string k_PanelName = "Panel";
        const int k_Width = 512;
        const int k_Height = 256;

        [MenuItem("UiT/Build Exit Signs")]
        public static void Build()
        {
            var panelMaterial = PanelMaterial(SavePicture());
            var housingMaterial = HousingMaterial();
            var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.name != "Body" || renderer.transform.parent == null || !renderer.transform.parent.name.StartsWith("ExitSign"))
                    continue;

                var sign = renderer.transform.parent;
                Undo.RecordObject(renderer, "Exit sign");
                renderer.sharedMaterial = housingMaterial;

                for (var i = sign.childCount - 1; i >= 0; i--)
                    if (sign.GetChild(i).name.StartsWith(k_PanelName))
                        Undo.DestroyObjectImmediate(sign.GetChild(i).gameObject);

                // The thinnest side of the box is its depth; a panel goes on each face.
                var bounds = renderer.bounds;
                var size = bounds.size;
                var normal = size.x < size.z ? Vector3.right : Vector3.forward;
                var depth = Mathf.Min(size.x, size.z);
                var width = Mathf.Max(size.x, size.z);
                for (var side = -1; side <= 1; side += 2)
                {
                    var outward = normal * side;
                    var panel = new GameObject($"{k_PanelName}_{(side > 0 ? "A" : "B")}");
                    Undo.RegisterCreatedObjectUndo(panel, "Exit sign panel");
                    panel.transform.SetParent(sign, false);
                    panel.transform.position = bounds.center + outward * (depth * 0.5f + 0.002f);
                    panel.transform.rotation = Quaternion.LookRotation(-outward, Vector3.up);
                    panel.transform.localScale = Vector3.one;
                    var lossy = panel.transform.lossyScale;
                    panel.transform.localScale = new Vector3((width - 0.03f) / lossy.x, (size.y - 0.03f) / lossy.y, 1f / lossy.z);
                    panel.AddComponent<MeshFilter>().sharedMesh = quad;
                    var panelRenderer = panel.AddComponent<MeshRenderer>();
                    panelRenderer.sharedMaterial = panelMaterial;
                    panelRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    GameObjectUtility.SetStaticEditorFlags(panel, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                    panel.layer = sign.gameObject.layer;
                }
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
        }

        static Material PanelMaterial(Texture2D picture)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(k_PanelMaterialPath);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>(k_OldMaterialPath));
                AssetDatabase.CreateAsset(mat, k_PanelMaterialPath);
            }
            mat.SetTexture("_BaseMap", picture);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_EmissionMap", picture);
            mat.SetColor("_EmissionColor", new Color(0.9f, 0.9f, 0.9f));
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            mat.SetFloat("_Smoothness", 0.6f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material HousingMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(k_HousingMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, k_HousingMaterialPath);
            }
            mat.SetColor("_BaseColor", new Color(0.82f, 0.84f, 0.83f));
            mat.SetFloat("_Smoothness", 0.4f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Green panel, white pictogram: a figure running into a doorway, and an arrow.
        static Texture2D SavePicture()
        {
            var green = new Color(0.03f, 0.5f, 0.24f);
            var white = new Color(0.95f, 1f, 0.96f);
            var pixels = new Color[k_Width * k_Height];
            for (var i = 0; i < pixels.Length; i++)
                pixels[i] = green;

            void Paint(Func<float, float, float> sdf, Color c)
            {
                for (var y = 0; y < k_Height; y++)
                for (var x = 0; x < k_Width; x++)
                {
                    var d = sdf(x + 0.5f, y + 0.5f);
                    var a = Mathf.Clamp01(0.5f - d);
                    if (a > 0)
                        pixels[y * k_Width + x] = Color.Lerp(pixels[y * k_Width + x], c, a);
                }
            }

            float Segment(float px, float py, float ax, float ay, float bx, float by, float r)
            {
                var pa = new Vector2(px - ax, py - ay);
                var ba = new Vector2(bx - ax, by - ay);
                var h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
                return (pa - ba * h).magnitude - r;
            }

            float Box(float px, float py, float x0, float y0, float x1, float y1)
            {
                var qx = Mathf.Max(x0 - px, px - x1);
                var qy = Mathf.Max(y0 - py, py - y1);
                return Mathf.Max(qx, qy);
            }

            // Doorway outline on the left.
            Paint((x, y) => Mathf.Max(Box(x, y, 40, 40, 150, 216), -Box(x, y, 54, 40, 136, 202)), white);

            // Running figure stepping into the door.
            const float limb = 9f;
            Paint((x, y) => new Vector2(x - 214, y - 186).magnitude - 17, white);
            Paint((x, y) => Segment(x, y, 205, 160, 185, 104, 11), white);                          // torso
            Paint((x, y) => Mathf.Min(Segment(x, y, 203, 152, 226, 128, limb), Segment(x, y, 226, 128, 250, 140, limb)), white); // front arm
            Paint((x, y) => Mathf.Min(Segment(x, y, 200, 150, 176, 142, limb), Segment(x, y, 176, 142, 162, 118, limb)), white); // back arm
            Paint((x, y) => Mathf.Min(Segment(x, y, 186, 106, 218, 82, limb + 1), Segment(x, y, 218, 82, 214, 46, limb + 1)), white); // front leg
            Paint((x, y) => Mathf.Min(Segment(x, y, 184, 106, 160, 76, limb + 1), Segment(x, y, 160, 76, 128, 66, limb + 1)), white); // back leg

            // Arrow on the right.
            Paint((x, y) => Segment(x, y, 300, 128, 440, 128, 14), white);
            Paint((x, y) => Mathf.Min(Segment(x, y, 470, 128, 418, 176, 14), Segment(x, y, 470, 128, 418, 80, 14)), white);

            var tex = new Texture2D(k_Width, k_Height, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(k_TexturePath));
            File.WriteAllBytes(k_TexturePath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(k_TexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(k_TexturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(k_TexturePath);
        }
    }
}
