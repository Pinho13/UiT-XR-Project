using System;
using UnityEngine;

namespace UiTEscapeRoom.Effects
{
    /// <summary>What a struck surface is made of, which decides its dust, chips and sounds.</summary>
    public enum Surface
    {
        Hard,
        Wood,
        Brick,
    }

    /// <summary>
    /// Shared impact effects: dust puffs, flying chips and splinters, and pooled 3D sounds for each kind of
    /// <see cref="Surface"/>. One lives in the scene; anything can call the static methods.
    /// </summary>
    public class ImpactEffects : MonoBehaviour
    {
        [Serializable]
        public class SurfaceSettings
        {
            [Tooltip("Dust colour (alpha is the dust's opacity).")]
            public Color dust = new Color(0.6f, 0.56f, 0.5f, 0.5f);

            [Tooltip("Chip colours; each chip picks one.")]
            public Color[] chips = { Color.gray };

            [Tooltip("Splinters instead of chunky chips (wood).")]
            public bool splinters;

            [Tooltip("Played on every hit.")]
            public AudioClip[] hit;

            [Tooltip("Played when something breaks.")]
            public AudioClip[] breakClips;

            [Tooltip("Played when loose debris lands.")]
            public AudioClip[] debris;
        }

        [SerializeField, Tooltip("Soft, alpha-blended dust particles.")]
        Material m_DustMaterial;

        [SerializeField, Tooltip("Lit material for chips and debris; tinted per piece.")]
        Material m_ChipMaterial;

        [SerializeField]
        SurfaceSettings m_Hard = new SurfaceSettings();

        [SerializeField]
        SurfaceSettings m_Wood = new SurfaceSettings();

        [SerializeField]
        SurfaceSettings m_Brick = new SurfaceSettings();

        [SerializeField, Tooltip("Long low rumble for something big collapsing.")]
        AudioClip m_CollapseClip;

        [SerializeField, Range(0f, 1f)]
        float m_Volume = 1f;

        static ImpactEffects s_Instance;

        ParticleSystem m_Dust;
        ParticleSystem m_Chips;
        ParticleSystem m_Splinters;
        AudioSource[] m_Sources;
        int m_NextSource;

        /// <summary>Whether impact effects are set up in the scene.</summary>
        public static bool exists => s_Instance != null;

        public static Material chipMaterial => s_Instance != null ? s_Instance.m_ChipMaterial : null;

        void Awake()
        {
            s_Instance = this;
            m_Dust = MakeDust();
            m_Chips = MakeChips("Chips", ChunkMeshes.Chunk(), 1f);
            m_Splinters = MakeChips("Splinters", ChunkMeshes.Splinter(), 0.6f);

            m_Sources = new AudioSource[10];
            for (var i = 0; i < m_Sources.Length; i++)
            {
                var go = new GameObject("Impact Audio " + i);
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 1f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.minDistance = 1.2f;
                source.maxDistance = 30f;
                source.dopplerLevel = 0f;
                m_Sources[i] = source;
            }
        }

        void OnDestroy()
        {
            if (s_Instance == this)
                s_Instance = null;
        }

        // ---- Public API ------------------------------------------------------------------------------

        /// <summary>
        /// A hit on a surface: dust, chips flying back toward the hitter, and a sound.
        /// </summary>
        /// <param name="strength">0 for a tap, 1 for a full swing.</param>
        /// <param name="broke">Whether something broke, which adds more debris and the break sound.</param>
        public static void Hit(Surface surface, Vector3 point, Vector3 normal, float strength, bool broke = false)
        {
            if (s_Instance == null)
                return;
            var s = s_Instance.Settings(surface);
            var dustCount = Mathf.RoundToInt(Mathf.Lerp(6f, 16f, strength) * (broke ? 1.8f : 1f));
            s_Instance.EmitDust(point + normal * 0.03f, normal, s.dust, dustCount, Mathf.Lerp(0.08f, 0.16f, strength), broke ? 0.9f : 0.5f);
            var chips = Mathf.RoundToInt(Mathf.Lerp(6f, 18f, strength) * (broke ? 2f : 1f));
            s_Instance.EmitChips(s.splinters ? s_Instance.m_Splinters : s_Instance.m_Chips, point + normal * 0.02f, normal, s.chips, chips, strength, s.splinters);
            s_Instance.Play(s.hit, point, Mathf.Lerp(0.45f, 1f, strength), 0.9f, 1.1f);
            if (broke)
                s_Instance.Play(s.breakClips, point, 1f, 0.92f, 1.08f);
        }

        /// <summary>A soft trickle of dust, e.g. falling from mortar joints above a hit.</summary>
        public static void DustTrickle(Surface surface, Vector3 point, int count)
        {
            if (s_Instance == null)
                return;
            s_Instance.EmitDust(point, Vector3.down, s_Instance.Settings(surface).dust, count, 0.06f, 0.12f);
        }

        /// <summary>A big dust cloud and rumble for something collapsing over <paramref name="size"/>.</summary>
        public static void Collapse(Surface surface, Vector3 centre, Vector3 normal, Vector2 size)
        {
            if (s_Instance == null)
                return;
            var s = s_Instance.Settings(surface);
            var right = Vector3.Cross(Vector3.up, normal).normalized;
            for (var i = 0; i < 40; i++)
            {
                var offset = right * UnityEngine.Random.Range(-0.5f, 0.5f) * size.x + Vector3.up * UnityEngine.Random.Range(-0.5f, 0.5f) * size.y;
                s_Instance.EmitDust(centre + offset + normal * 0.1f, normal, s.dust, 2, 0.3f, 1.1f);
            }
            s_Instance.EmitChips(s.splinters ? s_Instance.m_Splinters : s_Instance.m_Chips, centre, normal, s.chips, 70, 1f, s.splinters);
            s_Instance.Play(new[] { s_Instance.m_CollapseClip }, centre, 1f, 0.95f, 1.05f);
            s_Instance.Play(s.breakClips, centre, 1f, 0.8f, 0.9f);
        }

