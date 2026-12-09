using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Makes the classroom whiteboard read as a used board: a glossy surface with faint ghosting from old
    /// writing, and the hint written in marker that is lit by the room instead of glowing.
    /// </summary>
    public static class WhiteboardTool
    {
        const string k_TexturePath = "Assets/Textures/Whiteboard_Ghosting.png";
        const string k_BoardMaterialPath = "Assets/Materials/Palette/M_Whiteboard.mat";
        const string k_InkMaterialPath = "Assets/Fonts/PermanentMarker-Regular Lit Ink.mat";
        const string k_MarkerFont = "Assets/Fonts/PermanentMarker-Regular SDF.asset";

        // Board size in metres, and the texture's pixels per metre.
        static readonly Vector2 k_Board = new Vector2(2.6f, 1.2f);
        const int k_PixelsPerMetre = 400;

        static readonly Color k_BlueInk = new Color(0.1f, 0.2f, 0.52f);
        static readonly Color k_RedInk = new Color(0.72f, 0.1f, 0.1f);

        [MenuItem("UiT/Build Whiteboard")]
        public static void Build()
        {
            var board = GameObject.Find("Room1_Classroom/Furniture/Whiteboard");
            var hint = GameObject.Find("Room1_Classroom/Gameplay/Whiteboard_Hint");
            if (board == null || hint == null)
            {
                Debug.LogWarning("Whiteboard or its hint text was not found in the open scene.");
                return;
            }

            var boardMaterial = BoardMaterial(SaveGhosting());
            var renderer = board.GetComponent<MeshRenderer>();
            Undo.RecordObject(renderer, "Whiteboard");
            renderer.sharedMaterial = boardMaterial;

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_MarkerFont);
            var ink = InkMaterial(font);

            var text = hint.GetComponent<TMP_Text>();
            Undo.RecordObject(text, "Whiteboard text");
            Undo.RecordObject(hint.transform, "Whiteboard text");
            text.font = font;
            text.fontSharedMaterial = ink;
            text.enableAutoSizing = false;
            text.fontSize = 1.15f;
            text.fontStyle = FontStyles.Normal;
            text.lineSpacing = -8;
            text.characterSpacing = 2;
            text.color = k_BlueInk;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.richText = true;
            text.text = "The door code is\nhidden in the computers.\n<color=#B81A1A><u>Turn them on.</u></color>";
            var rect = (RectTransform)hint.transform;
            rect.sizeDelta = new Vector2(2.2f, 0.95f);
            rect.position = new Vector3(3.1f, 5.03f, 0.04f);
            rect.rotation = Quaternion.Euler(0f, 180f, 1.2f);

            // Small, believable extras: the date in the corner and half-wiped notes from an old lecture.
            Undo.RegisterFullObjectHierarchyUndo(hint, "Whiteboard notes");
            for (var i = hint.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(hint.transform.GetChild(i).gameObject);
            Note(hint.transform, font, ink, "Date", "9/12", 0.6f, new Color(0.12f, 0.12f, 0.14f), new Vector2(0.95f, 0.43f), -3f);
            Note(hint.transform, font, ink, "Old Notes", "lab 3 - due fri", 0.55f, new Color(0.3f, 0.5f, 0.35f, 0.18f),
                new Vector2(0.55f, -0.38f), 2f);

            EditorUtility.SetDirty(text);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(hint.scene);
            AssetDatabase.SaveAssets();
        }

        static void Note(Transform parent, TMP_FontAsset font, Material ink, string name, string value, float size, Color color,
            Vector2 offset, float tilt)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Whiteboard note");
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var note = go.AddComponent<TextMeshPro>();
            note.font = font;
            note.fontSharedMaterial = ink;
            note.text = value;
            note.fontSize = size;
            note.color = color;
            note.alignment = TextAlignmentOptions.Center;
            note.textWrappingMode = TextWrappingModes.NoWrap;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(0.8f, 0.15f);
            rect.localPosition = new Vector3(offset.x, offset.y, 0f);
            rect.localRotation = Quaternion.Euler(0f, 0f, tilt);
        }

        static Material InkMaterial(TMP_FontAsset font)
        {
            var shader = Shader.Find("UiT/Lit Text");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(k_InkMaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, k_InkMaterialPath);
            }
            mat.shader = shader;
            // Start from the font's own material so TextMesh Pro gets the atlas and its scale values.
            mat.CopyPropertiesFromMaterial(font.material);
            mat.SetTexture("_MainTex", font.atlasTexture);
            mat.SetColor("_FaceColor", Color.white);
            mat.SetFloat("_Softness", 1.4f);
            mat.SetFloat("_Dilate", 0.02f);
            mat.SetFloat("_Gloss", 0.2f);
            mat.SetFloat("_AmbientBoost", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material BoardMaterial(Texture2D ghosting)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(k_BoardMaterialPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, k_BoardMaterialPath);
            }
            mat.SetTexture("_BaseMap", ghosting);
            mat.SetColor("_BaseColor", new Color(0.86f, 0.88f, 0.9f));
            // The board mesh has UVs in metres, centred on the board.
            mat.SetTextureScale("_BaseMap", new Vector2(1f / k_Board.x, 1f / k_Board.y));
            mat.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0.5f));
            mat.SetFloat("_Smoothness", 0.72f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_SpecularHighlights", 1f);
            mat.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Faint grey wipe marks, residue near the tray and slightly dirty edges.
        static Texture2D SaveGhosting()
        {
            var w = Mathf.RoundToInt(k_Board.x * k_PixelsPerMetre);
            var h = Mathf.RoundToInt(k_Board.y * k_PixelsPerMetre);
            var pixels = new Color[w * h];
            var rng = new System.Random(12);
            var shade = new float[w * h];

            // Eraser wipes: long soft arcs where old writing was rubbed out.
            for (var i = 0; i < 26; i++)
            {
                var cx = (float)rng.NextDouble() * w;
                var cy = (float)(0.15 + rng.NextDouble() * 0.8) * h;
                var radius = 60f + (float)rng.NextDouble() * 220f;
                var thickness = 18f + (float)rng.NextDouble() * 30f;
                var start = (float)rng.NextDouble() * Mathf.PI * 2f;
                var sweep = 0.6f + (float)rng.NextDouble() * 1.2f;
                var strength = 0.025f + (float)rng.NextDouble() * 0.035f;
                for (var s = 0f; s < sweep; s += 2f / radius)
                {
                    var px = cx + Mathf.Cos(start + s) * radius;
                    var py = cy + Mathf.Sin(start + s) * radius * 0.45f;
                    Stamp(shade, w, h, px, py, thickness, strength * 0.04f);
                }
            }

            // Ghosts of old handwriting: short jittery strokes in loose rows.
            for (var row = 0; row < 7; row++)
            {
                var y = h * (0.2f + row * 0.1f) + (float)rng.NextDouble() * 20f;
                var x = w * (0.05f + (float)rng.NextDouble() * 0.3f);
                var end = x + w * (0.2f + (float)rng.NextDouble() * 0.45f);
                while (x < end)
                {
                    var length = 8 + rng.Next(22);
                    var amp = 4f + (float)rng.NextDouble() * 9f;
                    for (var t = 0; t < length; t++)
                        Stamp(shade, w, h, x + t, y + Mathf.Sin(t * 0.7f + row) * amp, 2.5f, 0.035f);
                    x += length + 10 + rng.Next(20);
                }
            }

            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = x / (float)w;
                var v = y / (float)h;
                // Edges and the bottom near the tray collect grime.
                var edge = Mathf.Min(Mathf.Min(u, 1f - u) * k_Board.x, Mathf.Min(v, 1f - v) * k_Board.y);
                var grime = Mathf.Exp(-edge * 28f) * 0.06f + Mathf.Exp(-v * k_Board.y * 12f) * 0.05f;
                var noise = Mathf.PerlinNoise(u * 18f, v * 9f) * 0.02f;
                var d = Mathf.Clamp01(shade[y * w + x] + grime + noise);
                var c = new Color(1f - d, 1f - d * 0.95f, 1f - d * 0.85f, 1f);
                pixels[y * w + x] = c;
            }

            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            Directory.CreateDirectory(Path.GetDirectoryName(k_TexturePath));
            File.WriteAllBytes(k_TexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(k_TexturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(k_TexturePath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(k_TexturePath);
        }

        static void Stamp(float[] shade, int w, int h, float cx, float cy, float radius, float strength)
        {
            var r = Mathf.CeilToInt(radius);
            for (var y = (int)cy - r; y <= (int)cy + r; y++)
            for (var x = (int)cx - r; x <= (int)cx + r; x++)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                var d = new Vector2(x - cx, y - cy).magnitude / radius;
                if (d < 1f)
                    shade[y * w + x] += strength * (1f - d * d);
            }
        }
    }
}
