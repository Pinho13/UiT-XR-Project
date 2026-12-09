using System.IO;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Draws the flashlight's beam pattern: a bright hotspot, the faint rings a reflector throws, and a soft,
    /// slightly uneven edge. Assigns it to the flashlight prefab's spot light.
    /// </summary>
    public static class LightCookieTool
    {
        const string k_CookiePath = "Assets/Textures/Flashlight_Cookie.png";
        const string k_FlashlightPrefab = "Assets/Prefabs/Interactables/Flashlight.prefab";
        const int k_Size = 256;

        [MenuItem("UiT/Build Flashlight Cookie")]
        public static void Build()
        {
            var cookie = SaveCookie();

            var root = PrefabUtility.LoadPrefabContents(k_FlashlightPrefab);
            foreach (var light in root.GetComponentsInChildren<Light>(true))
            {
                if (light.type != LightType.Spot)
                    continue;
                light.cookie = cookie;
                // The cookie shapes the edge, so the spot's own falloff can stay wide.
                light.innerSpotAngle = 38f;
            }
            PrefabUtility.SaveAsPrefabAsset(root, k_FlashlightPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static Texture2D SaveCookie()
        {
            var pixels = new Color[k_Size * k_Size];
            for (var y = 0; y < k_Size; y++)
            for (var x = 0; x < k_Size; x++)
            {
                var u = (x + 0.5f) / k_Size * 2f - 1f;
                var v = (y + 0.5f) / k_Size * 2f - 1f;
                var r = Mathf.Sqrt(u * u + v * v);
                var angle = Mathf.Atan2(v, u);

                // An uneven rim, as if the lens and reflector are not quite perfect.
                var wobble = 0.025f * Mathf.Sin(angle * 5f + 0.7f) + 0.015f * Mathf.Sin(angle * 11f + 2.1f);
                var edge = 0.9f + wobble;
                var outer = 1f - Mathf.SmoothStep(edge - 0.18f, edge, r);

                var hotspot = Mathf.Exp(-r * r * 9f);
                var body = 0.5f;
                var ring = 0.16f * Mathf.Exp(-Mathf.Pow((r - 0.62f) * 14f, 2f)) + 0.08f * Mathf.Exp(-Mathf.Pow((r - 0.38f) * 18f, 2f));
                // A slightly darker dot in the middle where the bulb blocks the reflector.
                var bulb = 1f - 0.12f * Mathf.Exp(-r * r * 400f);
                // Faint smudges on the lens.
                var smudge = 1f - 0.06f * Mathf.PerlinNoise(u * 3f + 11f, v * 3f + 5f);

                var value = Mathf.Clamp01((body + hotspot * 0.5f + ring) * outer * bulb * smudge);
                pixels[y * k_Size + x] = new Color(value, value, value, value);
            }

            var tex = new Texture2D(k_Size, k_Size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(k_CookiePath));
            File.WriteAllBytes(k_CookiePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(k_CookiePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(k_CookiePath);
            importer.textureType = TextureImporterType.Cookie;
            importer.alphaSource = TextureImporterAlphaSource.FromGrayScale;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(k_CookiePath);
        }
    }
}