        /// <summary>A small clack when a loose piece lands.</summary>
        public static void DebrisTick(Vector3 point, float strength, Surface surface)
        {
            if (s_Instance == null)
                return;
            s_Instance.Play(s_Instance.Settings(surface).debris, point, Mathf.Lerp(0.15f, 0.6f, strength), 0.85f, 1.25f);
        }

        /// <summary>A random chip colour for a surface, for debris pieces.</summary>
        public static Color ChipColor(Surface surface)
        {
            if (s_Instance == null)
                return Color.gray;
            var chips = s_Instance.Settings(surface).chips;
            return chips.Length == 0 ? Color.gray : chips[UnityEngine.Random.Range(0, chips.Length)];
        }

        // ---- Internals -------------------------------------------------------------------------------

        SurfaceSettings Settings(Surface surface)
        {
            switch (surface)
            {
                case Surface.Wood: return m_Wood;
                case Surface.Brick: return m_Brick;
                default: return m_Hard;
            }
        }

        void Play(AudioClip[] clips, Vector3 point, float volume, float minPitch, float maxPitch)
        {
            if (clips == null || clips.Length == 0)
                return;
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip == null)
                return;
            var source = m_Sources[m_NextSource];
            m_NextSource = (m_NextSource + 1) % m_Sources.Length;
            source.transform.position = point;
            source.pitch = UnityEngine.Random.Range(minPitch, maxPitch);
            source.PlayOneShot(clip, volume * m_Volume);
        }

        void EmitDust(Vector3 point, Vector3 normal, Color color, int count, float size, float speed)
        {
            var emit = new ParticleSystem.EmitParams();
            for (var i = 0; i < count; i++)
            {
                emit.position = point + UnityEngine.Random.insideUnitSphere * 0.03f;
                emit.velocity = (normal + UnityEngine.Random.insideUnitSphere * 0.9f).normalized * speed * UnityEngine.Random.Range(0.3f, 1f);
                emit.startSize = size * UnityEngine.Random.Range(0.6f, 1.4f);
                emit.startLifetime = UnityEngine.Random.Range(1.2f, 2.6f);
                emit.startColor = color * new Color(1f, 1f, 1f, UnityEngine.Random.Range(0.6f, 1f));
                emit.rotation = UnityEngine.Random.Range(0f, 360f);
                m_Dust.Emit(emit, 1);
            }
        }

        void EmitChips(ParticleSystem system, Vector3 point, Vector3 normal, Color[] colors, int count, float strength, bool splinters)
        {
            var emit = new ParticleSystem.EmitParams();
            for (var i = 0; i < count; i++)
            {
                emit.position = point + UnityEngine.Random.insideUnitSphere * 0.02f;
                var dir = (normal * 1.2f + UnityEngine.Random.insideUnitSphere + Vector3.up * 0.3f).normalized;
                emit.velocity = dir * Mathf.Lerp(1.5f, 3.8f, strength) * UnityEngine.Random.Range(0.5f, 1.2f);
                var s = UnityEngine.Random.Range(0.008f, 0.03f) * (splinters ? 2.2f : 1f);
                emit.startSize3D = splinters ? new Vector3(s * 0.5f, s * 0.4f, s * 1.8f) : new Vector3(s, s * UnityEngine.Random.Range(0.6f, 1f), s * UnityEngine.Random.Range(0.7f, 1.2f));
                emit.startLifetime = UnityEngine.Random.Range(1.5f, 3.5f);
                emit.startColor = colors.Length > 0 ? colors[UnityEngine.Random.Range(0, colors.Length)] : Color.gray;
                emit.rotation3D = UnityEngine.Random.rotation.eulerAngles;
                emit.angularVelocity3D = UnityEngine.Random.insideUnitSphere * 720f;
                system.Emit(emit, 1);
            }
        }

        ParticleSystem MakeDust()
        {
            var go = new GameObject("Impact Dust");
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1000;
            main.gravityModifier = 0.02f;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var velocity = ps.limitVelocityOverLifetime;
            velocity.enabled = true;
            velocity.limit = 0.05f;
            velocity.dampen = 0.08f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 2.6f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = m_DustMaterial;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ps.Play();
            return ps;
        }

        ParticleSystem MakeChips(string name, Mesh mesh, float bounce)
        {
            var go = new GameObject("Impact " + name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 800;
            main.gravityModifier = 1f;
            main.startSize3D = true;
            main.startRotation3D = true;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;

            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.Medium;
            collision.dampen = 0.45f;
            collision.bounce = 0.25f * bounce;
            collision.lifetimeLoss = 0f;
            collision.radiusScale = 0.6f;

            var rotation = ps.rotationOverLifetime;
            rotation.enabled = false;

            // Shrink away at the very end of their life.
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.85f, 1f), new Keyframe(1f, 0f)));

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.sharedMaterial = m_ChipMaterial;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            return ps;
        }
    }
}
