using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Places a few small signs of everyday life: two posters in the corridor, a notice board in the classroom
    /// and some dropped papers. Kept deliberately sparse. Running it again rebuilds everything it placed.
    /// </summary>
    public static class StoryDetailsTool
    {
        const string k_RootName = "Story_Details";
        const string k_TextureFolder = "Assets/Textures/Details";
        const string k_MaterialFolder = "Assets/Materials/Details";
        const string k_TitleFont = "Assets/Fonts/IBMPlexMono-SemiBold SDF.asset";
        const string k_HandFont = "Assets/Fonts/PermanentMarker-Regular SDF.asset";
        const string k_HandInk = "Assets/Fonts/PermanentMarker-Regular Lit Ink.mat";

        [MenuItem("UiT/Build Story Details")]
        public static void Build()
        {
            Directory.CreateDirectory(k_TextureFolder);
            Directory.CreateDirectory(k_MaterialFolder);

            var old = GameObject.Find(k_RootName);
            if (old != null)
                Undo.DestroyObjectImmediate(old);
            var root = new GameObject(k_RootName);
            Undo.RegisterCreatedObjectUndo(root, "Story details");

            var titleFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_TitleFont);
            var titleInk = LitFontMaterial(titleFont, "IBMPlexMono-SemiBold Lit Ink");
            var handFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_HandFont);
            var handInk = AssetDatabase.LoadAssetAtPath<Material>(k_HandInk);

            var examPoster = Paper("Poster_Exam", DrawExamPoster(), 0.15f);
            var auroraPoster = Paper("Poster_Aurora", DrawAuroraPoster(), 0.2f);
            var printed = Paper("Paper_Printed", DrawPrintedSheet(), 0.1f);
            var timetable = Paper("Paper_Timetable", DrawTimetable(), 0.1f);
            var sticky = Paper("Paper_Sticky", DrawPlain(new Color(0.98f, 0.88f, 0.38f), 128), 0.05f);
            var cork = Paper("Board_Cork", DrawCork(), 0.05f);
            var frame = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Palette/M_Metal.mat");

            // Corridor: posters on the west wall, between the doors and below the lamps.
            var wallNormal = Vector3.right;
            var poster = Sheet(root.transform, "Poster_ExamWeek", examPoster, new Vector3(6.905f, 4.85f, 17.8f), wallNormal, new Vector2(0.42f, 0.594f), 0.6f);
            Title(poster, titleFont, titleInk, "EXAM WEEK", 0.62f, new Color(0.95f, 0.97f, 1f), new Vector2(0f, 0.215f), new Vector2(0.38f, 0.08f));
            Title(poster, titleFont, titleInk, "Week 50 - Library open 08-22", 0.17f, new Color(0.15f, 0.18f, 0.22f), new Vector2(0f, 0.12f), new Vector2(0.38f, 0.04f));
            Title(poster, titleFont, titleInk, "Good luck!", 0.3f, new Color(0.08f, 0.45f, 0.5f), new Vector2(0f, -0.235f), new Vector2(0.38f, 0.05f));

            poster = Sheet(root.transform, "Poster_Aurora", auroraPoster, new Vector3(6.905f, 4.85f, 22.3f), wallNormal, new Vector2(0.42f, 0.594f), -0.8f);
            Title(poster, titleFont, titleInk, "NORDLYS\nQUIZ NIGHT", 0.5f, new Color(0.9f, 1f, 0.95f), new Vector2(0f, 0.17f), new Vector2(0.38f, 0.16f));
            Title(poster, titleFont, titleInk, "Thursday 19:00 - Cafeteria", 0.17f, new Color(0.75f, 0.85f, 0.9f), new Vector2(0f, -0.24f), new Vector2(0.38f, 0.04f));

            // Classroom: a cork board on the back wall, above the counter, with a few sheets pinned to it.
            var backNormal = Vector3.back;
            var boardCentre = new Vector3(3.7f, 5.15f, 7.49f);
            var board = Block(root.transform, "NoticeBoard", cork, boardCentre + backNormal * 0.012f, backNormal, new Vector3(0.9f, 0.6f, 0.02f));
            Block(board.parent, "NoticeBoard_Frame", frame, boardCentre + backNormal * 0.008f, backNormal, new Vector3(0.94f, 0.64f, 0.012f));
            var onBoard = boardCentre + backNormal * 0.024f;
            Sheet(root.transform, "Board_Timetable", timetable, onBoard + new Vector3(-0.22f, 0.04f, 0f), backNormal, new Vector2(0.21f, 0.297f), 1.5f);
            Sheet(root.transform, "Board_Printed", printed, onBoard + new Vector3(0.05f, -0.06f, -0.001f), backNormal, new Vector2(0.21f, 0.297f), -3f);
            var note = Sheet(root.transform, "Board_Sticky", sticky, onBoard + new Vector3(0.3f, 0.14f, -0.002f), backNormal, new Vector2(0.1f, 0.1f), 6f);
            Title(note, handFont, handInk, "back in\n5 min", 0.18f, new Color(0.12f, 0.12f, 0.2f), Vector2.zero, new Vector2(0.09f, 0.08f));
            Sheet(root.transform, "Board_Flyer", examPoster, onBoard + new Vector3(0.3f, -0.12f, -0.001f), backNormal, new Vector2(0.148f, 0.21f), -1.5f);

            // A few dropped sheets on the floors.
            Floor(root.transform, "Floor_Paper_1", printed, new Vector3(7.55f, 3.402f, 12.4f), 28f);
            Floor(root.transform, "Floor_Paper_2", timetable, new Vector3(7.85f, 3.403f, 12.75f), -61f);
            Floor(root.transform, "Floor_Paper_3", printed, new Vector3(5.6f, 3.402f, 6.5f), 104f);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
        }

        // ---------------------------------------------------------------- placing

        static Transform Sheet(Transform parent, string name, Material material, Vector3 position, Vector3 normal, Vector2 size, float tilt)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            // A quad faces -Z, so point +Z into the wall.
            go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up) * Quaternion.Euler(0, 0, tilt);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            AddQuad(go, material);
            return go.transform;
        }

        static void Floor(Transform parent, string name, Material material, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            go.transform.localScale = new Vector3(0.21f, 0.297f, 1f);
            AddQuad(go, material);
        }

        static Transform Block(Transform parent, string name, Material material, Vector3 position, Vector3 normal, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
            go.transform.localScale = size;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Probes(renderer);
            return go.transform;
        }

        static void AddQuad(GameObject go, Material material)
        {
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Probes(renderer);
        }

        // Small details are lit by the light probes rather than taking space in the lightmaps.
        static void Probes(MeshRenderer renderer)
        {
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            renderer.receiveGI = ReceiveGI.LightProbes;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
        }

        // Text placed on a sheet, in the sheet's own metres (the sheet is scaled, so the text undoes it).
        static void Title(Transform sheet, TMP_FontAsset font, Material ink, string value, float size, Color color, Vector2 offset, Vector2 box)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(sheet, false);
            var scale = sheet.localScale;
            go.transform.localPosition = new Vector3(offset.x / scale.x, offset.y / scale.y, -0.001f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f);
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            text.fontSharedMaterial = ink;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = false;
            ((RectTransform)go.transform).sizeDelta = box;
        }

        // ---------------------------------------------------------------- assets

        static Material LitFontMaterial(TMP_FontAsset font, string name)
        {
            var path = $"Assets/Fonts/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("UiT/Lit Text"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(font.material);
            mat.SetTexture("_MainTex", font.atlasTexture);
            mat.SetColor("_FaceColor", Color.white);
            mat.SetFloat("_Softness", 1.2f);
            mat.SetFloat("_Gloss", 0.05f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Paper(string name, Texture2D texture, float smoothness)
        {
            var texPath = $"{k_TextureFolder}/{name}.png";
            File.WriteAllBytes(texPath, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 512;
            importer.SaveAndReimport();

            var matPath = $"{k_MaterialFolder}/M_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- pictures

        static Texture2D NewTexture(int w, int h, Func<float, float, Color> shade)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
                pixels[y * w + x] = shade((x + 0.5f) / w, (y + 0.5f) / h);
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        static readonly Color k_Paper = new Color(0.93f, 0.92f, 0.88f);

        // Slight paper grain and a soft darkening at the edges, as printed sheets have.
        static Color Paperish(Color c, float u, float v)
        {
            var grain = 1f - 0.04f * Mathf.PerlinNoise(u * 60f, v * 60f);
            var edge = Mathf.Min(Mathf.Min(u, 1 - u), Mathf.Min(v, 1 - v));
            return c * grain * Mathf.Lerp(0.9f, 1f, Mathf.Clamp01(edge * 30f));
        }

        // Grey bars standing in for small print.
        static bool TextLine(float u, float v, float top, float left, float right, float lineHeight, int lines, int seed)
        {
            for (var i = 0; i < lines; i++)
            {
                var y = top - i * lineHeight;
                var end = right - Mathf.Abs(Mathf.Sin(seed * 12.9898f + i * 78.233f)) * (right - left) * 0.45f;
                if (v < y && v > y - lineHeight * 0.42f && u > left && u < end)
                    return true;
            }
            return false;
        }

        static Texture2D DrawExamPoster() => NewTexture(256, 362, (u, v) =>
        {
            var c = k_Paper;
            if (v > 0.78f) c = new Color(0.08f, 0.42f, 0.48f);
            else if (TextLine(u, v, 0.66f, 0.1f, 0.9f, 0.05f, 8, 3)) c = new Color(0.55f, 0.57f, 0.6f);
            if (v < 0.1f) c = Color.Lerp(c, new Color(0.08f, 0.42f, 0.48f), 0.2f);
            return Paperish(c, u, v);
        });

        static Texture2D DrawAuroraPoster() => NewTexture(256, 362, (u, v) =>
        {
            var c = Color.Lerp(new Color(0.03f, 0.06f, 0.14f), new Color(0.06f, 0.1f, 0.2f), v);
            var band = 0.55f + 0.08f * Mathf.Sin(u * 6f + 1f);
            var d = v - band;
            c += new Color(0.15f, 0.8f, 0.5f) * (d > 0 ? Mathf.Exp(-d * 9f) : Mathf.Exp(d * 60f)) * 0.7f;
            var ridge = 0.22f + 0.05f * Mathf.Sin(u * 9f) + 0.03f * Mathf.Sin(u * 23f);
            if (v < ridge) c = new Color(0.02f, 0.03f, 0.05f);
            return Paperish(c, u, v);
        });

        static Texture2D DrawPrintedSheet() => NewTexture(210, 297, (u, v) =>
        {
            var c = new Color(0.95f, 0.95f, 0.93f);
            if (TextLine(u, v, 0.9f, 0.12f, 0.6f, 0.05f, 1, 1)) c = new Color(0.25f, 0.27f, 0.3f);
            else if (TextLine(u, v, 0.8f, 0.12f, 0.88f, 0.035f, 18, 7)) c = new Color(0.6f, 0.62f, 0.65f);
            return Paperish(c, u, v);
        });

        static Texture2D DrawTimetable() => NewTexture(210, 297, (u, v) =>
        {
            var c = new Color(0.95f, 0.95f, 0.93f);
            if (v > 0.86f && v < 0.92f && u > 0.1f && u < 0.7f) c = new Color(0.25f, 0.27f, 0.3f);
            if (u > 0.08f && u < 0.92f && v > 0.12f && v < 0.8f)
            {
                var gu = (u - 0.08f) / 0.84f * 6f;
                var gv = (v - 0.12f) / 0.68f * 9f;
                if (Mathf.Abs(gu - Mathf.Round(gu)) < 0.03f || Mathf.Abs(gv - Mathf.Round(gv)) < 0.04f) c = new Color(0.45f, 0.48f, 0.52f);
                else if (gv > 8f) c = new Color(0.8f, 0.85f, 0.88f);
                else if (Mathf.Abs(Mathf.Sin(Mathf.Floor(gu) * 3.1f + Mathf.Floor(gv) * 1.7f)) > 0.55f)
                    c = Color.Lerp(c, new Color(0.5f, 0.75f, 0.8f), 0.5f);
            }
            return Paperish(c, u, v);
        });

        static Texture2D DrawPlain(Color colour, int size) => NewTexture(size, size, (u, v) => Paperish(colour, u, v));

        static Texture2D DrawCork() => NewTexture(256, 170, (u, v) =>
        {
            var n = Mathf.PerlinNoise(u * 40f, v * 26f) * 0.6f + Mathf.PerlinNoise(u * 120f, v * 80f) * 0.4f;
            return Color.Lerp(new Color(0.45f, 0.31f, 0.18f), new Color(0.66f, 0.48f, 0.3f), n);
        });
    }
}
