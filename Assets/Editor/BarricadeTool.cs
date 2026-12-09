using System.IO;
using UiTEscapeRoom.Effects;
using UiTEscapeRoom.Game;
using UiTEscapeRoom.Interactables;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Builds the boarded-up exit: a hastily laid brick wall closing in the revolving door, two posts with
    /// planks nailed across, and the shared impact effects (materials, textures, sounds, camera shake).
    /// </summary>
    /// <remarks>
    /// The wall and planks generate their own meshes when the scene loads; this tool places them, makes the
    /// materials and textures they use, and wires up the exit gate. Run it again after changing it.
    /// </remarks>
    public static class BarricadeTool
    {
        const string k_TextureFolder = "Assets/Textures/Barricade";
        const string k_MaterialFolder = "Assets/Materials/Barricade";
        const string k_AudioFolder = "Assets/Audio/Impacts";
        const string k_RigPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Hands Variant.prefab";
        const string k_HammerPrefab = "Assets/Prefabs/Interactables/Hammer.prefab";

        // The doorway: the revolving door sits in the east wall around z = 16, its drum reaching x = -24.97.
        const float k_Floor = -3.4f;
        const float k_FrontX = -24.8f;
        const float k_BackX = -26.5f;
        const float k_ZMin = 14.18f;
        const float k_ZMax = 17.82f;
        const float k_Height = 2.8f;

        [MenuItem("UiT/Build Exit Barricade")]
        public static void Build()
        {
            Directory.CreateDirectory(k_TextureFolder);
            Directory.CreateDirectory(k_MaterialFolder);

            var brickMaterial = LitMaterial("M_Brick", Texture("Brick_Surface", BrickHeight, 256, 256, false),
                Texture("Brick_Normal", BrickHeight, 256, 256, true), 0.12f, 1.2f);
            var woodMaterial = LitMaterial("M_PlankWood", Texture("Wood_Grain", WoodHeight, 512, 128, false),
                Texture("Wood_Normal", WoodHeight, 512, 128, true), 0.2f, 0.6f);
            var chipMaterial = LitMaterial("M_Debris", Texture("Brick_Surface", BrickHeight, 256, 256, false), null, 0.1f, 0f);
            var dustMaterial = DustMaterial();
            var glowMaterial = GlowMaterial();

            var gate = Object.FindFirstObjectByType<ExitGate>();
            if (gate == null)
            {
                Debug.LogError("Build Exit Barricade: no ExitGate in the open scene.");
                return;
            }

            var root = gate.transform;
            Undo.RegisterFullObjectHierarchyUndo(root.gameObject, "Exit barricade");

            // Clear the old boards and anything this tool made before.
            for (var i = root.childCount - 1; i >= 0; i--)
            {
                var child = root.GetChild(i);
                if (child.name.StartsWith("Board_") || child.name.StartsWith("Brick") || child.name.StartsWith("Plank") || child.name == "Exit Glow")
                    Undo.DestroyObjectImmediate(child.gameObject);
            }

            // Brick walls: the front one breaks, the two sides only show hits.
            var width = k_ZMax - k_ZMin;
            var front = Wall(root, "Brick Wall", new Vector3(k_FrontX, k_Floor, (k_ZMin + k_ZMax) * 0.5f), Quaternion.Euler(0f, -90f, 0f),
                new Vector2(width, k_Height), brickMaterial, true, 7);
            var sideLength = k_FrontX - k_BackX - 0.105f;
            var sideX = k_BackX + sideLength * 0.5f;
            Wall(root, "Brick Side N", new Vector3(sideX, k_Floor, k_ZMin), Quaternion.Euler(0f, 0f, 0f),
                new Vector2(sideLength, k_Height), brickMaterial, false, 11);
            Wall(root, "Brick Side S", new Vector3(sideX, k_Floor, k_ZMax), Quaternion.Euler(0f, 180f, 0f),
                new Vector2(sideLength, k_Height), brickMaterial, false, 13);

            // Posts in front of the wall, then planks nailed across them.
            var postZ = new[] { k_ZMin + 0.22f, k_ZMax - 0.22f };
            var posts = new[] { root.Find("Post_N"), root.Find("Post_S") };
            for (var i = 0; i < 2; i++)
            {
                if (posts[i] == null)
                    continue;
                Undo.RecordObject(posts[i], "Exit barricade");
                posts[i].position = new Vector3(k_FrontX + 0.06f, k_Floor + 1.25f, postZ[i]);
                GameObjectUtility.SetStaticEditorFlags(posts[i].gameObject, 0);
            }
            var plankX = k_FrontX + 0.12f + 0.016f;
            var span = postZ[1] - postZ[0];
            var planks = new[]
            {
                Plank(root, "Plank_1", new Vector3(plankX, k_Floor + 0.6f, 16f), 2.5f, span + 0.26f, woodMaterial, 1),
                Plank(root, "Plank_2", new Vector3(plankX, k_Floor + 1.2f, 16.05f), -3f, span + 0.26f, woodMaterial, 2),
                Plank(root, "Plank_3", new Vector3(plankX, k_Floor + 1.85f, 15.95f), 3.5f, span + 0.26f, woodMaterial, 3),
                // A diagonal brace across the others, nailed on top.
                Plank(root, "Plank_Brace", new Vector3(plankX + 0.032f, k_Floor + 1.25f, 16f), 24f, span / Mathf.Cos(24f * Mathf.Deg2Rad) + 0.2f, woodMaterial, 4),
            };

            // A faint green glow behind the loose bricks: the exit is just there.
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Undo.RegisterCreatedObjectUndo(glow, "Exit barricade");
            glow.name = "Exit Glow";
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(root, false);
            glow.transform.position = new Vector3(k_FrontX - 0.125f, k_Floor + 1.3f, 15.9f);
            glow.transform.rotation = Quaternion.Euler(0f, -90f, 0f);
            glow.transform.localScale = new Vector3(1.8f, 1.4f, 1f);
            var glowRenderer = glow.GetComponent<MeshRenderer>();
            glowRenderer.sharedMaterial = glowMaterial;
            glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Once the wall caves in the real exit is visible, so the glow goes.
            UnityEditor.Events.UnityEventTools.AddBoolPersistentListener(front.onOpened, glow.SetActive, false);

            // Exit gate: open once every plank is snapped and the wall is through.
            var so = new SerializedObject(gate);
            var plankList = so.FindProperty("m_Planks");
            plankList.arraySize = planks.Length;
            for (var i = 0; i < planks.Length; i++)
                plankList.GetArrayElementAtIndex(i).objectReferenceValue = planks[i];
            so.FindProperty("m_Wall").objectReferenceValue = front;
            so.FindProperty("m_Boards").arraySize = 0;
            so.ApplyModifiedProperties();

            SetUpEffects(root, dustMaterial, chipMaterial);
            SetUpCameraShake();
            SetUpHammer();

            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Exit barricade built.");
        }

        static BrickWall Wall(Transform parent, string name, Vector3 position, Quaternion rotation, Vector2 size, Material material, bool breakable, int seed)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            Undo.RegisterCreatedObjectUndo(go, "Exit barricade");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, rotation);
            var wall = go.AddComponent<BrickWall>();
            var so = new SerializedObject(wall);
            so.FindProperty("m_Size").vector2Value = size;
            so.FindProperty("m_Material").objectReferenceValue = material;
            so.FindProperty("m_Breakable").boolValue = breakable;
            so.FindProperty("m_Seed").intValue = seed;
            so.FindProperty("m_Passage").rectValue = new Rect(0f, 0f, 1.15f, 2.05f);
            so.FindProperty("m_LooseSpot").vector2Value = new Vector2(-0.1f, 1.3f);
            so.ApplyModifiedProperties();
            wall.enabled = false;
            wall.enabled = true; // rebuild with the new settings
            return wall;
        }

        static BreakablePlank Plank(Transform parent, string name, Vector3 position, float angle, float length, Material material, int seed)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(BoxCollider));
            Undo.RegisterCreatedObjectUndo(go, "Exit barricade");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(0f, 0f, angle));
            var plank = go.AddComponent<BreakablePlank>();
            var so = new SerializedObject(plank);
            so.FindProperty("m_Size").vector3Value = new Vector3(length, Random.Range(0.15f, 0.19f), 0.03f);
            so.FindProperty("m_NailInset").floatValue = 0.13f;
            so.FindProperty("m_Material").objectReferenceValue = material;
            so.FindProperty("m_Seed").intValue = seed;
            so.FindProperty("m_Hits").intValue = 2;
            so.FindProperty("m_WoodColor").colorValue = Color.Lerp(new Color(0.4f, 0.3f, 0.21f), new Color(0.5f, 0.38f, 0.26f), Random.value);
            so.ApplyModifiedProperties();
            plank.enabled = false;
            plank.enabled = true;
            return plank;
        }

        static void SetUpEffects(Transform near, Material dust, Material chips)
        {
            var effects = Object.FindFirstObjectByType<ImpactEffects>();
            if (effects == null)
            {
                var go = new GameObject("Impact Effects");
                Undo.RegisterCreatedObjectUndo(go, "Exit barricade");
                go.transform.SetParent(near.parent, false);
                effects = go.AddComponent<ImpactEffects>();
            }

            var so = new SerializedObject(effects);
            so.FindProperty("m_DustMaterial").objectReferenceValue = dust;
            so.FindProperty("m_ChipMaterial").objectReferenceValue = chips;
            so.FindProperty("m_CollapseClip").objectReferenceValue = Clip("WallCollapse");

            Surface(so.FindProperty("m_Hard"), new Color(0.62f, 0.6f, 0.56f, 0.35f),
                new[] { new Color(0.55f, 0.55f, 0.53f), new Color(0.45f, 0.45f, 0.44f) }, false,
                new[] { "SurfaceHit" }, new string[0], new[] { "DebrisTick_1", "DebrisTick_2" });
            Surface(so.FindProperty("m_Wood"), new Color(0.6f, 0.5f, 0.38f, 0.3f),
                new[] { new Color(0.62f, 0.46f, 0.3f), new Color(0.75f, 0.6f, 0.42f), new Color(0.5f, 0.36f, 0.23f) }, true,
                new[] { "WoodHit_1", "WoodHit_2", "WoodHit_3" }, new[] { "WoodSnap" }, new[] { "DebrisTick_3", "DebrisTick_4" });
            Surface(so.FindProperty("m_Brick"), new Color(0.66f, 0.55f, 0.48f, 0.55f),
                new[] { new Color(0.55f, 0.25f, 0.18f), new Color(0.62f, 0.34f, 0.24f), new Color(0.5f, 0.48f, 0.45f) }, false,
                new[] { "BrickHit_1", "BrickHit_2", "BrickHit_3" }, new[] { "BrickBreak" }, new[] { "DebrisTick_1", "DebrisTick_2", "DebrisTick_3" });
            so.ApplyModifiedProperties();
        }

        static void Surface(SerializedProperty p, Color dust, Color[] chips, bool splinters, string[] hit, string[] breaks, string[] debris)
        {
            p.FindPropertyRelative("dust").colorValue = dust;
            var chipList = p.FindPropertyRelative("chips");
            chipList.arraySize = chips.Length;
            for (var i = 0; i < chips.Length; i++)
                chipList.GetArrayElementAtIndex(i).colorValue = chips[i];
            p.FindPropertyRelative("splinters").boolValue = splinters;
            Clips(p.FindPropertyRelative("hit"), hit);
            Clips(p.FindPropertyRelative("breakClips"), breaks);
            Clips(p.FindPropertyRelative("debris"), debris);
        }

        static void Clips(SerializedProperty list, string[] names)
        {
            list.arraySize = names.Length;
            for (var i = 0; i < names.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = Clip(names[i]);
        }

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{k_AudioFolder}/{name}.wav");

        static void SetUpCameraShake()
        {
            var root = PrefabUtility.LoadPrefabContents(k_RigPrefab);
            var offset = FindDeep(root.transform, "Camera Offset");
            if (offset != null && offset.GetComponent<CameraShake>() == null)
                offset.gameObject.AddComponent<CameraShake>();
            PrefabUtility.SaveAsPrefabAsset(root, k_RigPrefab);
            PrefabUtility.UnloadPrefabContents(root);
        }

        static void SetUpHammer()
        {
            var root = PrefabUtility.LoadPrefabContents(k_HammerPrefab);
            var hammer = root.GetComponentInChildren<Hammer>(true);
            if (hammer != null)
            {
                // Never the player's own body, UI or held things.
                var so = new SerializedObject(hammer);
                so.FindProperty("m_HitLayers").intValue = ~((1 << 2) | (1 << 5) | (1 << LayerMask.NameToLayer("Held")));
                so.ApplyModifiedProperties();
            }
            PrefabUtility.SaveAsPrefabAsset(root, k_HammerPrefab);
            PrefabUtility.UnloadPrefabContents(root);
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

        // ---- Materials -------------------------------------------------------------------------------

        static Material LitMaterial(string name, Texture2D albedo, Texture2D normal, float smoothness, float bump)
        {
            var path = $"{k_MaterialFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetTexture("_BaseMap", albedo);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Surface", 0f);
            mat.SetFloat("_Cull", 2f);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", bump);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Geometry;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material DustMaterial()
        {
            var path = $"{k_MaterialFolder}/FX_ImpactDust.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FX_BeamDust.mat"));
                AssetDatabase.CreateAsset(mat, path);
            }
            // Alpha blended rather than additive, so dust darkens and softens instead of glowing.
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One);
            mat.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material GlowMaterial()
        {
            // A soft additive glow, like light spilling from the exit sign behind the wall.
            var path = $"{k_MaterialFolder}/M_ExitGlow.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null && existing.shader.name != "Universal Render Pipeline/Particles/Unlit")
            {
                AssetDatabase.DeleteAsset(path);
                existing = null;
            }
            var mat = existing;
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FX_BeamDust.mat"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(0.1f, 0.75f, 0.3f, 0.55f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---- Textures --------------------------------------------------------------------------------

        delegate float Height(float u, float v);

        static Texture2D Texture(string name, Height height, int w, int h, bool normal)
        {
            var path = $"{k_TextureFolder}/{name}.png";
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color32[w * h];
            for (var y = 0; y < h; y++)
            for (var x = 0; x < w; x++)
            {
                var u = (float)x / w;
                var v = (float)y / h;
                if (!normal)
                {
                    var value = height(u, v);
                    var g = (byte)Mathf.Clamp(Mathf.RoundToInt(value * 255f), 0, 255);
                    pixels[y * w + x] = new Color32(g, g, g, 255);
                }
                else
                {
                    var dx = height((x + 1f) / w, v) - height((x - 1f) / w, v);
                    var dy = height(u, (y + 1f) / h) - height(u, (y - 1f) / h);
                    var n = new Vector3(-dx * 4f, -dy * 4f, 1f).normalized;
                    pixels[y * w + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
                }
            }
            tex.SetPixels32(pixels);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Fired clay: fine grain, some pits and a few darker specks. Brighter is higher.</summary>
        static float BrickHeight(float u, float v)
        {
            var grain = Fbm(u * 16f, v * 16f, 4, 16) * 0.5f + Fbm(u * 64f, v * 64f, 2, 64) * 0.25f;
            var pits = Mathf.SmoothStep(0.72f, 0.8f, Fbm(u * 24f, v * 24f, 2, 24, 24) * 0.5f + Fbm(u * 12f, v * 12f, 1, 12) * 0.5f);
            var specks = Mathf.SmoothStep(0.78f, 0.82f, Fbm(v * 48f, u * 48f, 1, 48));
            return Mathf.Clamp01(0.62f + grain * 0.6f - 0.3f - pits * 0.35f - specks * 0.2f);
        }

        /// <summary>Weathered sawn wood: fine straight grain along U, darker late-wood lines and a knot.</summary>
        static float WoodHeight(float u, float v)
        {
            var warp = Fbm(u * 3f, v * 3f, 2, 3) * 0.08f;
            var lines = Mathf.Sin((v + warp) * 38f * Mathf.PI * 2f) * 0.5f + 0.5f;
            lines = Mathf.Pow(lines, 6f); // thin dark lines, wide light bands
            var fibres = Fbm(u * 3f, v * 96f, 3, 3, 96);
            var weather = Fbm(u * 8f, v * 4f, 3, 8, 4);
            var knotCentre = new Vector2(0.37f, 0.55f);
            var d = Vector2.Distance(new Vector2(u * 4f, v), new Vector2(knotCentre.x * 4f, knotCentre.y));
            var knot = Mathf.Clamp01(1f - d * 7f);
            return Mathf.Clamp01(0.7f - lines * 0.22f + (fibres - 0.5f) * 0.28f + (weather - 0.5f) * 0.2f - knot * 0.45f);
        }

        // Tileable value noise.
        static float Fbm(float x, float y, int octaves, int periodX, int periodY = -1)
        {
            if (periodY < 0)
                periodY = periodX;
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (var o = 0; o < octaves; o++)
            {
                sum += Noise(x, y, periodX, periodY) * amp;
                norm += amp;
                x *= 2f;
                y *= 2f;
                periodX *= 2;
                periodY *= 2;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        static float Noise(float x, float y, int periodX, int periodY)
        {
            var xi = Mathf.FloorToInt(x);
            var yi = Mathf.FloorToInt(y);
            var fx = x - xi;
            var fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            var a = Hash(xi, yi, periodX, periodY);
            var b = Hash(xi + 1, yi, periodX, periodY);
            var c = Hash(xi, yi + 1, periodX, periodY);
            var d = Hash(xi + 1, yi + 1, periodX, periodY);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int periodX, int periodY)
        {
            x = ((x % periodX) + periodX) % periodX;
            y = ((y % periodY) + periodY) % periodY;
            var n = x * 374761393 + y * 668265263;
            n = (n ^ (n >> 13)) * 1274126177;
            return ((n ^ (n >> 16)) & 0xffff) / 65535f;
        }
    }
}
