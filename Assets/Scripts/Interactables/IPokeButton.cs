using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// A button the player presses with a finger. Lets the hand assist find it, reach for it and press it
    /// even when the finger is a little off.
    /// </summary>
    public interface IPokeButton
    {
        /// <summary>Centre of the button's face.</summary>
        Vector3 pressPoint { get; }

        /// <summary>Direction the button's face points, toward the player.</summary>
        Vector3 pressNormal { get; }

        /// <summary>Presses the button. Repeated presses within a short time are ignored.</summary>
        void Press();
    }
}
