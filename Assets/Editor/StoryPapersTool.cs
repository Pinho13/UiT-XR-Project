using System;
using System.IO;
using TMPro;
using UiTEscapeRoom.Interactables;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Places the story papers: notes the player can pick up and read, telling why they are locked inside
    /// UiT Narvik tonight, with real Narvik history and local legends along the way.
    /// </summary>
    /// <remarks>
    /// The story: you fell asleep studying in the classroom. It's the polar night, the lights have gone out
    /// and every door has locked. People say this is when Hans, the one-footed soldier from the bunkers, walks
    /// the halls looking for his lost foot. The janitor bricked up the main door to keep him in until the sun
    /// comes back, and took the hammer apart so he couldn't use it. Your way out: get the door code, find the
    /// three hammer parts, and break through the wall.
    /// Running the tool again rebuilds every paper it placed.
    /// </remarks>
    public static class StoryPapersTool
    {
        const string k_TextureFolder = "Assets/Textures/Story";
        const string k_MaterialFolder = "Assets/Materials/Story";
        const string k_MeshFolder = "Assets/Meshes/Outlines";
        const string k_SansFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string k_TypeFont = "Assets/Fonts/IBMPlexMono-SemiBold SDF.asset";
        const string k_HandFont = "Assets/Fonts/PermanentMarker-Regular SDF.asset";
        const string k_RustlePath = "Assets/Audio/Hints/PaperRustle.wav";

        static readonly Vector2 k_A4 = new Vector2(0.21f, 0.297f);
        static readonly Vector2 k_Notebook = new Vector2(0.18f, 0.24f);

        static readonly Color k_Ink = new Color(0.1f, 0.1f, 0.12f);
        static readonly Color k_BlueInk = new Color(0.08f, 0.14f, 0.42f);
        static readonly Color k_RedInk = new Color(0.6f, 0.08f, 0.06f);

        enum Style { Typed, Handwritten, Newsletter, Fact }

        struct Note
        {
            public string name;
            public Style style;
            public string title;
            public string body;
            public Vector3 position; // a point above the surface it lies on
            public float yaw;
        }

        static readonly Vector2 k_A5 = new Vector2(0.148f, 0.21f);

        static Note Fact(int number, string heading, string text, Vector3 position, float yaw) => new Note
        {
            name = $"Note_NarvikFact_{number}", style = Style.Fact, title = $"NARVIK FACT {number}/5",
            body = $"<b>{heading}</b>\n\n{text}", position = position, yaw = yaw,
        };

        static readonly Note[] k_Notes =
        {
            // Classroom: right by where the player wakes up.
            new Note
            {
                name = "Note_FromIda", style = Style.Handwritten, title = "WAKE UP!",
                body = "You fell asleep and we couldn't wake you.\n\n" +
                       "The lights go out at midnight and every door locks.\n\n" +
                       "Remember the story about Hans? Get out before he finds you!\n\n" +
                       "The door code is on one of the computers.\n\n- Ida",
                position = new Vector3(4.75f, 4.6f, 7.1f), yaw = 160f,
            },
            // Narvik facts, one per sheet, found along the way out.
            Fact(1, "Rock carvings",
                "About 5,000 years ago, people carved pictures into the rocks here in Narvik.\n\n" +
                "Nobody knows for sure why they made them.",
                new Vector3(1.8f, 4.6f, 1.12f), -8f), // classroom, teacher's desk
            new Note
            {
                name = "Note_GhostStories", style = Style.Handwritten, title = "History project:\nNarvik ghost stories",
                body = "<b>HANS</b> - a German soldier from the war. He is missing one foot. People say he still walks in the old bunkers.\n\n" +
                       "<b>SVARTA BJØRN</b> - cooked for the railway workers. She died at only 22. Nobody knows why.\n\n" +
                       "<b>THE WEDDING</b> - guests saw a strange creature hiding under a table. It was never found.",
                position = new Vector3(2.0f, 4.6f, 4.62f), yaw = 12f,
            },
            Fact(2, "The railway",
                "In 1902 the railway to Narvik was finished.\n\n" +
                "Trains still carry iron ore from the mines in Sweden to Narvik's harbour. From there, ships take it around the world.",
                new Vector3(7.6f, 4f, 14f), 75f), // corridor floor
            // Cafeteria.
            Fact(3, "Rombaksbotn",
                "Rombaksbotn was the village where the railway workers lived. Once, 500 people lived there.\n\n" +
                "When the railway was done in 1902, everyone left. Today it is a ghost town.",
                new Vector3(4.2f, 4.6f, 31.0f), 140f), // bistro table
            new Note
            {
                name = "Note_Newsletter", style = Style.Newsletter, title = "NIGHT GUARD QUITS",
                body = "Our night guard has quit after 20 years.\n\n" +
                       "\"When the lights go out, the doors lock by themselves,\" he said. \"Then I hear footsteps. " +
                       "Step... drag. Step... drag. Like someone with only one foot.\"\n\n" +
                       "He thinks it is Hans, the soldier from the bunkers.\n\n" +
                       "\"He is looking for his lost foot. Don't let him find you.\"",
                position = new Vector3(6.5f, 4.6f, 31.8f), yaw = 25f,
            },
            new Note
            {
                name = "Note_Diary", style = Style.Handwritten, title = "Dec 9, 23:58",
                body = "The lights went out. All the doors are locked.\n\n" +
                       "I heard it in the hallway. Step... drag.\n\n" +
                       "It's the polar night. The sun won't rise for weeks.\n\n" +
                       "Nobody is coming. I have to get out by myself.",
                position = new Vector3(4.25f, 4.6f, 32.85f), yaw = -30f,
            },
            Fact(4, "World War II",
                "In 1940, during World War II, Germany and the Allies fought big battles for Narvik.\n\n" +
                "Both sides wanted the iron ore that came through the harbour.",
                new Vector3(0.9f, 0.5f, 27.9f), 200f), // stairwell, middle landing
            // Entrance hall, on the way to the hammer parts.
            Fact(5, "Shipwrecks",
                "Many ships sank in the fjord during the battles of 1940.\n\n" +
                "The wrecks still lie on the bottom today. Divers come from far away to see them.",
                new Vector3(-17.8f, -2.2f, 9.9f), 100f), // long table
            new Note
            {
                name = "Note_Janitor", style = Style.Typed, title = "TO ANYONE LOCKED IN",
                body = "We bricked up the main door to keep <b>HIM</b> inside until the sun comes back.\n\n" +
                       "If you are reading this, you are locked in with him.\n\n" +
                       "I took the hammer apart so he can't use it. The <b>3 parts</b> are hidden in this hall.\n\n" +
                       "Put them together on the table and <b>break through the wall</b>.\n\n" +
                       "Be quick. Don't look behind you.",
                position = new Vector3(-10.15f, -2.4f, 22.3f), yaw = 70f,
            },
        };

        [MenuItem("UiT/Build Story Papers")]
        public static void Build()
        {
            Directory.CreateDirectory(k_TextureFolder);
            Directory.CreateDirectory(k_MaterialFolder);

            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont);
            var typed = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_TypeFont);
            var hand = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_HandFont);
            var outlineMaterial = FindHintsTool.OutlineMaterial();
            var rustle = AssetDatabase.LoadAssetAtPath<AudioClip>(k_RustlePath);

            var plain = SheetMaterial("Sheet_Plain", NewTexture(256, 362, (u, v) => Paperish(new Color(0.94f, 0.93f, 0.89f), u, v)));
            var notebook = SheetMaterial("Sheet_Notebook", NewTexture(256, 331, NotebookPage));
            var newsletter = SheetMaterial("Sheet_Newsletter", NewTexture(256, 362, NewsletterPage));
            var factCard = SheetMaterial("Sheet_FactCard", NewTexture(256, 363, FactCard));

            var existing = GameObject.Find("Story_Papers");
            if (existing != null)
                Undo.DestroyObjectImmediate(existing);
            var root = new GameObject("Story_Papers");
            Undo.RegisterCreatedObjectUndo(root, "Story papers");

            foreach (var note in k_Notes)
            {
                var size = note.style == Style.Handwritten ? k_Notebook : note.style == Style.Fact ? k_A5 : k_A4;
                var sheet = note.style == Style.Handwritten ? notebook : note.style == Style.Newsletter ? newsletter : note.style == Style.Fact ? factCard : plain;
                var paper = MakePaper(root.transform, note.name, size, sheet, outlineMaterial, rustle);
                Write(paper.transform, note, size, sans, typed, hand);
                Place(paper.transform, note.position, note.yaw);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"Placed {k_Notes.Length} story papers.");
        }

        /// <summary>
        /// Places one handwritten notebook note (used by other rooms' tools). The story papers' materials must
        /// exist, i.e. Build Story Papers has been run once.
        /// </summary>
        public static GameObject PlaceNote(Transform parent, string name, string title, string body, Vector3 above, float yaw)
        {
            var note = new Note { name = name, style = Style.Handwritten, title = title, body = body, position = above, yaw = yaw };
            var notebook = AssetDatabase.LoadAssetAtPath<Material>($"{k_MaterialFolder}/M_Sheet_Notebook.mat");
            var paper = MakePaper(parent, name, k_Notebook, notebook, FindHintsTool.OutlineMaterial(), AssetDatabase.LoadAssetAtPath<AudioClip>(k_RustlePath));
            Write(paper.transform, note, k_Notebook, AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont),
                AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_TypeFont), AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_HandFont));
            Place(paper.transform, above, yaw);
            return paper;
        }

        static GameObject MakePaper(Transform parent, string name, Vector2 size, Material material, Material outline, AudioClip rustle)
        {
            const float thickness = 0.002f;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);

            var sheet = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sheet.name = "Sheet";
            Object.DestroyImmediate(sheet.GetComponent<Collider>());
            sheet.transform.SetParent(go.transform, false);
            sheet.transform.localScale = new Vector3(size.x, size.y, thickness);
            var renderer = sheet.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;

            var box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(size.x, size.y, 0.006f);

            var body = go.AddComponent<Rigidbody>();
            body.mass = 0.03f;
            body.linearDamping = 3f; // drifts down when dropped
            body.angularDamping = 3f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            // Held by its bottom edge, so the page rises above the hand.
            var grip = new GameObject("Grip Point").transform;
            grip.SetParent(go.transform, false);
            grip.localPosition = new Vector3(0f, -size.y * 0.5f - 0.015f, 0f);

            var grab = go.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.attachTransform = grip;
            grab.attachEaseInTime = 0.3f;
            grab.trackRotation = false;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = false;

            var readable = go.AddComponent<ReadablePaper>();
            var so = new SerializedObject(readable);
            so.FindProperty("m_Sheet").objectReferenceValue = renderer;
            so.FindProperty("m_PickUpClip").objectReferenceValue = rustle;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The outline is a box the size of the sheet, a little thicker so it shows from the side.
            var outlineMesh = FindHintsTool.SmoothBox(new Vector3(size.x, size.y, 0.004f), $"{k_MeshFolder}/Paper_{Mathf.RoundToInt(size.x * 1000)}x{Mathf.RoundToInt(size.y * 1000)}.asset");
            var outlineRenderer = FindHintsTool.MakeOutline(go.transform, outlineMesh, outline);
            var findable = go.AddComponent<Findable>();
            var fso = new SerializedObject(findable);
            FindHintsTool.SetOutlines(fso, new System.Collections.Generic.List<Renderer> { outlineRenderer });
            fso.FindProperty("m_DoneOnceGrabbed").boolValue = true;
            fso.FindProperty("m_BeamShare").floatValue = 0.6f;
            fso.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        // Writing on the -Z face, in metres; the paper's own transform is unscaled.
        static void Write(Transform paper, Note note, Vector2 size, TMP_FontAsset sans, TMP_FontAsset typed, TMP_FontAsset hand)
        {
            var margin = note.style == Style.Handwritten ? new Vector4(0.028f, 0.014f, 0.016f, 0.016f) : new Vector4(0.017f, 0.017f, 0.017f, 0.017f);
            var top = size.y * 0.5f - margin.y;
            var width = size.x - margin.x - margin.z;

            float titleHeight;
            Color titleColor;
            TMP_FontAsset titleFont;
            switch (note.style)
            {
                case Style.Handwritten:
                    titleHeight = note.title.Contains("\n") ? 0.042f : 0.026f;
                    titleColor = k_BlueInk;
                    titleFont = hand;
                    break;
                case Style.Newsletter:
                    top -= 0.045f; // under the printed masthead
                    titleHeight = 0.03f;
                    titleColor = k_Ink;
                    titleFont = typed;
                    break;
                case Style.Fact:
                    titleHeight = 0.02f;
                    titleColor = new Color(0.03f, 0.32f, 0.38f);
                    titleFont = typed;
                    break;
                default:
                    titleHeight = 0.026f;
                    titleColor = note.name == "Note_Janitor" ? k_RedInk : k_Ink;
                    titleFont = typed;
                    break;
            }

            var left = -size.x * 0.5f + margin.x;
            Text(paper, "Title", titleFont, note.title, titleColor, new Rect(left, top - titleHeight, width, titleHeight), 0.06f, 0.3f, TextAlignmentOptions.TopLeft);
            var bodyTop = top - titleHeight - 0.008f;
            var bodyBottom = -size.y * 0.5f + margin.w;
            var bodyFont = sans;
            var bodyColor = note.style == Style.Handwritten ? k_BlueInk : k_Ink;
            Text(paper, "Body", bodyFont, note.body, bodyColor, new Rect(left, bodyBottom, width, bodyTop - bodyBottom), 0.04f, 0.16f, TextAlignmentOptions.TopLeft);

            if (note.style == Style.Newsletter)
                Text(paper, "Masthead", typed, "CAMPUS NEWS  -  UiT NARVIK", new Color(0.95f, 0.95f, 0.95f),
                    new Rect(left, size.y * 0.5f - 0.031f, width, 0.02f), 0.04f, 0.1f, TextAlignmentOptions.Left);
        }

        static void Text(Transform parent, string name, TMP_FontAsset font, string value, Color color, Rect rect, float min, float max, TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = rect.size;
            rt.localPosition = new Vector3(rect.center.x, rect.center.y, -0.0012f);
            rt.localRotation = Quaternion.identity;
            // Paragraphs get a small gap instead of a whole empty line, leaving more room for bigger text.
            value = value.Replace("\n\n", "\n");
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            text.text = value;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.enableAutoSizing = false;
            text.lineSpacing = -6f;
            text.paragraphSpacing = 28f;
            text.overflowMode = TextOverflowModes.Overflow;
            // The largest size that fits the box (TMP's auto size doesn't settle in the editor).
            float lo = min, hi = max;
            for (var i = 0; i < 14; i++)
            {
                var mid = (lo + hi) * 0.5f;
                text.fontSize = mid;
                text.ForceMeshUpdate(true, true);
                var used = text.GetRenderedValues(false);
                var widest = text.textInfo.lineCount > 0 && !text.isTextOverflowing;
                if (widest && used.y <= rect.height && !HasBrokenWord(text))
                    lo = mid;
                else
                    hi = mid;
            }
            text.fontSize = lo;
            text.ForceMeshUpdate();
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // A single word too long for the line gets split mid-word; treat that as not fitting.
        static bool HasBrokenWord(TMP_Text text)
        {
            var info = text.textInfo;
            for (var i = 0; i < info.lineCount - 1; i++)
            {
                var last = info.lineInfo[i].lastCharacterIndex;
                if (last + 1 >= info.characterCount)
                    continue;
                var a = info.characterInfo[last].character;
                var b = info.characterInfo[last + 1].character;
                if (char.IsLetterOrDigit(a) && char.IsLetterOrDigit(b))
                    return true;
            }
            return false;
        }

        // Lay the paper flat, written side up, on whatever is under the point.
        static void Place(Transform paper, Vector3 above, float yaw)
        {
            // The highest surface under the point: colliders, or the top of a renderer (some tables have no collider).
            var y = float.NegativeInfinity;
            if (Physics.Raycast(above, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                y = hit.point.y;
            foreach (var renderer in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (renderer.transform.IsChildOf(paper) || renderer.GetComponent<TMP_Text>() != null || renderer.name == "Find Outline")
                    continue;
                var b = renderer.bounds;
                if (b.max.y < above.y && b.max.y > y && b.size.y < 2f
                    && above.x > b.min.x && above.x < b.max.x && above.z > b.min.z && above.z < b.max.z)
                    y = b.max.y;
            }
            if (float.IsNegativeInfinity(y))
            {
                Debug.LogWarning($"{paper.name}: nothing under {above}.");
                y = above.y - 1f;
            }
            paper.position = new Vector3(above.x, y + 0.0035f, above.z);
            // -Z (the written side) up, the top of the page pointing along the yaw.
            paper.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.LookRotation(Vector3.down, Vector3.forward);
        }

        // ---------------------------------------------------------------- materials and pictures

        static Material SheetMaterial(string name, Texture2D texture)
        {
            var texPath = $"{k_TextureFolder}/{name}.png";
            File.WriteAllBytes(texPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texPath);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.anisoLevel = 4;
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
            mat.SetFloat("_Smoothness", 0.12f);
            mat.SetFloat("_Metallic", 0f);
            // Emission is driven per sheet while it's held, so it can be read in the dark.
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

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

        // The cube's -Z face shows the texture turned half a turn, so pictures are drawn with u and v flipped.
        static Color NotebookPage(float u, float v)
        {
            u = 1f - u;
            v = 1f - v;
            var c = new Color(0.95f, 0.93f, 0.85f);
            // Faint blue lines and a red margin.
            var line = Mathf.Abs(Mathf.Repeat(v * 22f, 1f) - 0.5f) > 0.47f && v < 0.94f;
            if (line)
                c = Color.Lerp(c, new Color(0.55f, 0.68f, 0.85f), 0.45f);
            if (Mathf.Abs(u - 0.13f) < 0.004f)
                c = Color.Lerp(c, new Color(0.85f, 0.35f, 0.35f), 0.6f);
            // Torn-off perforation along the top.
            if (v > 0.985f && Mathf.Repeat(u * 40f, 1f) < 0.4f)
                c *= 0.85f;
            return Paperish(c, u, v);
        }

        // A handout card with a UiT teal stripe down the left edge.
        static Color FactCard(float u, float v)
        {
            u = 1f - u;
            v = 1f - v;
            var c = new Color(0.94f, 0.93f, 0.89f);
            if (u < 0.045f)
                c = new Color(0.03f, 0.3f, 0.36f);
            return Paperish(c, u, v);
        }

        static Color NewsletterPage(float u, float v)
        {
            u = 1f - u;
            v = 1f - v;
            var c = new Color(0.93f, 0.92f, 0.88f);
            if (v > 0.9f && v < 0.965f && u > 0.07f && u < 0.93f)
                c = new Color(0.03f, 0.3f, 0.36f); // masthead band in UiT teal
            if (v > 0.885f && v < 0.888f && u > 0.07f && u < 0.93f)
                c = new Color(0.2f, 0.2f, 0.2f);
            return Paperish(c, u, v);
        }

        static Color Paperish(Color c, float u, float v)
        {
            var grain = Mathf.PerlinNoise(u * 60f, v * 60f) * 0.04f + Mathf.PerlinNoise(u * 7f + 3f, v * 7f) * 0.05f;
            var edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
            var shade = 1f - grain - Mathf.Clamp01(0.04f - edge) * 2f;
            return new Color(c.r * shade, c.g * shade, c.b * shade, 1f);
        }
    }
}
