using System;
using System.IO;
using TMPro;
using UiTEscapeRoom.Interactables;
using UnityEditor;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Builds what the classroom computers show: desktop pictures drawn into textures (wallpaper, taskbar, icons,
    /// app windows), screen materials on the "UiT/Monitor Screen" shader, and the live text laid out inside the
    /// app windows. Run it again after changing a layout; it rebuilds everything it owns.
    /// </summary>
    public static class ScreenContentTool
    {
        const string k_TextureFolder = "Assets/Textures/Screens";
        const string k_MaterialFolder = "Assets/Materials";
        const string k_MonoFont = "Assets/Fonts/IBMPlexMono-Regular SDF.asset";
        const string k_MonoBoldFont = "Assets/Fonts/IBMPlexMono-SemiBold SDF.asset";
        const string k_TerminalFont = "Assets/Fonts/VT323-Regular SDF.asset";

        // Picture size in texels, and the screen surface it covers in the monitor's local space (metres).
        const int k_Width = 1024;
        const int k_Height = 576;
        static readonly Vector2 k_ScreenSize = new Vector2(0.52f, 0.30f);

        // Layouts, in picture pixels from the bottom-left.
        static readonly RectInt k_NotepadWindow = new RectInt(250, 96, 660, 400);
        static readonly RectInt k_MailWindow = new RectInt(200, 84, 740, 430);
        const int k_TitleBar = 34;
        const int k_MenuBar = 26;
        const int k_StatusBar = 24;
        const int k_Taskbar = 44;
        const int k_MailSidebar = 190;

        enum Layout { Notepad, Mail, Error }

        [MenuItem("UiT/Build Computer Screens")]
        public static void Build()
        {
            Directory.CreateDirectory(k_TextureFolder);

            var notepad = SaveTexture("Screen_Notepad", DrawDesktop(Layout.Notepad));
            var mail = SaveTexture("Screen_Mail", DrawDesktop(Layout.Mail));
            var error = SaveTexture("Screen_Error", DrawError());

            var notepadMat = ScreenMaterial("Monitor_Screen_Notepad", notepad, 1.15f);
            var mailMat = ScreenMaterial("Monitor_Screen_Mail", mail, 1.15f);
            var errorMat = ScreenMaterial("Monitor_Screen_Error", error, 1.0f);
            var offMat = ScreenMaterial("Monitor_Screen_Off", null, 0f);
            offMat.SetFloat("_Power", 0f);

            foreach (var monitor in UnityEngine.Object.FindObjectsByType<Monitor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var so = new SerializedObject(monitor);
                var text = so.FindProperty("m_ScreenText").objectReferenceValue as TMP_Text;
                var display = so.FindProperty("m_DisplayText").stringValue;
                // The code digits read as a note someone left for themselves.
                var digit = System.Text.RegularExpressions.Regex.Match(display, @"DIGIT\s*(\d)\s*:\s*(\d)");
                if (digit.Success)
                {
                    display = $"door code\n\ndigit {digit.Groups[1].Value} = {digit.Groups[2].Value}";
                    so.FindProperty("m_DisplayText").stringValue = display;
                }
                if (display.Contains("MESSAGES"))
                {
                    display = "No new messages";
                    so.FindProperty("m_DisplayText").stringValue = display;
                }
                var layout = display.Contains("ERROR") ? Layout.Error : display.Contains("messages") ? Layout.Mail : Layout.Notepad;

                so.FindProperty("m_ScreenOnMaterial").objectReferenceValue =
                    layout == Layout.Error ? errorMat : layout == Layout.Mail ? mailMat : notepadMat;
                so.FindProperty("m_ScreenOffMaterial").objectReferenceValue = offMat;
                so.ApplyModifiedProperties();

                if (text != null)
                    LayoutText(text, layout);
                EditorUtility.SetDirty(monitor);
            }

            // Decorative monitors share the same glass.
            foreach (var renderer in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (renderer.name == "Screen" && renderer.GetComponentInParent<Monitor>() == null &&
                    renderer.sharedMaterial != null && renderer.sharedMaterial.name.StartsWith("Monitor_Screen"))
                {
                    Undo.RecordObject(renderer, "Screen glass");
                    renderer.sharedMaterial = offMat;
                }
            }

            AssetDatabase.SaveAssets();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        }

        // ---------------------------------------------------------------- materials and text

        static Material ScreenMaterial(string name, Texture2D picture, float brightness)
        {
            var path = $"{k_MaterialFolder}/{name}.mat";
            var shader = Shader.Find("UiT/Monitor Screen");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetTexture("_BaseMap", picture);
            mat.SetFloat("_Brightness", brightness);
            mat.SetFloat("_Power", 1f);
            mat.SetVector("_ScreenRect", new Vector4(-0.26f, 0.235f, 0.52f, 0.30f));
            mat.SetVector("_PixelGrid", new Vector4(k_Width * 0.5f, k_Height * 0.5f, 0, 0));
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Places the live text inside the app window and adds the fixed labels (title, menus, clock) as children,
        // so they switch on and off with it.
        static void LayoutText(TMP_Text text, Layout layout)
        {
            Undo.RegisterFullObjectHierarchyUndo(text.gameObject, "Screen text");
            for (var i = text.transform.childCount - 1; i >= 0; i--)
                Undo.DestroyObjectImmediate(text.transform.GetChild(i).gameObject);

            var mono = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_MonoFont);
            var monoBold = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_MonoBoldFont);
            var terminal = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_TerminalFont);
            var muted = new Color(0.62f, 0.66f, 0.72f);
            var faint = new Color(0.42f, 0.45f, 0.5f);

            // The text object is centred on the screen; everything is placed from picture pixels.
            var rect = (RectTransform)text.transform;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.enableAutoSizing = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.fontStyle = FontStyles.Normal;
            text.characterSpacing = 0;
            text.lineSpacing = 0;

            if (layout == Layout.Error)
            {
                Place(rect, new RectInt(90, 170, 860, 210));
                text.font = terminal;
                text.fontSize = 0.55f;
                text.alignment = TextAlignmentOptions.TopLeft;
                text.color = new Color(0.93f, 0.95f, 1f);

                var white = new Color(0.86f, 0.9f, 1f);
                Label(text, "Sad", ":(", terminal, 0.85f, white, new RectInt(90, 386, 400, 150), TextAlignmentOptions.TopLeft);
                Label(text, "Detail", "LAB-PC11 ran into a problem and needs to restart.", terminal, 0.27f, white,
                    new RectInt(90, 110, 860, 50), TextAlignmentOptions.TopLeft);
                Label(text, "Progress", "Collecting error info...  34% complete", terminal, 0.24f, white,
                    new RectInt(90, 60, 860, 40), TextAlignmentOptions.TopLeft);
                return;
            }

            var window = layout == Layout.Mail ? k_MailWindow : k_NotepadWindow;
            // The live text is placed first: the labels are its children and are positioned relative to it.
            Place(rect, layout == Layout.Notepad
                ? new RectInt(window.x + 64, window.y + k_StatusBar + 40, window.width - 90, 250)
                : new RectInt(window.x + k_MailSidebar, window.y + 70, window.width - k_MailSidebar, 120));
            var title = new RectInt(window.x + 44, window.yMax - k_TitleBar, window.width - 180, k_TitleBar);
            Label(text, "Title", layout == Layout.Mail ? "Mail - Inbox" : "remember.txt - Notes", mono, 0.17f, muted, title, TextAlignmentOptions.MidlineLeft);
            Label(text, "Clock", "03:14", mono, 0.17f, muted, new RectInt(k_Width - 110, 0, 96, k_Taskbar), TextAlignmentOptions.MidlineRight);

            if (layout == Layout.Notepad)
            {
                var menu = new RectInt(window.x + 14, window.yMax - k_TitleBar - k_MenuBar, window.width - 28, k_MenuBar);
                Label(text, "Menu", "File   Edit   View", mono, 0.13f, faint, menu, TextAlignmentOptions.MidlineLeft);
                var status = new RectInt(window.x + 14, window.y, window.width - 28, k_StatusBar);
                Label(text, "Status", "Ln 3, Col 12        UTF-8", mono, 0.12f, faint, status, TextAlignmentOptions.MidlineRight);
                Label(text, "Gutter", "1\n2\n3", mono, 0.24f, faint,
                    new RectInt(window.x + 6, window.y + k_StatusBar + 40, 40, 250), TextAlignmentOptions.TopRight).lineSpacing = 18;

                text.font = mono;
                text.fontSize = 0.24f;
                text.alignment = TextAlignmentOptions.TopLeft;
                text.color = new Color(0.86f, 0.88f, 0.9f);
                text.lineSpacing = 18;
            }
            else
            {
                var side = new RectInt(window.x + 26, window.y + 20, k_MailSidebar - 30, window.height - k_TitleBar - 40);
                Label(text, "Folders", "Inbox\nSent\nDrafts\nTrash", mono, 0.15f, muted, side, TextAlignmentOptions.TopLeft)
                    .lineSpacing = 62;

                text.font = monoBold;
                text.fontSize = 0.26f;
                text.alignment = TextAlignmentOptions.Center;
                text.color = new Color(0.78f, 0.81f, 0.86f);
                Label(text, "Sub", "You're all caught up.", mono, 0.14f, faint,
                    new RectInt(window.x + k_MailSidebar, window.y + 40, window.width - k_MailSidebar, 40), TextAlignmentOptions.Center);
            }
        }

        static TMP_Text Label(TMP_Text parent, string name, string value, TMP_FontAsset font, float size, Color color, RectInt pixels,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Screen label");
            go.transform.SetParent(parent.transform, false);
            go.layer = parent.gameObject.layer;
            var label = go.AddComponent<TextMeshPro>();
            label.font = font;
            label.text = value;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Overflow;
            Place((RectTransform)go.transform, pixels, (RectTransform)parent.transform);
            return label;
        }

        // Positions a text rect over the given picture pixels. The screen centre is the parent text's origin.
        static void Place(RectTransform rect, RectInt pixels, RectTransform relativeTo = null)
        {
            var size = new Vector2(pixels.width / (float)k_Width * k_ScreenSize.x, pixels.height / (float)k_Height * k_ScreenSize.y);
            var centre = new Vector2((pixels.center.x / k_Width - 0.5f) * k_ScreenSize.x, (pixels.center.y / k_Height - 0.5f) * k_ScreenSize.y);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            if (relativeTo == null)
            {
                rect.localPosition = new Vector3(centre.x, 0.385f + centre.y, -0.0005f);
            }
            else
            {
                // Children sit relative to the parent text, which itself may have moved off the screen centre.
                var parentCentre = new Vector2(relativeTo.localPosition.x, relativeTo.localPosition.y - 0.385f);
                rect.localPosition = new Vector3(centre.x - parentCentre.x, centre.y - parentCentre.y, 0);
            }
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
        }

        // ---------------------------------------------------------------- pictures

        static Texture2D SaveTexture(string name, Painter painter)
        {
            var path = $"{k_TextureFolder}/{name}.png";
            File.WriteAllBytes(path, painter.ToTexture().EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Painter DrawDesktop(Layout layout)
        {
            var p = new Painter(k_Width, k_Height);
            DrawWallpaper(p);
            DrawDesktopIcons(p);
            DrawTaskbar(p, layout);
            if (layout == Layout.Notepad)
                DrawNotepad(p, k_NotepadWindow);
            else
                DrawMail(p, k_MailWindow);
            return p;
        }

        // Night sky with an aurora over a dark mountain ridge, like the view over Narvik.
        static void DrawWallpaper(Painter p)
        {
            var rng = new System.Random(7);
            var top = new Color(0.015f, 0.025f, 0.06f);
            var horizon = new Color(0.04f, 0.09f, 0.13f);
            for (var y = 0; y < p.height; y++)
            {
                var t = y / (float)p.height;
                for (var x = 0; x < p.width; x++)
                    p.Set(x, y, Color.Lerp(horizon, top, Mathf.SmoothStep(0.15f, 1f, t)));
            }

            for (var i = 0; i < 160; i++)
            {
                var x = rng.Next(p.width);
                var y = rng.Next(p.height / 3, p.height);
                var b = 0.25f + (float)rng.NextDouble() * 0.5f;
                p.Blend(x, y, new Color(0.85f, 0.9f, 1f), b);
            }

            // Aurora: curtains with a bright lower edge that fade upwards.
            var green = new Color(0.2f, 0.95f, 0.55f);
            var teal = new Color(0.15f, 0.55f, 0.75f);
            for (var x = 0; x < p.width; x++)
            {
                var u = x / (float)p.width;
                for (var band = 0; band < 2; band++)
                {
                    var edge = p.height * (band == 0
                        ? 0.42f + 0.09f * Mathf.Sin(u * 5.2f + 0.6f) + 0.025f * Mathf.Sin(u * 17f)
                        : 0.58f + 0.07f * Mathf.Sin(u * 3.4f + 2.1f) + 0.02f * Mathf.Sin(u * 23f + 1f));
                    var strength = (band == 0 ? 0.55f : 0.3f) * (0.6f + 0.4f * Mathf.Sin(u * 9f + band * 2f));
                    var curtain = 0.75f + 0.25f * Mathf.Sin(u * 140f + Mathf.Sin(u * 13f) * 6f);
                    for (var y = (int)edge - 6; y < Mathf.Min(p.height, (int)edge + 220); y++)
                    {
                        var d = (y - edge) / 220f;
                        if (y < 0) continue;
                        var fall = d < 0 ? Mathf.Exp(d * 60f) : Mathf.Exp(-d * 3.2f);
                        var colour = Color.Lerp(green, teal, Mathf.Clamp01(d * 1.6f));
                        p.Add(x, y, colour * (fall * strength * curtain * 0.55f));
                    }
                }
            }

            // Two mountain ridges.
            var far = new Color(0.03f, 0.05f, 0.075f);
            var near = new Color(0.012f, 0.018f, 0.028f);
            for (var x = 0; x < p.width; x++)
            {
                var u = x / (float)p.width;
                var ridgeFar = p.height * (0.2f + 0.08f * Mathf.Sin(u * 4f + 1f) + 0.05f * Mathf.Abs(Mathf.Sin(u * 11f)) + 0.015f * Mathf.Sin(u * 37f));
                var ridgeNear = p.height * (0.13f + 0.07f * Mathf.Sin(u * 2.6f + 3.4f) + 0.02f * Mathf.Sin(u * 19f));
                for (var y = 0; y < ridgeFar; y++)
                    p.Set(x, y, y < ridgeNear ? near : far);
                // A thin snow line on the far ridge.
                p.Blend(x, (int)ridgeFar, new Color(0.3f, 0.38f, 0.45f), 0.4f);
            }

            // A few lit windows in the town below.
            for (var i = 0; i < 28; i++)
            {
                var x = rng.Next(40, p.width - 40);
                var y = rng.Next(k_Taskbar + 4, k_Taskbar + 40);
                p.Blend(x, y, new Color(1f, 0.75f, 0.4f), 0.5f + (float)rng.NextDouble() * 0.4f);
            }
        }

        static void DrawDesktopIcons(Painter p)
        {
            const int size = 46;
            var x = 26;
            var y = p.height - 26 - size;
            var spacing = 78;

            // Folder.
            p.RoundRect(x + 2, y + 6, x + size - 2, y + size - 10, 4, new Color(0.93f, 0.68f, 0.28f));
            p.RoundRect(x + 2, y + size - 14, x + 20, y + size - 6, 3, new Color(0.85f, 0.58f, 0.2f));
            p.RoundRect(x + 2, y + 6, x + size - 2, y + size - 16, 4, new Color(0.98f, 0.76f, 0.35f));
            y -= spacing;

            // Document.
            p.RoundRect(x + 8, y + 2, x + size - 8, y + size - 2, 3, new Color(0.9f, 0.92f, 0.95f));
            for (var i = 0; i < 4; i++)
                p.FillRect(x + 14, y + size - 14 - i * 7, x + size - 14, y + size - 12 - i * 7, new Color(0.55f, 0.6f, 0.68f));
            y -= spacing;

            // Terminal.
            p.RoundRect(x + 2, y + 6, x + size - 2, y + size - 6, 5, new Color(0.08f, 0.09f, 0.11f));
            p.RoundRect(x + 2, y + size - 12, x + size - 2, y + size - 6, 5, new Color(0.25f, 0.27f, 0.32f));
            p.Line(x + 10, y + 26, x + 17, y + 20, 2, new Color(0.4f, 0.95f, 0.6f));
            p.Line(x + 10, y + 14, x + 17, y + 20, 2, new Color(0.4f, 0.95f, 0.6f));
            p.FillRect(x + 20, y + 12, x + 30, y + 14, new Color(0.4f, 0.95f, 0.6f));
            y -= spacing;

            // Recycle bin.
            p.RoundRect(x + 11, y + 4, x + size - 11, y + size - 12, 3, new Color(0.6f, 0.65f, 0.72f));
            p.RoundRect(x + 8, y + size - 12, x + size - 8, y + size - 7, 2, new Color(0.72f, 0.77f, 0.83f));
            for (var i = 0; i < 3; i++)
                p.FillRect(x + 17 + i * 5, y + 9, x + 18 + i * 5, y + size - 17, new Color(0.42f, 0.46f, 0.52f));
        }

        static void DrawTaskbar(Painter p, Layout layout)
        {
            p.FillRect(0, 0, p.width, k_Taskbar, new Color(0.05f, 0.06f, 0.075f), 0.92f);
            p.FillRect(0, k_Taskbar - 1, p.width, k_Taskbar, new Color(0.3f, 0.34f, 0.4f), 0.4f);

            // Start button and search field.
            p.Circle(28, k_Taskbar / 2, 12, new Color(0.35f, 0.75f, 0.95f));
            p.Circle(28, k_Taskbar / 2, 6, new Color(0.05f, 0.06f, 0.075f));
            p.RoundRect(52, 10, 230, k_Taskbar - 10, 12, new Color(0.13f, 0.15f, 0.18f));
            p.Circle(68, k_Taskbar / 2, 5, new Color(0.5f, 0.55f, 0.6f));
            p.Circle(68, k_Taskbar / 2, 3, new Color(0.13f, 0.15f, 0.18f));

            // Pinned apps, the open one underlined.
            var apps = new[] { new Color(0.98f, 0.76f, 0.35f), new Color(0.3f, 0.6f, 0.95f), new Color(0.35f, 0.8f, 0.75f), new Color(0.88f, 0.9f, 0.93f) };
            var active = layout == Layout.Mail ? 2 : 3;
            for (var i = 0; i < apps.Length; i++)
            {
                var cx = 270 + i * 46;
                if (i == active)
                {
                    p.RoundRect(cx - 18, 5, cx + 18, k_Taskbar - 5, 6, new Color(1f, 1f, 1f), 0.08f);
                    p.RoundRect(cx - 8, 3, cx + 8, 6, 2, new Color(0.35f, 0.75f, 0.95f));
                }
                p.RoundRect(cx - 11, 11, cx + 11, k_Taskbar - 11, 5, apps[i]);
            }

            // Tray: network and volume.
            var tray = new Color(0.62f, 0.66f, 0.72f);
            var tx = p.width - 160;
            for (var i = 0; i < 4; i++)
                p.FillRect(tx + i * 5, 14, tx + i * 5 + 3, 18 + i * 4, tray);
            p.FillRect(tx + 34, 18, tx + 39, 26, tray);
            p.Line(tx + 39, 18, tx + 46, 13, 2, tray);
            p.Line(tx + 39, 26, tx + 46, 31, 2, tray);
        }

        static void DrawWindowFrame(Painter p, RectInt w)
        {
            p.Shadow(w.x, w.y, w.xMax, w.yMax, 8, 22, 0.55f);
            p.RoundRect(w.x, w.y, w.xMax, w.yMax, 8, new Color(0.11f, 0.115f, 0.13f));
            p.RoundRect(w.x, w.yMax - k_TitleBar, w.xMax, w.yMax, 8, new Color(0.15f, 0.16f, 0.18f));
            p.FillRect(w.x, w.yMax - k_TitleBar, w.xMax, w.yMax - k_TitleBar + 8, new Color(0.15f, 0.16f, 0.18f));
            p.FillRect(w.x, w.yMax - k_TitleBar - 1, w.xMax, w.yMax - k_TitleBar, new Color(0f, 0f, 0f), 0.4f);

            // Minimise, maximise, close.
            var cy = w.yMax - k_TitleBar / 2;
            var glyph = new Color(0.7f, 0.73f, 0.78f);
            var cx = w.xMax - 24;
            p.Line(cx - 6, cy - 6, cx + 6, cy + 6, 1.6f, glyph);
            p.Line(cx - 6, cy + 6, cx + 6, cy - 6, 1.6f, glyph);
            cx -= 46;
            p.Outline(cx - 6, cy - 6, cx + 6, cy + 6, 1.5f, glyph);
            cx -= 46;
            p.FillRect(cx - 6, cy - 1, cx + 6, cy + 1, glyph);

            // Outline so the window separates from the wallpaper.
            p.Outline(w.x, w.y, w.xMax, w.yMax, 1, new Color(0.35f, 0.38f, 0.44f), 0.6f);
        }

        static void DrawNotepad(Painter p, RectInt w)
        {
            DrawWindowFrame(p, w);
            var cy = w.yMax - k_TitleBar / 2;
            p.RoundRect(w.x + 12, cy - 9, w.x + 28, cy + 9, 2, new Color(0.88f, 0.9f, 0.93f));
            p.FillRect(w.x + 15, cy + 2, w.x + 25, cy + 3, new Color(0.45f, 0.5f, 0.58f));
            p.FillRect(w.x + 15, cy - 3, w.x + 25, cy - 2, new Color(0.45f, 0.5f, 0.58f));

            var menuTop = w.yMax - k_TitleBar;
            p.FillRect(w.x + 1, menuTop - k_MenuBar, w.xMax - 1, menuTop, new Color(0.13f, 0.135f, 0.15f));
            p.FillRect(w.x + 1, w.y + 1, w.xMax - 1, w.y + k_StatusBar, new Color(0.13f, 0.135f, 0.15f));
            p.FillRect(w.x + 1, w.y + k_StatusBar, w.x + 52, menuTop - k_MenuBar, new Color(0.095f, 0.1f, 0.11f));
        }

        static void DrawMail(Painter p, RectInt w)
        {
            DrawWindowFrame(p, w);
            var cy = w.yMax - k_TitleBar / 2;
            p.RoundRect(w.x + 12, cy - 8, w.x + 30, cy + 8, 3, new Color(0.35f, 0.8f, 0.75f));
            p.Line(w.x + 13, cy + 6, w.x + 21, cy, 1.5f, new Color(0.1f, 0.3f, 0.3f));
            p.Line(w.x + 29, cy + 6, w.x + 21, cy, 1.5f, new Color(0.1f, 0.3f, 0.3f));

            var top = w.yMax - k_TitleBar;
            p.FillRect(w.x + 1, w.y + 1, w.x + k_MailSidebar, top, new Color(0.09f, 0.095f, 0.105f));
            p.RoundRect(w.x + 10, top - 50, w.x + k_MailSidebar - 10, top - 14, 5, new Color(0.35f, 0.75f, 0.95f), 0.18f);
            p.FillRect(w.x + 10, top - 46, w.x + 13, top - 18, new Color(0.35f, 0.75f, 0.95f));

            // Search bar across the message list.
            p.RoundRect(w.x + k_MailSidebar + 20, top - 46, w.xMax - 20, top - 14, 8, new Color(0.15f, 0.16f, 0.18f));

            // Empty-inbox illustration: an open envelope.
            var ex = w.x + k_MailSidebar + (w.width - k_MailSidebar) / 2;
            var ey = w.y + 250;
            var line = new Color(0.42f, 0.46f, 0.52f);
            p.Outline(ex - 50, ey - 32, ex + 50, ey + 32, 2.5f, line);
            p.Line(ex - 50, ey + 32, ex, ey - 4, 2.5f, line);
            p.Line(ex + 50, ey + 32, ex, ey - 4, 2.5f, line);
        }

        static Painter DrawError()
        {
            var p = new Painter(k_Width, k_Height);
            var top = new Color(0.04f, 0.27f, 0.6f);
            var bottom = new Color(0.03f, 0.2f, 0.48f);
            for (var y = 0; y < p.height; y++)
            for (var x = 0; x < p.width; x++)
                p.Set(x, y, Color.Lerp(bottom, top, y / (float)p.height));

            // Progress bar under the text.
            p.Outline(90, 30, 470, 44, 1.5f, new Color(0.75f, 0.82f, 0.95f), 0.8f);
            p.FillRect(93, 33, 93 + (int)(374 * 0.34f), 41, new Color(0.85f, 0.9f, 1f), 0.85f);
            return p;
        }

        // ---------------------------------------------------------------- drawing

        sealed class Painter
        {
            public readonly int width;
            public readonly int height;
            readonly Color[] m_Pixels;

            public Painter(int width, int height)
            {
                this.width = width;
                this.height = height;
                m_Pixels = new Color[width * height];
            }

            public Texture2D ToTexture()
            {
                var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
                tex.SetPixels(m_Pixels);
                tex.Apply();
                return tex;
            }

            public void Set(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) return;
                c.a = 1;
                m_Pixels[y * width + x] = c;
            }

            public void Blend(int x, int y, Color c, float a)
            {
                if (x < 0 || y < 0 || x >= width || y >= height || a <= 0) return;
                var i = y * width + x;
                var o = Color.Lerp(m_Pixels[i], c, Mathf.Clamp01(a));
                o.a = 1;
                m_Pixels[i] = o;
            }

            public void Add(int x, int y, Color c)
            {
                if (x < 0 || y < 0 || x >= width || y >= height) return;
                var i = y * width + x;
                var o = m_Pixels[i] + c;
                o.a = 1;
                m_Pixels[i] = o;
            }

            // Paints a shape given by a signed distance (negative inside), anti-aliased over one pixel.
            void Paint(float x0, float y0, float x1, float y1, Func<float, float, float> sdf, Color c, float alpha, float soft = 1f)
            {
                for (var y = Mathf.FloorToInt(y0 - soft - 1); y <= Mathf.CeilToInt(y1 + soft + 1); y++)
                for (var x = Mathf.FloorToInt(x0 - soft - 1); x <= Mathf.CeilToInt(x1 + soft + 1); x++)
                {
                    var d = sdf(x + 0.5f, y + 0.5f);
                    var coverage = Mathf.Clamp01(0.5f - d / soft);
                    if (coverage > 0)
                        Blend(x, y, c, coverage * alpha);
                }
            }

            static float BoxDistance(float px, float py, float x0, float y0, float x1, float y1, float r)
            {
                var cx = (x0 + x1) * 0.5f;
                var cy = (y0 + y1) * 0.5f;
                var hx = (x1 - x0) * 0.5f - r;
                var hy = (y1 - y0) * 0.5f - r;
                var qx = Mathf.Abs(px - cx) - hx;
                var qy = Mathf.Abs(py - cy) - hy;
                var outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                return outside + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
            }

            public void FillRect(int x0, int y0, int x1, int y1, Color c, float alpha = 1f)
            {
                for (var y = y0; y < y1; y++)
                for (var x = x0; x < x1; x++)
                    Blend(x, y, c, alpha);
            }

            public void RoundRect(float x0, float y0, float x1, float y1, float r, Color c, float alpha = 1f) =>
                Paint(x0, y0, x1, y1, (x, y) => BoxDistance(x, y, x0, y0, x1, y1, r), c, alpha);

            public void Outline(float x0, float y0, float x1, float y1, float thickness, Color c, float alpha = 1f) =>
                Paint(x0, y0, x1, y1, (x, y) => Mathf.Abs(BoxDistance(x, y, x0, y0, x1, y1, 0)) - thickness * 0.5f, c, alpha);

            public void Shadow(float x0, float y0, float x1, float y1, float r, float blur, float alpha) =>
                Paint(x0 - blur, y0 - blur * 1.4f, x1 + blur, y1 + blur, (x, y) => BoxDistance(x, y + blur * 0.4f, x0, y0, x1, y1, r),
                    Color.black, alpha, blur);

            public void Circle(float cx, float cy, float r, Color c, float alpha = 1f) =>
                Paint(cx - r, cy - r, cx + r, cy + r, (x, y) => new Vector2(x - cx, y - cy).magnitude - r, c, alpha);

            public void Line(float ax, float ay, float bx, float by, float thickness, Color c, float alpha = 1f)
            {
                var a = new Vector2(ax, ay);
                var ab = new Vector2(bx, by) - a;
                Paint(Mathf.Min(ax, bx) - thickness, Mathf.Min(ay, by) - thickness, Mathf.Max(ax, bx) + thickness, Mathf.Max(ay, by) + thickness,
                    (x, y) =>
                    {
                        var ap = new Vector2(x, y) - a;
                        var t = Mathf.Clamp01(Vector2.Dot(ap, ab) / ab.sqrMagnitude);
                        return (ap - ab * t).magnitude - thickness * 0.5f;
                    }, c, alpha);
            }
        }
    }
}
