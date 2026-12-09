using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>What a hammer struck, and how hard.</summary>
    public struct HammerHit
    {
        /// <summary>Where the head touched the surface.</summary>
        public Vector3 point;

        /// <summary>Surface normal at the hit point, facing the hammer.</summary>
        public Vector3 normal;

        /// <summary>Velocity of the head at impact, in metres per second.</summary>
        public Vector3 velocity;

        /// <summary>0 for the lightest counted tap, 1 for the hardest swing.</summary>
        public float strength;

        /// <summary>Whether the swing was fast enough to do damage.</summary>
        public bool strong;

        /// <summary>The collider that was struck.</summary>
        public Collider collider;
    }

    /// <summary>Something that reacts to being struck with the <see cref="Hammer"/>.</summary>
    public interface IHammerTarget
    {
        /// <summary>
        /// Called once per swing that lands on this object. The target plays its own effects and sounds;
        /// the hammer adds haptics and camera shake.
        /// </summary>
        void OnHammerHit(HammerHit hit);
    }
}
