using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Builds the shared palette materials described in DESIGN.md (section 2 and 3) and
    /// swaps old per-object materials for them across the build scenes and project prefabs.
    /// Add a line to <see cref="k_Remap"/> when a new asset brings its own material.
    /// </summary>
    public static class PaletteTool
    {
        public const string Folder = "Assets/Materials/Palette";

        struct Swatch
        {
            public string Hex; public float Smoothness; public float Metallic; public float Emission; public float Alpha;
            public Swatch(string hex, float smoothness, float metallic = 0f, float emission = 0f, float alpha = 1f)
            { Hex = hex; Smoothness = smoothness; Metallic = metallic; Emission = emission; Alpha = alpha; }
        }

        // Palette materials (DESIGN.md section 2). Matte unless it is real metal or glass.
        static readonly Dictionary<string, Swatch> k_Palette = new Dictionary<string, Swatch>
        {
            { "M_Wall_Light",   new Swatch("#B8C2CC", 0.2f) },
            { "M_Wall_Mid",     new Swatch("#8A96A3", 0.2f) },
            { "M_Floor",        new Swatch("#3A4450", 0.3f) },
            { "M_Ceiling",      new Swatch("#9AA4AE", 0.1f) },
            { "M_Dark",         new Swatch("#1B2129", 0.3f) },
            { "M_Metal",        new Swatch("#5B6470", 0.4f, 0.7f) },
            { "M_Wood",         new Swatch("#7A5A40", 0.25f) },
            { "M_Wood_Dark",    new Swatch("#5E4532", 0.25f) },
            { "M_Fabric",       new Swatch("#4B5563", 0.1f) },
            { "M_Plant",        new Swatch("#2F4A3A", 0.2f) },
            { "M_Glass_Dark",   new Swatch("#0F141A", 0.9f) },
            { "M_Glass_Pane",   new Swatch("#6F8FBF", 0.9f, 0f, 0f, 0.35f) },
            { "M_Accent_Amber", new Swatch("#FFB347", 0.4f, 0f, 0.25f) },
            { "M_Danger",       new Swatch("#D33A2C", 0.3f) },
        };

        // Old material name -> palette material name.
        static readonly Dictionary<string, string> k_Remap = new Dictionary<string, string>
        {
            // walls
            { "M_Wall_White", "M_Wall_Light" }, { "M_Wall_Cream", "M_Wall_Light" }, { "M_Wall_PaleBlue", "M_Wall_Light" },
            { "M_Wall_GreyBlue", "M_Wall_Light" }, { "M_Banner", "M_Wall_Light" }, { "M_Whiteboard", "M_Wall_Light" },
            { "M_Wall_StairYellow", "M_Wall_Mid" }, { "M_Wall_Yellow", "M_Wall_Mid" }, { "M_Column_BlueGrey", "M_Wall_Mid" },
            { "M_Door_Grey", "M_Wall_Mid" }, { "M_Concrete", "M_Wall_Mid" }, { "M_Machine_Blue", "M_Wall_Mid" },
            { "M_Stone_Cobble", "M_Wall_Mid" },
            // floors and ceilings
            { "M_Floor_Beige", "M_Floor" }, { "M_Floor_Linoleum_Grey", "M_Floor" }, { "M_Floor_Slate", "M_Floor" },
            { "M_Floor_Green", "M_Floor" }, { "M_Floor_Blue", "M_Floor" }, { "M_Floor_DarkGrey", "M_Floor" },
            { "M_Floor_Concrete", "M_Floor" }, { "Floor_Concrete", "M_Floor" }, { "M_Ground_Leaves", "M_Floor" },
            { "M_Ceiling_Tile", "M_Ceiling" },
            // dark trims, plastics, frames
            { "M_Metal_Dark", "M_Dark" }, { "M_Plastic_Black", "M_Dark" }, { "M_Metal_White", "M_Dark" },
            { "M_Beam_Yellow", "M_Dark" }, { "Monitor_Plastic", "M_Dark" }, { "Controls_Black", "M_Dark" },
            { "Zone_Base", "M_Dark" }, { "Desk_Metal", "M_Dark" }, { "M_TrashBag", "M_Dark" },
            { "mat_Closet", "M_Dark" },
            // metal
            { "M_Metal_Galvanized", "M_Metal" }, { "Chrome", "M_Metal" },
            // wood and fabric
            { "M_Wood_Beech", "M_Wood" }, { "Desk_Wood", "M_Wood" }, { "mat_Table35", "M_Wood" }, { "mat_Drawer", "M_Wood" },
            { "M_Fabric_Grey", "M_Fabric" }, { "M_Fabric_BlueGrey", "M_Fabric" }, { "M_Curtain", "M_Fabric" },
            { "M_Chair_Cream", "M_Fabric" }, { "M_SchoolChair", "M_Fabric" }, { "mat_Sofa18", "M_Fabric" },
            // glass
            { "M_Glass_Night", "M_Glass_Dark" }, { "M_Glass", "M_Glass_Dark" },
            { "M_SecurityCamera_Glass", "M_Glass_Dark" }, { "M_WallClock_Glass", "M_Glass_Dark" },
            // small store props
            { "M_WallClock", "M_Wall_Light" }, { "M_SecurityCamera", "M_Wall_Light" }, { "M_WetFloorSign", "M_Wall_Mid" },
            { "M_FireAlarm", "M_Danger" },
            // plants
            { "M_Tree_Green", "M_Plant" }, { "M_Plant_Green", "M_Plant" },
            // interactable accents (poke buttons)
            { "AccentButton", "M_Accent_Amber" },
        };

        [MenuItem("Tools/Visuals/Create Palette Materials")]
        public static void CreatePaletteMaterials() => EnsurePalette();

        [MenuItem("Tools/Visuals/Apply Palette To Build Scenes And Prefabs")]
        public static void ApplyEverywhere()
        {
            var palette = EnsurePalette();
            int prefabs = 0, scenes = 0, swaps = 0;

            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/ThirdParty" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var root = PrefabUtility.LoadPrefabContents(path);
                int n = Remap(root.GetComponentsInChildren<Renderer>(true), palette);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(root, path); prefabs++; swaps += n; }
                PrefabUtility.UnloadPrefabContents(root);
            }

            var open = EditorSceneManager.GetSceneManagerSetup();
            foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
            {
                var scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToArray();
                int n = Remap(renderers, palette);
                if (n > 0) { EditorSceneManager.SaveScene(scene); scenes++; swaps += n; }
            }
            if (open.Length > 0)
                EditorSceneManager.RestoreSceneManagerSetup(open);

            Debug.Log($"[Palette] {swaps} material slots swapped in {prefabs} prefabs and {scenes} scenes.");
        }

        public static int Remap(IEnumerable<Renderer> renderers, Dictionary<string, Material> palette)
        {
            int swaps = 0;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer)
                    continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !k_Remap.TryGetValue(mats[i].name, out var target))
                        continue;
                    mats[i] = palette[target];
                    changed = true;
                    swaps++;
                }
                if (!changed)
                    continue;
                Undo.RecordObject(r, "Apply palette");
                r.sharedMaterials = mats;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            return swaps;
        }

        static void SetTransparent(Material mat, bool transparent)
        {
            mat.SetFloat("_Surface", transparent ? 1f : 0f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)(transparent ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.One));
            mat.SetFloat("_DstBlend", (float)(transparent ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.Zero));
            mat.SetFloat("_ZWrite", transparent ? 0f : 1f);
            mat.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
            mat.renderQueue = transparent ? (int)UnityEngine.Rendering.RenderQueue.Transparent : -1;
            if (transparent) mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            else mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        public static Dictionary<string, Material> EnsurePalette()
        {
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Materials", "Palette");

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var result = new Dictionary<string, Material>();
            foreach (var kv in k_Palette)
            {
                var path = $"{Folder}/{kv.Key}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit) { name = kv.Key };
                    AssetDatabase.CreateAsset(mat, path);
                }
                ColorUtility.TryParseHtmlString(kv.Value.Hex, out var colour);
                colour.a = kv.Value.Alpha;
                mat.SetColor("_BaseColor", colour);
                SetTransparent(mat, kv.Value.Alpha < 1f);
                mat.SetFloat("_Smoothness", kv.Value.Smoothness);
                mat.SetFloat("_Metallic", kv.Value.Metallic);
                if (kv.Value.Emission > 0f)
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", colour * kv.Value.Emission);
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                else
                {
                    mat.DisableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(mat);
                result[kv.Key] = mat;
            }
            AssetDatabase.SaveAssets();
            return result;
        }
    }
}
