using System.IO;
using TMPro;
using UiTEscapeRoom.Effects;
using UiTEscapeRoom.Ending;
using UiTEscapeRoom.Game;
using UiTEscapeRoom.Interactables;
using UiTEscapeRoom.Intro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using Object = UnityEngine.Object;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Builds the ending. In the Map: a snowy campus outside the exit under the northern lights, a lamp post,
    /// a UiT sign, a boot on the step, Hans in the doorway and the sequence that plays once the player is out.
    /// In the StartRoom: the morning the player wakes up to (Ida's note, the results sheet, the leaderboard,
    /// and buttons to start over or quit).
    /// </summary>
    /// <remarks>Run after Build Start Room: the morning uses the room it builds. Both scenes are saved.</remarks>
    public static class EndingTool
    {
        const string k_Map = "Assets/Scenes/Map.unity";
        const string k_StartRoom = "Assets/Scenes/StartRoom.unity";
        const string k_Materials = "Assets/Materials/Ending/";
        const string k_Meshes = "Assets/Meshes/Ending/";
        const string k_Audio = "Assets/Audio/Ending/";

        // The outdoor area the player can walk in, outside the building's east wall (x -26.65).
        const float k_Ground = -3.42f;
        const float k_AreaMinX = -44f, k_AreaMaxX = -26.7f, k_AreaMinZ = 1f, k_AreaMaxZ = 31f;

        [MenuItem("UiT/Build Ending")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            Directory.CreateDirectory(k_Materials);
            Directory.CreateDirectory(k_Meshes);

            var map = EditorSceneManager.OpenScene(k_Map);
            BuildOutside();
            EditorSceneManager.SaveScene(map);

            var start = EditorSceneManager.OpenScene(k_StartRoom);
            BuildMorning();
            EditorSceneManager.SaveScene(start);
            Debug.Log("Ending built in Map and StartRoom.");
        }

        // ------------------------------------------------------------------ outside

        static void BuildOutside()
        {
            var entrance = GameObject.Find("Room3_Entrance").transform;
            var old = entrance.Find("Ending");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Ending").transform;
            root.SetParent(entrance, false);
            root.SetPositionAndRotation(Vector3.zero, Quaternion.identity); // the entrance group is moved and turned

            var snow = SnowMaterial();
            var dark = StartRoomTool.Palette("M_Dark");

            // Snowy ground, reaching out to the backdrop; teleport and walk on the part inside the fence.
            var ground = StartRoomTool.Box(root, "Snow Ground", new Vector3(-45.5f, k_Ground - 0.1f, 16f), new Vector3(37.6f, 0.18f, 70f), snow);
            var cobble = GameObject.Find("Outside_Cobblestone").GetComponent<TeleportationArea>();
            var area = ground.AddComponent<TeleportationArea>();
            area.interactionLayers = cobble.interactionLayers;
            area.matchOrientation = cobble.matchOrientation;
            ground.GetComponent<MeshRenderer>().receiveGI = ReceiveGI.LightProbes;

            // Invisible fence so the player stays near the building.
            Fence(root, new Vector3(k_AreaMinX, 0f, 16f), new Vector3(0.2f, 8f, 32f));
            Fence(root, new Vector3((k_AreaMinX + k_AreaMaxX) * 0.5f, 0f, k_AreaMinZ), new Vector3(k_AreaMaxX - k_AreaMinX, 8f, 0.2f));
            Fence(root, new Vector3((k_AreaMinX + k_AreaMaxX) * 0.5f, 0f, k_AreaMaxZ), new Vector3(k_AreaMaxX - k_AreaMinX, 8f, 0.2f));

            // Banks of snow along the edges.
            var rng = new System.Random(11);
            for (var i = 0; i < 26; i++)
            {
                var edge = i % 3;
                var p = edge == 0
                    ? new Vector3(Mathf.Lerp(k_AreaMinX - 2f, -64f, (float)rng.NextDouble()), k_Ground, Mathf.Lerp(-12f, 44f, (float)rng.NextDouble()))
                    : new Vector3(Mathf.Lerp(k_AreaMinX, k_AreaMaxX - 2f, (float)rng.NextDouble()), k_Ground, edge == 1 ? k_AreaMinZ - 0.5f - (float)rng.NextDouble() * 3f : k_AreaMaxZ + 0.5f + (float)rng.NextDouble() * 3f);
                var s = 1.5f + (float)rng.NextDouble() * 3f;
                var mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                mound.name = "Snow Bank";
                mound.transform.SetParent(root, false);
                mound.transform.position = p;
                mound.transform.localScale = new Vector3(s * 1.6f, s * 0.45f, s);
                mound.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
                mound.GetComponent<Renderer>().sharedMaterial = snow;
                Object.DestroyImmediate(mound.GetComponent<Collider>());
            }

            // The night backdrop, moved far out and made big, plus one on each side. No rain: it's snowing.
            var backdrop = entrance.Find("Architecture/Exterior/Outside_Night").gameObject;
            var nightMat = OutsideNightMaterial(backdrop.GetComponent<Renderer>().sharedMaterial);
            backdrop.SetActive(false);
            Backdrop(root, nightMat, new Vector3(-66f, 10f, 16f), new Vector3(0.1f, 28f, 90f), 0f);
            Backdrop(root, nightMat, new Vector3(-46f, 10f, -24f), new Vector3(0.1f, 28f, 50f), -90f);
            Backdrop(root, nightMat, new Vector3(-46f, 10f, 56f), new Vector3(0.1f, 28f, 50f), 90f);

            // A dark lid of sky over it all.
            var sky = Custom("M_NightSky", "Universal Render Pipeline/Unlit");
            sky.SetColor("_BaseColor", nightMat.GetColor("_SkyTop"));
            EditorUtility.SetDirty(sky);
            var lid = StartRoomTool.Box(root, "Night Sky", new Vector3(-46f, 24f, 16f), new Vector3(41f, 0.1f, 81f), sky);
            Object.DestroyImmediate(lid.GetComponent<Collider>());
            lid.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Falling snow around the area.
            Snowfall(root);

            // Lamp post, sign, the boot on the step.
            var lampLight = LampPost(root, new Vector3(-36.5f, k_Ground, 9.5f));
            Sign(root, new Vector3(-35.5f, k_Ground, 21.5f));
            Boot(root, new Vector3(-28.1f, k_Ground, 17.4f), 25f);

            // Soft cold light so the snow reads in the dark.
            var fill = new GameObject("Outside Fill").AddComponent<Light>();
            fill.transform.SetParent(root, false);
            fill.transform.position = new Vector3(-36f, 3f, 16f);
            fill.type = LightType.Point;
            fill.color = new Color(0.55f, 0.68f, 0.95f);
            fill.intensity = 1.2f;
            fill.range = 22f;
            fill.lightmapBakeType = LightmapBakeType.Realtime;
            fill.shadows = LightShadows.None;

            // Northern lights.
            var auroraMat = AuroraMaterial();
            var aurora = new[]
            {
                Aurora(root, auroraMat, 0, new Vector3(-56f, 7f, -10f), new Vector3(-50f, 7f, 44f), 14f, 2.5f),
                Aurora(root, auroraMat, 1, new Vector3(-62f, 10f, -4f), new Vector3(-58f, 11f, 38f), 12f, 3.5f),
                Aurora(root, auroraMat, 2, new Vector3(-44f, 16f, 2f), new Vector3(-60f, 15f, 34f), 9f, 2f),
            };

            // Hans in the doorway, lit from behind.
            var hans = Hans(root, new Vector3(-28.8f, k_Ground, 15.7f));
            var hansLight = new GameObject("Hans Light").AddComponent<Light>();
            hansLight.transform.SetParent(root, false);
            hansLight.transform.position = new Vector3(-29.6f, -1.2f, 15.9f);
            hansLight.type = LightType.Point;
            hansLight.color = new Color(0.7f, 0.82f, 1f);
            hansLight.intensity = 4f;
            hansLight.range = 4f;
            hansLight.lightmapBakeType = LightmapBakeType.Realtime;
            hansLight.shadows = LightShadows.None;

            // Sound.
            var wind = Source(root, "Outside Wind", new Vector3(-36f, -2f, 16f), 30f, 6f);
            wind.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/StartRoom/Wind.wav");
            wind.loop = true;
            wind.playOnAwake = true;
            wind.volume = 0.2f;
            var door = Source(root, "Door Sound", new Vector3(-25.5f, -2f, 16f), 40f, 3f);
            var music = new GameObject("Ending Music").AddComponent<AudioSource>();
            music.transform.SetParent(root, false);
            music.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "EndingSting.wav");
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.volume = 0.55f;

            // The sequence, the fade, and the escape zone moved out so the player walks out first.
            var ending = root.gameObject.AddComponent<EndingSequence>();
            var fade = root.gameObject.AddComponent<ScreenFade>();
            var camera = GameObject.Find("XR Origin Hands (XR Rig)").GetComponentInChildren<Camera>();
            var fs = new SerializedObject(fade);
            fs.FindProperty("m_Material").objectReferenceValue = FadeMaterial();
            fs.FindProperty("m_Camera").objectReferenceValue = camera;
            fs.ApplyModifiedPropertiesWithoutUndo();

            var so = new SerializedObject(ending);
            StartRoomTool.SetArray(so.FindProperty("m_Aurora"), aurora);
            so.FindProperty("m_Wind").objectReferenceValue = wind;
            so.FindProperty("m_Music").objectReferenceValue = music;
            so.FindProperty("m_DoorSource").objectReferenceValue = door;
            so.FindProperty("m_SlamClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(k_Audio + "DoorSlam.wav");
            so.FindProperty("m_Hans").objectReferenceValue = hans;
            so.FindProperty("m_HansLight").objectReferenceValue = hansLight;
            so.ApplyModifiedPropertiesWithoutUndo();

            var gm = Object.FindFirstObjectByType<GameManager>();
            var gs = new SerializedObject(gm);
            gs.FindProperty("m_Ending").objectReferenceValue = ending;
            gs.ApplyModifiedPropertiesWithoutUndo();

            var zone = Object.FindFirstObjectByType<EscapeZone>();
            zone.transform.position = new Vector3(-36.5f, -1.9f, 16f);
            var box = zone.GetComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(13f, 6f, 30f); // x -43 .. -30: a few steps past the canopy

            EditorSceneManager.MarkSceneDirty(entrance.gameObject.scene);
        }

        static void Fence(Transform parent, Vector3 centre, Vector3 size)
        {
            var go = new GameObject("Fence");
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            go.AddComponent<BoxCollider>().size = size;
        }

        static void Backdrop(Transform parent, Material material, Vector3 centre, Vector3 size, float yaw)
        {
            var go = StartRoomTool.Box(parent, "Night Backdrop", centre, size, material);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static void Snowfall(Transform parent)
        {
            var go = new GameObject("Snowfall");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-35f, 6f, 16f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 12f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
            main.startColor = new Color(0.9f, 0.94f, 1f, 0.9f);
            main.gravityModifier = 0.02f;
            main.maxParticles = 3000;
            main.prewarm = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 220f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 0.5f, 40f);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.3f, 0.1f);
            velocity.y = new ParticleSystem.MinMaxCurve(-0.9f, -0.6f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.25f;
            noise.frequency = 0.3f;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SnowflakeMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Light LampPost(Transform parent, Vector3 foot)
        {
            var metal = StartRoomTool.Palette("M_Dark");
            StartRoomTool.Cylinder(parent, "Lamp Post", foot + Vector3.up * 2.1f, new Vector3(0.1f, 2.1f, 0.1f), Quaternion.identity, metal);
            StartRoomTool.Box(parent, "Lamp Arm", foot + new Vector3(0.3f, 4.15f, 0f), new Vector3(0.65f, 0.06f, 0.06f), metal);
            StartRoomTool.Box(parent, "Lamp Head", foot + new Vector3(0.6f, 4.08f, 0f), new Vector3(0.36f, 0.1f, 0.22f), metal);
            var glow = StartRoomTool.Box(parent, "Lamp Glow", foot + new Vector3(0.6f, 4.025f, 0f), new Vector3(0.3f, 0.01f, 0.17f),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Map/M_Emissive_Light.mat"));
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            var light = new GameObject("Lamp Light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.position = foot + new Vector3(0.6f, 3.9f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.76f, 0.45f);
            light.intensity = 6f;
            light.range = 9f;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.shadows = LightShadows.None;
            return light;
        }

        static void Sign(Transform parent, Vector3 foot)
        {
            var dark = StartRoomTool.Palette("M_Dark");
            StartRoomTool.Box(parent, "Sign Post L", foot + new Vector3(0f, 0.9f, -1.4f), new Vector3(0.1f, 1.8f, 0.1f), dark);
            StartRoomTool.Box(parent, "Sign Post R", foot + new Vector3(0f, 0.9f, 1.4f), new Vector3(0.1f, 1.8f, 0.1f), dark);
            var teal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/StartRoom/M_Poster_Teal.mat");
            StartRoomTool.Box(parent, "Sign Board", foot + new Vector3(0f, 1.75f, 0f), new Vector3(0.08f, 1.1f, 3.1f), teal);
            // Facing the building (+x), so the player reads it on the way out... and back.
            var rotation = Quaternion.Euler(0f, -90f, 0f);
            var face = foot + new Vector3(0.045f, 0f, 0f);
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/IBMPlexMono-SemiBold SDF.asset");
            var ink = AssetDatabase.LoadAssetAtPath<Material>("Assets/Fonts/IBMPlexMono-SemiBold Lit Ink.mat");
            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            StartRoomTool.Text(parent, "Sign Title", font, ink, "UiT", 4.2f, Color.white, face + Vector3.up * 2.0f, new Vector2(2.9f, 0.5f), rotation);
            StartRoomTool.Text(parent, "Sign Subtitle", sans, null, "The Arctic University of Norway\n<b>Campus Narvik</b>", 1.5f,
                new Color(0.85f, 0.92f, 0.94f), face + Vector3.up * 1.5f, new Vector2(2.9f, 0.4f), rotation);
        }

        static void Boot(Transform parent, Vector3 foot, float yaw)
        {
            var leather = StartRoomTool.Palette("M_Wood_Dark");
            var root = new GameObject("Hans's Boot").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw, 0f));
            Part(StartRoomTool.Cylinder(root, "Shaft", Vector3.zero, Vector3.one, Quaternion.identity, leather), new Vector3(0f, 0.2f, 0f), new Vector3(0.11f, 0.16f, 0.12f));
            Part(StartRoomTool.Box(root, "Foot", Vector3.zero, Vector3.one, leather), new Vector3(0f, 0.05f, 0.07f), new Vector3(0.1f, 0.08f, 0.27f));
            Part(StartRoomTool.Box(root, "Sole", Vector3.zero, Vector3.one, StartRoomTool.Palette("M_Dark")), new Vector3(0f, 0.008f, 0.07f), new Vector3(0.11f, 0.016f, 0.28f));
            foreach (var c in root.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(c);
        }

        static void Part(GameObject go, Vector3 local, Vector3 scale)
        {
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
        }

        // A pale one-legged soldier in a helmet, made of simple shapes.
        static GameObject Hans(Transform parent, Vector3 foot)
        {
            var mat = GhostMaterial();
            var root = new GameObject("Hans");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, -90f, 0f)); // facing out of the door
            var t = root.transform;
            void Shape(PrimitiveType type, string name, Vector3 local, Vector3 scale, Vector3 euler)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(t, false);
                go.transform.localPosition = local;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.transform.localScale = scale;
                go.GetComponent<Renderer>().sharedMaterial = mat;
                go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                Object.DestroyImmediate(go.GetComponent<Collider>());
            }
            Shape(PrimitiveType.Capsule, "Coat", new Vector3(0f, 1.15f, 0f), new Vector3(0.46f, 0.5f, 0.3f), Vector3.zero);
            Shape(PrimitiveType.Sphere, "Head", new Vector3(0f, 1.72f, 0f), new Vector3(0.2f, 0.24f, 0.22f), Vector3.zero);
            Shape(PrimitiveType.Sphere, "Helmet", new Vector3(0f, 1.8f, -0.01f), new Vector3(0.3f, 0.18f, 0.32f), Vector3.zero);
            Shape(PrimitiveType.Cylinder, "Helmet Rim", new Vector3(0f, 1.76f, -0.01f), new Vector3(0.34f, 0.01f, 0.36f), Vector3.zero);
            Shape(PrimitiveType.Capsule, "Arm L", new Vector3(-0.27f, 1.12f, 0f), new Vector3(0.11f, 0.32f, 0.11f), new Vector3(0f, 0f, -6f));
            Shape(PrimitiveType.Capsule, "Arm R", new Vector3(0.27f, 1.12f, 0.03f), new Vector3(0.11f, 0.32f, 0.11f), new Vector3(-8f, 0f, 6f));
            Shape(PrimitiveType.Capsule, "Leg", new Vector3(-0.1f, 0.42f, 0f), new Vector3(0.15f, 0.44f, 0.15f), Vector3.zero);
            Shape(PrimitiveType.Capsule, "Stump", new Vector3(0.12f, 0.6f, 0.04f), new Vector3(0.15f, 0.2f, 0.15f), new Vector3(-12f, 0f, 0f));
            Shape(PrimitiveType.Capsule, "Crutch", new Vector3(0.36f, 0.75f, 0.02f), new Vector3(0.04f, 0.75f, 0.04f), new Vector3(0f, 0f, 4f));
            return root;
        }

        static Renderer Aurora(Transform parent, Material material, int index, Vector3 from, Vector3 to, float height, float wave)
        {
            const int segments = 80;
            var vertices = new Vector3[(segments + 1) * 2];
            var uvs = new Vector2[vertices.Length];
            var triangles = new int[segments * 6];
            var side = Vector3.Cross(Vector3.up, (to - from).normalized);
            for (var i = 0; i <= segments; i++)
            {
                var k = i / (float)segments;
                var p = Vector3.Lerp(from, to, k) + side * (Mathf.Sin(k * Mathf.PI * 3f + index) * wave + Mathf.Sin(k * Mathf.PI * 7f + index * 2f) * wave * 0.3f);
                vertices[i * 2] = p;
                vertices[i * 2 + 1] = p + Vector3.up * height + side * wave * 0.4f;
                uvs[i * 2] = new Vector2(k, 0f);
                uvs[i * 2 + 1] = new Vector2(k, 1f);
                if (i < segments)
                {
                    var v = i * 2;
                    var tr = i * 6;
                    triangles[tr] = v;
                    triangles[tr + 1] = v + 1;
                    triangles[tr + 2] = v + 2;
                    triangles[tr + 3] = v + 1;
                    triangles[tr + 4] = v + 3;
                    triangles[tr + 5] = v + 2;
                }
            }
            var mesh = new Mesh { name = $"Aurora_{index}", vertices = vertices, uv = uvs, triangles = triangles };
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();
            var path = $"{k_Meshes}Aurora_{index}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);

            var go = new GameObject($"Northern Lights {index}", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_Seed", index * 1.7f);
            r.SetPropertyBlock(block);
            return r;
        }

        static AudioSource Source(Transform parent, string name, Vector3 position, float range, float min)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(parent, false);
            source.transform.position = position;
            StartRoomTool.Spatial(source, range);
            source.minDistance = min;
            return source;
        }

        // ------------------------------------------------------------------ materials

        static Material Lit(string name, Color color, float smoothness)
        {
            var path = k_Materials + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material Custom(string name, string shader)
        {
            var path = k_Materials + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find(shader));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = Shader.Find(shader);
            return mat;
        }

        static Material SnowMaterial() => Lit("M_Snow", new Color(0.78f, 0.83f, 0.9f), 0.35f);

        // Pale and faintly glowing, so he shows against the dark door.
        static Material GhostMaterial()
        {
            var mat = Lit("M_Ghost", new Color(0.45f, 0.52f, 0.6f), 0.1f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.32f, 0.42f, 0.55f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return mat;
        }

        static Material AuroraMaterial()
        {
            var mat = Custom("M_Aurora", "UiT/Aurora");
            mat.SetColor("_Low", new Color(0.2f, 1f, 0.55f));
            mat.SetColor("_High", new Color(0.55f, 0.25f, 0.9f));
            mat.SetFloat("_Intensity", 1f);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material FadeMaterial()
        {
            var mat = Custom("M_ScreenFade", "UiT/Screen Fade");
            mat.SetColor("_Color", Color.clear);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material SnowflakeMaterial()
        {
            var path = k_Materials + "M_Snowflake.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/FX_BeamDust.mat"));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, 1f));
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material OutsideNightMaterial(Material source)
        {
            var path = k_Materials + "M_Outside_Night.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(source);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.CopyPropertiesFromMaterial(source);
            mat.SetFloat("_Rain", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ morning

        static void BuildMorning()
        {
            var room = GameObject.Find("Start Room").transform;
            var old = room.Find("Morning");
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Morning").transform;
            root.SetParent(room, false);
            var sans = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");

            // Leaderboard on the back wall, right of the door, facing into the room.
            var back = Quaternion.Euler(0f, 180f, 0f);
            var boardCentre = new Vector3(0.9f, 1.5f, -1.5f);
            StartRoomTool.Box(root, "Leaderboard Board", boardCentre + new Vector3(0f, 0f, 0.01f), new Vector3(0.9f, 0.6f, 0.02f), StartRoomTool.Palette("M_Dark"));
            var lbText = StartRoomTool.Text(root, "Leaderboard Text", sans, null, "", 0.55f, new Color(0.9f, 0.92f, 0.94f),
                boardCentre + new Vector3(0f, 0f, 0.022f), new Vector2(0.8f, 0.5f), back);
            lbText.alignment = TextAlignmentOptions.TopLeft;
            var leaderboard = lbText.gameObject.AddComponent<LeaderboardBoard>();
            var ls = new SerializedObject(leaderboard);
            ls.FindProperty("m_Text").objectReferenceValue = lbText;
            ls.ApplyModifiedPropertiesWithoutUndo();

            // Morning only: Ida's note on the books, the results sheet, and the two buttons.
            var ida = StoryPapersTool.PlaceNote(root, "Note_IdaMorning", "Morning!",
                "Found you asleep at the desk AGAIN.\n\nThe cleaners say the power was out all night and someone kept walking the halls... with only one foot?\n\nBad dream? Coffee's on me.\n\n- Ida",
                new Vector3(0.37f, 1.2f, 1.08f), 14f);
            var results = StoryPapersTool.PlaceNote(root, "Results Sheet", "Your results",
                "Escaped in 00:00\nScore: 000\n\nStory notes read: 5/5\nNarvik facts found: 5/5\nFinding hints: off\n\nYou are a: Hans's best friend\n\n#1 on the leaderboard!",
                new Vector3(-0.45f, 1.2f, 0.98f), 10f);
            var body = results.transform.Find("Body") ?? FindDeep(results.transform, "Body");
            var bodyText = body.GetComponent<TMP_Text>();
            // Runtime text: let it size itself up to the size worked out for the longest version above.
            bodyText.fontSizeMax = bodyText.fontSize;
            bodyText.fontSizeMin = bodyText.fontSize * 0.5f;
            bodyText.enableAutoSizing = true;

            var buttons = new GameObject("Morning Buttons").transform;
            buttons.SetParent(root, false);
            const float wall = 2.5f;
            StartRoomTool.Box(buttons, "Button Plate", new Vector3(0f, 1.32f, wall - 0.006f), new Vector3(0.5f, 0.2f, 0.012f), StartRoomTool.Palette("M_Wall_Mid"));
            var newPlayer = StartRoomTool.Button(buttons, "New Player Button", new Vector3(-0.12f, 1.3f, wall - 0.012f), Quaternion.identity);
            var quit = StartRoomTool.Button(buttons, "Quit Button", new Vector3(0.12f, 1.3f, wall - 0.012f), Quaternion.identity);
            var ink = new Color(0.12f, 0.12f, 0.14f);
            StartRoomTool.Text(buttons, "New Player Label", sans, null, "<b>NEW PLAYER</b>", 0.2f, ink, new Vector3(-0.12f, 1.39f, wall - 0.014f), new Vector2(0.2f, 0.03f), Quaternion.identity);
            StartRoomTool.Text(buttons, "Quit Label", sans, null, "<b>QUIT</b>", 0.2f, ink, new Vector3(0.12f, 1.39f, wall - 0.014f), new Vector2(0.2f, 0.03f), Quaternion.identity);

            // The wake-up itself.
            var go = new GameObject("Wake Up");
            go.transform.SetParent(root, false);
            var fade = go.AddComponent<ScreenFade>();
            var rigCamera = GameObject.Find("Complete XR Origin Set Up Hands Variant").GetComponentInChildren<Camera>();
            var fs = new SerializedObject(fade);
            fs.FindProperty("m_Material").objectReferenceValue = FadeMaterial();
            fs.FindProperty("m_Camera").objectReferenceValue = rigCamera;
            fs.ApplyModifiedPropertiesWithoutUndo();

            var wake = go.AddComponent<MorningWakeUp>();
            var so = new SerializedObject(wake);
            so.FindProperty("m_Clock").objectReferenceValue = Object.FindFirstObjectByType<WallClock>();
            so.FindProperty("m_Leaderboard").objectReferenceValue = leaderboard;
            StartRoomTool.SetArray(so.FindProperty("m_MorningOnly"), new Object[] { ida, results, buttons.gameObject });
            so.FindProperty("m_Results").objectReferenceValue = bodyText;
            so.FindProperty("m_Training").objectReferenceValue = Object.FindFirstObjectByType<TrainingBoard>();
            so.FindProperty("m_TrainingText").objectReferenceValue = GameObject.Find("Training Board Text").GetComponent<TMP_Text>();
            so.FindProperty("m_NewPlayerButton").objectReferenceValue = newPlayer;
            so.FindProperty("m_QuitButton").objectReferenceValue = quit;
            so.FindProperty("m_Fade").objectReferenceValue = fade;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Hidden until the morning.
            ida.SetActive(false);
            results.SetActive(false);
            buttons.gameObject.SetActive(false);
            EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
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
    }
}
