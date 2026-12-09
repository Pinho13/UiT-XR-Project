using System.Collections.Generic;
using UiTEscapeRoom.Environment;
using UiTEscapeRoom.Interactables;
using UiTEscapeRoom.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using Object = UnityEngine.Object;

namespace UiTEscapeRoom.EditorTools
{
    /// <summary>
    /// Sets up the game's sound: locked doors that rattle and say so, the player's footsteps and breathing,
    /// the hammer's whoosh, a low drone and the odd sound somewhere in the building.
    /// </summary>
    /// <remarks>Open the Map scene first. Safe to run again.</remarks>
    public static class SoundTool
    {
        const string k_RigPrefab = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Hands Variant.prefab";
        const string k_HammerPrefab = "Assets/Prefabs/Interactables/Hammer.prefab";

        [MenuItem("UiT/Set Up Sounds")]
        public static void SetUp()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.name != "Map")
            {
                Debug.LogError("Set Up Sounds: open the Map scene first.");
                return;
            }

            // Doors with nothing behind them.
            var rattles = Clips("Assets/Audio/Doors/LockedRattle_1.wav", "Assets/Audio/Doors/LockedRattle_2.wav", "Assets/Audio/Doors/LockedRattle_3.wav");
            var count = 0;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.gameObject.scene != scene)
                    continue;
                switch (t.name)
                {
                    case "Office_Door_1":
                    case "Office_Door_2":
                    case "Office_Door_4":
                        count += Lock(t.Find("Leaf"), t.Find("Handle"), "Door locked", rattles);
                        break;
                    case "Door_MidFloor":
                        count += Lock(t.Find("Leaf"), null, "Door locked", rattles);
                        break;
                    case "Lounge_Door":
                    case "Service_Door":
                    case "Office_Door_Glazed":
                    case "Narrow_Door_HalfLanding":
                        count += Lock(t, null, "Door locked", rattles);
                        break;
                    case "Elevator_Door":
                        count += Lock(t, null, "The elevator has no power", rattles);
                        break;
                }
            }

            // A low drone under everything, and the building's own noises.
            var old = GameObject.Find("Building Ambience");
            if (old != null)
                Object.DestroyImmediate(old);
            var ambience = new GameObject("Building Ambience");
            var drone = ambience.AddComponent<AudioSource>();
            drone.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/Drone.wav");
            drone.loop = true;
            drone.playOnAwake = true;
            drone.spatialBlend = 0f;
            drone.volume = 0.22f;
            var events = ambience.AddComponent<AmbientEvents>();
            var so = new SerializedObject(events);
            SetArray(so.FindProperty("m_Clips"), Clips("Assets/Audio/Ambience/Creak_1.wav", "Assets/Audio/Ambience/Creak_2.wav",
                "Assets/Audio/Ambience/PipeKnock_1.wav", "Assets/Audio/Ambience/PipeKnock_2.wav", "Assets/Audio/Ending/DoorSlam.wav"));
            so.FindProperty("m_Steps").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Ambience/HansSteps.wav");
            so.FindProperty("m_Drone").objectReferenceValue = drone;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The player: footsteps and breathing (both scenes use this rig).
            var rigRoot = PrefabUtility.LoadPrefabContents(k_RigPrefab);
            var steps = Ensure<PlayerFootsteps>(rigRoot);
            var ss = new SerializedObject(steps);
            SetArray(ss.FindProperty("m_Steps"), Clips("Assets/Audio/Player/Footstep_1.wav", "Assets/Audio/Player/Footstep_2.wav",
                "Assets/Audio/Player/Footstep_3.wav", "Assets/Audio/Player/Footstep_4.wav"));
            ss.ApplyModifiedPropertiesWithoutUndo();
            var breathing = Ensure<PlayerBreathing>(rigRoot);
            var bs = new SerializedObject(breathing);
            SetArray(bs.FindProperty("m_In"), Clips("Assets/Audio/Player/BreathIn_1.wav", "Assets/Audio/Player/BreathIn_2.wav"));
            SetArray(bs.FindProperty("m_Out"), Clips("Assets/Audio/Player/BreathOut_1.wav", "Assets/Audio/Player/BreathOut_2.wav"));
            bs.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(rigRoot, k_RigPrefab);
            PrefabUtility.UnloadPrefabContents(rigRoot);

            // The hammer's whoosh.
            var hammerRoot = PrefabUtility.LoadPrefabContents(k_HammerPrefab);
            foreach (var hammer in hammerRoot.GetComponentsInChildren<Hammer>(true))
            {
                var hs = new SerializedObject(hammer);
                SetArray(hs.FindProperty("m_WhooshClips"), Clips("Assets/Audio/Player/Whoosh_1.wav", "Assets/Audio/Player/Whoosh_2.wav"));
                hs.ApplyModifiedPropertiesWithoutUndo();
            }
            PrefabUtility.SaveAsPrefabAsset(hammerRoot, k_HammerPrefab);
            PrefabUtility.UnloadPrefabContents(hammerRoot);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"Sounds set up: {count} locked doors.");
        }

        static int Lock(Transform door, Transform handle, string message, Object[] rattles)
        {
            if (door == null)
                return 0;
            var go = door.gameObject;
            if (go.GetComponent<Collider>() == null)
                go.AddComponent<BoxCollider>();
            if (go.GetComponent<XRSimpleInteractable>() == null)
                go.AddComponent<XRSimpleInteractable>();
            var audio = Ensure<AudioSource>(go);
            audio.playOnAwake = false;
            audio.spatialBlend = 1f;
            audio.rolloffMode = AudioRolloffMode.Linear;
            audio.minDistance = 1f;
            audio.maxDistance = 12f;
            audio.dopplerLevel = 0f;
            var locked = Ensure<LockedDoor>(go);
            var so = new SerializedObject(locked);
            so.FindProperty("m_Message").stringValue = message;
            so.FindProperty("m_Handle").objectReferenceValue = handle;
            so.FindProperty("m_AudioSource").objectReferenceValue = audio;
            SetArray(so.FindProperty("m_RattleClips"), rattles);
            so.ApplyModifiedPropertiesWithoutUndo();
            return 1;
        }

        static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static Object[] Clips(params string[] paths)
        {
            var list = new List<Object>();
            foreach (var p in paths)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(p);
                if (clip != null)
                    list.Add(clip);
                else
                    Debug.LogWarning("Set Up Sounds: missing " + p);
            }
            return list.ToArray();
        }

        static void SetArray(SerializedProperty list, Object[] items)
        {
            list.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++)
                list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
