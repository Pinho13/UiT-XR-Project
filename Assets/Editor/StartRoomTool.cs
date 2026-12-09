using System.Collections.Generic;
using System.IO;
using TMPro;
using UiTEscapeRoom.Interactables;
using UiTEscapeRoom.Intro;
using UiTEscapeRoom.Player;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using Object = UnityEngine.Object;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Builds the start room into a UiT study room at a few minutes to midnight: the game's look (palette,
    /// ceiling grid, skirting, a night window), a desk lamp, a ticking clock, a "before you start" checklist
    /// that teaches each control, a settings panel, a practice note, and the lights dying as the headset goes on.
    /// </summary>
    /// <remarks>
    /// Open the StartRoom scene first. Running it again rebuilds everything it made (under "Start Room/Details").
    /// The room's lights are made realtime so they can be switched; bake the lighting afterwards.
    /// </remarks>
    public static class StartRoomTool
    {
        const string k_Palette = "Assets/Materials/Palette/";
        const string k_ButtonPrefab = "Assets/Prefabs/Interactables/PushButton.prefab";
        const string k_RigPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Hands Variant.prefab";
        const string k_Audio = "Assets/Audio/StartRoom/";
        const string k_ClickClip = "Assets/VRTemplateAssets/Audio/Button_22_click.wav";
        const string k_SansFont = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        const string k_TitleFont = "Assets/Fonts/IBMPlexMono-SemiBold SDF.asset";
        const string k_TitleInk = "Assets/Fonts/IBMPlexMono-SemiBold Lit Ink.mat";
        const string k_StartMaterials = "Assets/Materials/StartRoom/";
        const string k_Textures = "Assets/Textures/StartRoom/";

        // Inner faces of the room.
        const float k_North = 2.5f, k_South = -1.5f, k_East = 2f, k_West = -2f, k_Ceiling = 2.8f;

        static readonly Color k_Ink = new Color(0.12f, 0.12f, 0.14f);

        [MenuItem("UiT/Build Start Room")]
        public static void Build()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "StartRoom")
            {
                Debug.LogError("Build Start Room: open the StartRoom scene first.");
                return;
            }
            Directory.CreateDirectory(k_StartMaterials);
            Directory.CreateDirectory(k_Textures);

            var room = GameObject.Find("Start Room").transform;
            var old = room.Find("Details");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var oldSign = room.Find("Sign");
            if (oldSign != null)
                Object.DestroyImmediate(oldSign.gameObject);
            var details = new GameObject("Details").transform;
            details.SetParent(room, false);

            Restyle(room);
            Architecture(details);
            var lamp = DeskLamp(details, room);
            DeskClutter(details);
            var ceilingLight = room.Find("Lighting/Ceiling Light").GetComponent<Light>();
            var ceilingPanel = room.Find("Lighting/Ceiling Light Panel").GetComponent<Renderer>();
            ceilingLight.lightmapBakeType = LightmapBakeType.Realtime;
            ceilingLight.shadows = LightShadows.Soft;

            var lightSwitch = LightSwitchOnWall(details, ceilingLight, ceilingPanel);
            TitlePoster(details);
            var note = StoryPapersTool.PlaceNote(details, "Practice Note", "VR lab - tonight",
                "Welcome to the test night for the UiT escape room!\n\n" +
                "Try everything on the board, then put on the headset.\n\n" +
                "We lock up at midnight. Don't fall asleep in there!\n\n- Lab staff",
                new Vector3(-0.22f, 1.2f, 1.02f), -6f);
            var clock = Clock(room.parent != null ? room.parent : room);
            var headset = Headset();
            var settingsPanel = SettingsPanelOnWall(details);
            var ambience = Ambience(details);

            var rig = GameObject.Find("Complete XR Origin Set Up Hands Variant");
            var flashlight = rig != null ? rig.GetComponentInChildren<Flashlight>(true) : null;
            TrainingBoardOnWall(details, lightSwitch, flashlight, note.GetComponent<ReadablePaper>(), rig != null ? rig.transform : null, headset);

            // The intro: lights die as the headset goes on.
            var intro = Object.FindFirstObjectByType<HeadsetIntro>();
            if (intro != null)
            {
                var so = new SerializedObject(intro);
                SetArray(so.FindProperty("m_RoomLights"), new Object[] { ceilingLight, lamp.light });
                SetArray(so.FindProperty("m_LightGlows"), new Object[] { ceilingPanel, lamp.glow });
                SetArray(so.FindProperty("m_Ambience"), ambience);
                so.FindProperty("m_Clock").objectReferenceValue = clock;
                so.FindProperty("m_PowerDownClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "PowerDown.wav");
                so.FindProperty("m_DarkHold").floatValue = 1.6f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            AddSettingsApplierToRig();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("Start room built. Bake the lighting to update the lightmaps.");
        }

        // ------------------------------------------------------------------ room

        static void Restyle(Transform room)
        {
            SetMaterial(room, "Architecture/Floor", "M_Floor");
            SetMaterial(room, "Architecture/Ceiling", "M_Ceiling");
            foreach (var wall in new[] { "Wall_North", "Wall_South", "Wall_East", "Wall_West" })
                SetMaterial(room, "Architecture/" + wall, "M_Wall_Light");
            SetMaterial(room, "Architecture/Door", "M_Wood_Dark");
            SetMaterial(room, "Desk/Top", "M_Wood");
            foreach (Transform part in room.Find("Desk"))
                if (part.name == "Leg")
                    part.GetComponent<Renderer>().sharedMaterial = Palette("M_Metal");
        }

        static void Architecture(Transform parent)
        {
            var dark = Palette("M_Dark");
            // Skirting along every wall.
            Box(parent, "Skirting_N", new Vector3(0f, 0.05f, k_North - 0.015f), new Vector3(4f, 0.1f, 0.03f), dark);
            Box(parent, "Skirting_S", new Vector3(0.45f, 0.05f, k_South + 0.015f), new Vector3(3.1f, 0.1f, 0.03f), dark);
            Box(parent, "Skirting_E", new Vector3(k_East - 0.015f, 0.05f, 0.5f), new Vector3(0.03f, 0.1f, 4f), dark);
            Box(parent, "Skirting_W", new Vector3(k_West + 0.015f, 0.05f, 0.5f), new Vector3(0.03f, 0.1f, 4f), dark);

            // Suspended ceiling grid, as in the classroom.
            var grid = Palette("M_CeilingGrid");
            for (var x = -1.8f; x <= 1.81f; x += 0.6f)
                Box(parent, "CeilingGrid", new Vector3(x, k_Ceiling - 0.006f, 0.5f), new Vector3(0.025f, 0.012f, 4f), grid);
            for (var z = -1.3f; z <= 2.31f; z += 0.6f)
                Box(parent, "CeilingGrid", new Vector3(0f, k_Ceiling - 0.006f, z), new Vector3(4f, 0.012f, 0.025f), grid);

            // Door frame and handle.
            Box(parent, "DoorFrame_L", new Vector3(-1.68f, 1.07f, k_South + 0.03f), new Vector3(0.06f, 2.14f, 0.06f), dark);
            Box(parent, "DoorFrame_R", new Vector3(-0.72f, 1.07f, k_South + 0.03f), new Vector3(0.06f, 2.14f, 0.06f), dark);
            Box(parent, "DoorFrame_Top", new Vector3(-1.2f, 2.13f, k_South + 0.03f), new Vector3(1.02f, 0.06f, 0.06f), dark);
            Box(parent, "DoorHandle", new Vector3(-0.86f, 1.02f, k_South + 0.045f), new Vector3(0.14f, 0.025f, 0.03f), Palette("M_Metal"));

            // A window onto the polar night, with a radiator under it.
            var window = Box(parent, "Window_Glass", new Vector3(k_East - 0.012f, 1.55f, 0.95f), new Vector3(0.02f, 1.2f, 1.8f),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Map/M_Window_Night.mat"));
            window.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Box(parent, "Window_Frame_Top", new Vector3(k_East - 0.03f, 2.18f, 0.95f), new Vector3(0.06f, 0.06f, 1.92f), dark);
            Box(parent, "Window_Sill", new Vector3(k_East - 0.06f, 0.93f, 0.95f), new Vector3(0.12f, 0.04f, 1.96f), dark);
            Box(parent, "Window_Frame_L", new Vector3(k_East - 0.03f, 1.55f, 0.02f), new Vector3(0.06f, 1.28f, 0.06f), dark);
            Box(parent, "Window_Frame_R", new Vector3(k_East - 0.03f, 1.55f, 1.88f), new Vector3(0.06f, 1.28f, 0.06f), dark);
            Box(parent, "Window_Mullion", new Vector3(k_East - 0.025f, 1.55f, 0.95f), new Vector3(0.04f, 1.2f, 0.04f), dark);
            Box(parent, "Radiator", new Vector3(k_East - 0.07f, 0.48f, 0.95f), new Vector3(0.08f, 0.5f, 1.4f), dark);
            for (var z = 0.3f; z <= 1.61f; z += 0.1f)
                Box(parent, "Radiator_Fin", new Vector3(k_East - 0.115f, 0.48f, z), new Vector3(0.012f, 0.46f, 0.03f), dark);
        }

        struct Lamp
        {
            public Light light;
            public Renderer glow;
        }

        static Lamp DeskLamp(Transform parent, Transform room)
        {
            var dark = Palette("M_Dark");
            var root = new GameObject("Desk Lamp").transform;
            root.SetParent(parent, false);
            var basePos = new Vector3(-0.5f, 0.76f, 1.33f);
            Cylinder(root, "Base", basePos + Vector3.up * 0.012f, new Vector3(0.14f, 0.012f, 0.14f), Quaternion.identity, dark);
            // Upper arm leaning forward and a head pointing down at the desk.
            var elbow = basePos + new Vector3(0.04f, 0.34f, -0.06f);
            Rod(root, "Arm_Lower", basePos + Vector3.up * 0.02f, elbow, 0.012f, Palette("M_Metal"));
            var headPos = elbow + new Vector3(0.14f, 0.02f, -0.14f);
            Rod(root, "Arm_Upper", elbow, headPos, 0.01f, Palette("M_Metal"));
            var aim = new Vector3(-0.05f, 0.76f, 1.0f);
            var down = (aim - headPos).normalized;
            var headRot = Quaternion.FromToRotation(Vector3.down, down);
            Cylinder(root, "Shade", headPos, new Vector3(0.12f, 0.045f, 0.12f), headRot, Palette("M_Accent_Amber"));
            var glow = Cylinder(root, "Bulb_Glow", headPos + down * 0.042f, new Vector3(0.09f, 0.003f, 0.09f), headRot,
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Map/M_Emissive_Light.mat"));
            glow.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            var spot = room.Find("Lighting/Desk Spot").GetComponent<Light>();
            spot.transform.SetPositionAndRotation(headPos + down * 0.05f, Quaternion.LookRotation(down, Vector3.forward));
            spot.type = LightType.Spot;
            spot.spotAngle = 95f;
            spot.innerSpotAngle = 40f;
            spot.range = 2.5f;
            spot.intensity = 2.2f;
            spot.lightmapBakeType = LightmapBakeType.Realtime;
            spot.shadows = LightShadows.Soft;
            return new Lamp { light = spot, glow = glow.GetComponent<Renderer>() };
        }

        static void DeskClutter(Transform parent)
        {
            // A stack of books and a coffee mug.
            var books = new[] { "M_Danger", "M_Fabric", "M_Wall_Mid" };
            var y = 0.76f;
            for (var i = 0; i < books.Length; i++)
            {
                var h = 0.03f + i * 0.006f;
                var book = Box(parent, "Book", new Vector3(0.36f + i * 0.01f, y + h * 0.5f, 1.08f), new Vector3(0.17f, h, 0.24f), Palette(books[i]));
                book.transform.rotation = Quaternion.Euler(0f, -12f + i * 9f, 0f);
                y += h;
            }
            Cylinder(parent, "Mug", new Vector3(0.2f, 0.81f, 1.33f), new Vector3(0.08f, 0.05f, 0.08f), Quaternion.identity, Palette("M_Wall_Light"));
            Cylinder(parent, "Mug_Coffee", new Vector3(0.2f, 0.857f, 1.33f), new Vector3(0.07f, 0.002f, 0.07f), Quaternion.identity, Palette("M_Wood_Dark"));
            Box(parent, "Mug_Handle", new Vector3(0.25f, 0.815f, 1.33f), new Vector3(0.025f, 0.05f, 0.012f), Palette("M_Wall_Light"));
        }

        static void TitlePoster(Transform parent)
        {
            var poster = Box(parent, "Title Poster", new Vector3(0f, 1.8f, k_North - 0.004f), new Vector3(0.62f, 0.44f, 0.006f), TealMaterial());
            Object.DestroyImmediate(poster.GetComponent<Collider>());
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_TitleFont);
            var ink = AssetDatabase.LoadAssetAtPath<Material>(k_TitleInk);
            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont);
            Text(parent, "Poster Title", font, ink, "UiT ESCAPE ROOM", 0.56f, Color.white, new Vector3(0f, 1.9f, k_North - 0.009f), new Vector2(0.56f, 0.1f), Quaternion.identity);
            Text(parent, "Poster Subtitle", font, ink, "NARVIK CAMPUS", 0.26f, new Color(1f, 0.72f, 0.32f), new Vector3(0f, 1.81f, k_North - 0.009f), new Vector2(0.56f, 0.05f), Quaternion.identity);
            Text(parent, "Poster Hint", sans, null, "Settings are on the wall to your left.", 0.22f, new Color(0.85f, 0.9f, 0.92f), new Vector3(0f, 1.66f, k_North - 0.009f), new Vector2(0.56f, 0.05f), Quaternion.identity);
        }

        static LightSwitch LightSwitchOnWall(Transform parent, Light light, Renderer glow)
        {
            var at = new Vector3(0.95f, 1.15f, k_North);
            var plate = Box(parent, "Light Switch Plate", at + new Vector3(0f, 0f, -0.006f), new Vector3(0.1f, 0.14f, 0.012f), Palette("M_Wall_Mid"));
            var button = Button(parent, "Light Switch", at + new Vector3(0f, -0.01f, -0.012f), Quaternion.identity);
            var sw = button.gameObject.AddComponent<LightSwitch>();
            var audio = button.gameObject.AddComponent<AudioSource>();
            Spatial(audio, 4f);
            var so = new SerializedObject(sw);
            SetArray(so.FindProperty("m_Lights"), new Object[] { light });
            SetArray(so.FindProperty("m_Glows"), new Object[] { glow });
            so.FindProperty("m_AudioSource").objectReferenceValue = audio;
            so.FindProperty("m_ClickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(k_ClickClip);
            so.ApplyModifiedPropertiesWithoutUndo();
            UnityEventTools.AddPersistentListener(button.onPressed, sw.Toggle);
            Text(parent, "Light Switch Label", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont), null, "LIGHT", 0.22f, k_Ink,
                at + new Vector3(0f, 0.1f, -0.004f), new Vector2(0.12f, 0.03f), Quaternion.identity);
            return sw;
        }

        static void TrainingBoardOnWall(Transform parent, LightSwitch lightSwitch, Flashlight flashlight, ReadablePaper note, Transform rig, Findable headset)
        {
            var centre = new Vector3(-1.2f, 1.5f, k_North);
            Box(parent, "Training Board Frame", centre + new Vector3(0f, 0f, -0.008f), new Vector3(0.8f, 0.62f, 0.016f), Palette("M_Metal"));
            Box(parent, "Training Board", centre + new Vector3(0f, 0f, -0.012f), new Vector3(0.76f, 0.58f, 0.016f), Palette("M_Whiteboard"));
            var text = Text(parent, "Training Board Text", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont), null, "", 0.31f, k_Ink,
                centre + new Vector3(0f, 0f, -0.022f), new Vector2(0.68f, 0.5f), Quaternion.identity);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;

            var go = new GameObject("Training");
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            var board = go.AddComponent<TrainingBoard>();
            var audio = go.AddComponent<AudioSource>();
            audio.spatialBlend = 0f; // a gentle confirmation, heard the same anywhere in the room
            audio.playOnAwake = false;
            audio.volume = 0.5f;
            var so = new SerializedObject(board);
            so.FindProperty("m_Text").objectReferenceValue = text;
            so.FindProperty("m_LightSwitch").objectReferenceValue = lightSwitch;
            so.FindProperty("m_Flashlight").objectReferenceValue = flashlight;
            so.FindProperty("m_Note").objectReferenceValue = note;
            so.FindProperty("m_Rig").objectReferenceValue = rig;
            so.FindProperty("m_Headset").objectReferenceValue = headset;
            so.FindProperty("m_AudioSource").objectReferenceValue = audio;
            so.FindProperty("m_StepDoneClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "StepDone.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static SettingsPanel SettingsPanelOnWall(Transform parent)
        {
            // On the west wall, facing into the room (+x). Local -Z faces the player.
            var rotation = Quaternion.Euler(0f, -90f, 0f);
            var centre = new Vector3(k_West, 1.28f, 0.45f);
            var board = Box(parent, "Settings Panel", centre + new Vector3(0.01f, 0f, 0f), new Vector3(0.02f, 0.78f, 0.56f), Palette("M_Dark"));
            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont);
            var face = k_West + 0.022f;
            Text(parent, "Settings Title", sans, null, "<b>SETTINGS</b>", 0.26f, new Color(1f, 0.72f, 0.32f),
                new Vector3(face, centre.y + 0.31f, centre.z), new Vector2(0.5f, 0.06f), rotation);

            var go = new GameObject("Settings");
            go.transform.SetParent(parent, false);
            var panel = go.AddComponent<SettingsPanel>();
            var so = new SerializedObject(panel);
            var rows = so.FindProperty("m_Rows");
            rows.arraySize = 4;
            for (var i = 0; i < 4; i++)
            {
                var y = centre.y + 0.17f - i * 0.15f;
                // Facing the wall (-x), the player's right is +z: label on the left, button on the right.
                var label = Text(parent, $"Setting Label {i}", sans, null, "", 0.28f, new Color(0.88f, 0.9f, 0.92f),
                    new Vector3(face, y, centre.z - 0.07f), new Vector2(0.32f, 0.11f), rotation);
                label.alignment = TextAlignmentOptions.Left;
                var button = Button(parent, $"Setting Button {i}", new Vector3(face + 0.002f, y, centre.z + 0.19f), rotation);
                rows.GetArrayElementAtIndex(i).FindPropertyRelative("button").objectReferenceValue = button;
                rows.GetArrayElementAtIndex(i).FindPropertyRelative("label").objectReferenceValue = label;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        static WallClock Clock(Transform sceneRoot)
        {
            var clockRoot = GameObject.Find("Props/WallClock");
            if (clockRoot == null)
                return null;
            var t = clockRoot.transform;
            var model = t.Find("WallClock_Model");
            // A light face with minute marks just behind the hands; the old dark face becomes clear glass.
            var faceOld = t.Find("Clock Face");
            if (faceOld != null)
                Object.DestroyImmediate(faceOld.gameObject);
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name == "M_Glass_Dark")
                        mats[i] = Palette("M_Glass_Pane");
                r.sharedMaterials = mats;
            }

            var face = new GameObject("Clock Face").transform;
            face.SetParent(t, false);
            var normal = t.forward; // out of the face, into the room
            var centre = t.position + normal * 0.027f;
            var disc = Cylinder(face, "Dial", centre, new Vector3(0.27f, 0.001f, 0.27f), Quaternion.FromToRotation(Vector3.up, normal), DialMaterial());
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_SansFont);
            var rot = Quaternion.LookRotation(-normal, Vector3.up);
            var right = Vector3.Cross(normal, Vector3.up).normalized;
            for (var hour = 1; hour <= 12; hour++)
            {
                var a = hour / 12f * Mathf.PI * 2f;
                var p = centre + normal * 0.0015f + (Vector3.up * Mathf.Cos(a) + right * Mathf.Sin(a)) * 0.098f;
                Text(face, $"Numeral {hour}", sans, null, $"<b>{hour}</b>", 0.2f, k_Ink, p, new Vector2(0.04f, 0.03f), rot);
            }

            var clock = clockRoot.GetComponent<WallClock>();
            if (clock == null)
                clock = clockRoot.AddComponent<WallClock>();
            var audio = clockRoot.GetComponent<AudioSource>();
            if (audio == null)
                audio = clockRoot.AddComponent<AudioSource>();
            Spatial(audio, 5f);
            audio.volume = 0.35f;
            var so = new SerializedObject(clock);
            so.FindProperty("m_HourHand").objectReferenceValue = FindDeep(model, "wall_clock_hours_hand");
            so.FindProperty("m_MinuteHand").objectReferenceValue = FindDeep(model, "wall_clock_minute_hand");
            so.FindProperty("m_SecondHand").objectReferenceValue = FindDeep(model, "wall_clock_second_hand");
            so.FindProperty("m_TickSource").objectReferenceValue = audio;
            so.FindProperty("m_TickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "ClockTick.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
            return clock;
        }

        static Findable Headset()
        {
            var headset = GameObject.Find("Headset");
            if (headset == null)
                return null;
            // Palette colours: dark shell, amber strap (the warm accent every interactable has).
            var remap = new Dictionary<string, string>
            {
                { "M_Shell_Plastic", "M_Wall_Mid" }, { "M_Fabric_Dark", "M_Accent_Amber" }, { "M_Front_Gloss", "M_Glass_Dark" },
                { "M_Cushion_Foam", "M_Fabric" }, { "M_Button_Grey", "M_Metal" }, { "M_Inner_Dark", "M_Dark" },
            };
            foreach (var r in headset.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == "Find Outline")
                    continue;
                var mats = r.sharedMaterials;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] != null && remap.TryGetValue(mats[i].name, out var to))
                        mats[i] = Palette(to);
                r.sharedMaterials = mats;
            }

            var outlines = FindHintsTool.AddOutlines(headset.transform, FindHintsTool.OutlineMaterial(), "Headset");
            var findable = headset.GetComponent<Findable>();
            if (findable == null)
                findable = headset.AddComponent<Findable>();
            var so = new SerializedObject(findable);
            FindHintsTool.SetOutlines(so, outlines);
            so.ApplyModifiedPropertiesWithoutUndo();
            return findable;
        }

        static AudioSource[] Ambience(Transform parent)
        {
            var hum = new GameObject("Ambience Vent Hum");
            hum.transform.SetParent(parent, false);
            hum.transform.position = new Vector3(0f, 2.7f, 0.5f);
            var a = hum.AddComponent<AudioSource>();
            Loop(a, "VentHum.wav", 0.18f, 6f);

            var wind = new GameObject("Ambience Wind");
            wind.transform.SetParent(parent, false);
            wind.transform.position = new Vector3(k_East - 0.1f, 1.5f, 0.95f);
            var b = wind.AddComponent<AudioSource>();
            Loop(b, "Wind.wav", 0.3f, 6f);
            return new[] { a, b };
        }

        static void AddSettingsApplierToRig()
        {
            var root = PrefabUtility.LoadPrefabContents(k_RigPrefab);
            if (root.GetComponent<SettingsApplier>() == null)
                root.AddComponent<SettingsApplier>();
            PrefabUtility.SaveAsPrefabAsset(root, k_RigPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // ------------------------------------------------------------------ push button

        /// <summary>
        /// A push button made from a copy of the classroom keypad key, so it presses, lights and clicks the same.
        /// Its root's +Z points into the wall: place it with the face toward the player along -Z.
        /// </summary>
        internal static PushButton Button(Transform parent, string name, Vector3 position, Quaternion rotation)
        {
            var prefab = EnsureButtonPrefab();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            return go.GetComponentInChildren<PushButton>();
        }

        static GameObject EnsureButtonPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(k_ButtonPrefab);
            if (existing != null)
                return existing;

            var map = EditorSceneManager.OpenScene("Assets/Scenes/Map.unity", OpenSceneMode.Additive);
            try
            {
                var key = GameObject.Find("Room1_Classroom/Keypad_ClassroomDoor/Key_5");
                var filter = key.GetComponent<XRPokeFilter>();
                var toPlayer = filter.pokeCollider.transform.forward; // NegativeZ poke: the face points along +Z
                var root = new GameObject("PushButton");
                root.transform.SetPositionAndRotation(key.transform.position, Quaternion.LookRotation(-toPlayer, Vector3.up));
                var copy = Object.Instantiate(key, key.transform.position, key.transform.rotation);
                copy.name = "Button";
                copy.transform.SetParent(root.transform, true);
                Object.DestroyImmediate(copy.GetComponent<UiTEscapeRoom.Game.KeypadButton>());
                copy.AddComponent<PushButton>();
                foreach (var label in copy.GetComponentsInChildren<TMP_Text>(true))
                    label.text = "";
                SceneManager_MoveToActive(root);
                root.transform.position = Vector3.zero;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, k_ButtonPrefab);
                Object.DestroyImmediate(root);
                return prefab;
            }
            finally
            {
                EditorSceneManager.CloseScene(map, true);
            }
        }

        static void SceneManager_MoveToActive(GameObject go)
        {
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, EditorSceneManager.GetSceneAt(0));
        }

        // ------------------------------------------------------------------ helpers

        internal static Material Palette(string name) => AssetDatabase.LoadAssetAtPath<Material>(k_Palette + name + ".mat");

        static void SetMaterial(Transform room, string path, string material)
        {
            var t = room.Find(path);
            if (t != null)
                t.GetComponent<Renderer>().sharedMaterial = Palette(material);
        }

        internal static GameObject Box(Transform parent, string name, Vector3 position, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
            Static(go);
            return go;
        }

        internal static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 size, Quaternion rotation, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            go.transform.localScale = size; // a Unity cylinder is 2 units tall: y here is half the height
            go.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            Static(go);
            return go;
        }

        static void Rod(Transform parent, string name, Vector3 from, Vector3 to, float radius, Material material)
        {
            var dir = to - from;
            Cylinder(parent, name, (from + to) * 0.5f, new Vector3(radius * 2f, dir.magnitude * 0.5f, radius * 2f),
                Quaternion.FromToRotation(Vector3.up, dir.normalized), material);
        }

        static void Static(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
            var r = go.GetComponent<MeshRenderer>();
            r.receiveGI = ReceiveGI.LightProbes;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
        }

        internal static TextMeshPro Text(Transform parent, string name, TMP_FontAsset font, Material material, string value, float size, Color color,
            Vector3 position, Vector2 box, Quaternion rotation)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            ((RectTransform)go.transform).sizeDelta = box;
            var text = go.AddComponent<TextMeshPro>();
            text.font = font;
            if (material != null)
                text.fontSharedMaterial = material;
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return text;
        }

        internal static void Spatial(AudioSource audio, float range)
        {
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 0.6f;
            audio.maxDistance = range;
            audio.dopplerLevel = 0f;
        }

        static void Loop(AudioSource audio, string clip, float volume, float range)
        {
            Spatial(audio, range);
            audio.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + clip);
            audio.loop = true;
            audio.playOnAwake = true;
            audio.volume = volume;
            audio.minDistance = 1.5f;
        }

        internal static void SetArray(SerializedProperty list, Object[] items)
        {
            list.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name)
                return t;
            foreach (Transform child in t)
            {
                var found = FindDeep(child, name);
                if (found != null)
                    return found;
            }
            return null;
        }

        static Material TealMaterial()
        {
            var path = k_StartMaterials + "M_Poster_Teal.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.03f, 0.3f, 0.36f));
            mat.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // Clock dial: off-white with a mark for every minute and a heavier one every five.
        static Material DialMaterial()
        {
            var texPath = k_Textures + "ClockDial.png";
            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var u = (x + 0.5f) / size - 0.5f;
                var v = (y + 0.5f) / size - 0.5f;
                var r = Mathf.Sqrt(u * u + v * v) * 2f; // 0 centre, 1 edge
                var c = new Color(0.93f, 0.92f, 0.88f);
                var angle = Mathf.Atan2(u, v) / (Mathf.PI * 2f) * 60f; // minutes
                var nearest = Mathf.Abs(angle - Mathf.Round(angle));
                var five = Mathf.RoundToInt(angle) % 5 == 0;
                var inner = five ? 0.84f : 0.9f;
                var width = (five ? 0.09f : 0.045f) / Mathf.Max(r, 0.1f);
                if (r > inner && r < 0.97f && nearest < width * 3f)
                    c = Color.Lerp(c, new Color(0.12f, 0.12f, 0.14f), 0.9f);
                pixels[y * size + x] = c;
            }
            tex.SetPixels(pixels);
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);

            var path = k_StartMaterials + "M_ClockDial.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
