using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Points the materials of the generated interactable models (Tools/Interactables, OBJ + MTL)
    /// at the shared palette materials, so the models never carry their own copies.
    /// Add a line to <see cref="k_Remap"/> when a generator introduces a new MTL material.
    /// </summary>
    public static class ModelPaletteTool
    {
        const string k_ModelsFolder = "Assets/Models";

        // MTL material name -> material asset path (palette, or a game material the scripts swap).
        static readonly Dictionary<string, string> k_Remap = new Dictionary<string, string>
        {
            // breakables
            { "M_Prop_Wood", "Palette/M_Wood" }, { "M_Prop_WoodDark", "Palette/M_Wood_Dark" },
            { "M_Prop_NailDark", "Palette/M_Dark" }, { "M_Prop_GlassMoonlight", "Palette/M_Glass_Pane" },
            // flashlight (the lens swaps between Flashlight_Lens_Off and _On at runtime)
            { "M_Flashlight_Body", "Palette/M_Dark" }, { "M_Flashlight_Head", "Palette/M_Metal" },
            { "M_Flashlight_Grip", "Palette/M_Dark" }, { "M_Flashlight_Switch", "Palette/M_Accent_Amber" },
            { "M_Flashlight_Lens", "Flashlight_Lens_Off" },
            // hammer
            { "M_Hammer_Steel", "Palette/M_Metal" }, { "M_Hammer_Face", "Palette/M_Dark" },
            { "M_Hammer_Wood", "Palette/M_Wood" }, { "M_Hammer_Grip", "Palette/M_Accent_Amber" },
            // keypad
            { "M_Keypad_Housing", "Palette/M_Dark" }, { "M_Keypad_Glass", "Palette/M_Glass_Dark" },
            { "M_Accent_Amber", "Palette/M_Accent_Amber" }, { "M_Keypad_Screw", "Palette/M_Wall_Mid" },
            // monitor (the screen swaps between Monitor_Screen_Off and _On at runtime)
            { "M_Monitor_Body", "Palette/M_Dark" }, { "M_Monitor_Base", "Palette/M_Dark" },
            { "M_Monitor_Screen", "Monitor_Screen_Off" },
        };

        [MenuItem("Tools/Visuals/Remap Model Materials To Palette")]
        public static void RemapAll()
        {
            int models = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { k_ModelsFolder }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is ModelImporter importer && Configure(importer))
                    models++;
            }
            Debug.Log($"[ModelPalette] Remapped materials on {models} models.");
        }

        public static bool Configure(ModelImporter importer)
        {
            bool any = false;
            importer.globalScale = 1f;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;

            var mtl = System.IO.Path.ChangeExtension(importer.assetPath, ".mtl");
            var names = new List<string>();
            if (System.IO.File.Exists(mtl))
                foreach (var line in System.IO.File.ReadAllLines(mtl))
                    if (line.StartsWith("newmtl "))
                        names.Add(line.Substring(7).Trim());
            if (names.Count == 0)
            {
                // Several models can share one MTL (the hammer pieces use Hammer.mtl).
                var dir = System.IO.Path.GetDirectoryName(importer.assetPath);
                foreach (var file in System.IO.Directory.GetFiles(dir, "*.mtl"))
                    foreach (var line in System.IO.File.ReadAllLines(file))
                        if (line.StartsWith("newmtl "))
                            names.Add(line.Substring(7).Trim());
            }

            foreach (var name in names)
            {
                if (!k_Remap.TryGetValue(name, out var target))
                    continue;
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{target}.mat");
                if (mat == null)
                {
                    Debug.LogWarning($"[ModelPalette] Missing material Assets/Materials/{target}.mat for {name}");
                    continue;
                }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), mat);
                any = true;
            }
            importer.SaveAndReimport();
            return any;
        }
    }
}
