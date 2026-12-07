using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace UiTEscapeRoom.Interactables
{
    /// <summary>
    /// Square zone where the player drops the hammer pieces. Each released piece snaps into a slot;
    /// when all pieces are in, they are replaced by a working hammer.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class HammerAssemblyZone : MonoBehaviour
    {
        [SerializeField, Tooltip("How many pieces are needed to build the hammer.")]
        int m_RequiredPieces = 3;

        [SerializeField, Tooltip("Where placed pieces snap to, in order.")]
        Transform[] m_Slots;

        [SerializeField, Tooltip("Hammer created when all pieces are placed.")]
        GameObject m_HammerPrefab;

        [SerializeField, Tooltip("Where the hammer appears.")]
        Transform m_HammerSpawnPoint;

        [SerializeField, Tooltip("Optional label showing progress.")]
        TMP_Text m_Label;

        [SerializeField, Tooltip("Optional outline renderers tinted when the hammer is built.")]
        Renderer[] m_OutlineRenderers;

        [SerializeField]
        Material m_CompleteOutlineMaterial;

        [SerializeField, Tooltip("Spatial audio source for zone sounds.")]
        AudioSource m_AudioSource;

        [SerializeField]
        AudioClip m_PlaceClip;

        [SerializeField]
        AudioClip m_AssembleClip;

        readonly HashSet<HammerPiece> m_PiecesInside = new HashSet<HammerPiece>();
        readonly List<HammerPiece> m_PlacedPieces = new List<HammerPiece>();
        bool m_Assembled;

        public int placedCount => m_PlacedPieces.Count;
        public bool isAssembled => m_Assembled;

        void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            UpdateLabel();
        }

        void OnTriggerEnter(Collider other)
        {
            var piece = GetPiece(other);
            if (piece != null)
                m_PiecesInside.Add(piece);
        }

        void OnTriggerExit(Collider other)
        {
            var piece = GetPiece(other);
            if (piece != null)
                m_PiecesInside.Remove(piece);
        }

        void Update()
        {
            if (m_Assembled || m_PiecesInside.Count == 0)
                return;

            // Copy, because TryPlace changes the set.
            foreach (var piece in new List<HammerPiece>(m_PiecesInside))
                TryPlace(piece);
        }

        /// <summary>
        /// Locks a released piece into the next free slot. Pieces still in the player's hand are left alone.
        /// </summary>
        public void TryPlace(HammerPiece piece)
        {
            if (m_Assembled || piece == null || piece.isPlaced)
                return;

            if (piece.isHeld)
            {
                // Still in the player's hand: wait until it is let go inside the zone.
                return;
            }

            var slot = m_Slots != null && m_PlacedPieces.Count < m_Slots.Length ? m_Slots[m_PlacedPieces.Count] : transform;
            piece.LockInto(slot);
            m_PlacedPieces.Add(piece);
            m_PiecesInside.Remove(piece);

            if (m_PlacedPieces.Count >= m_RequiredPieces)
            {
                Assemble();
            }
            else
            {
                Play(m_PlaceClip);
                UpdateLabel();
                Game.GameManager.TryAddScore(50, $"{piece.pieceName} placed");
            }
        }

        void Assemble()
        {
            m_Assembled = true;

            foreach (var piece in m_PlacedPieces)
                piece.gameObject.SetActive(false);

            if (m_HammerPrefab != null)
            {
                var spawn = m_HammerSpawnPoint != null ? m_HammerSpawnPoint : transform;
                Instantiate(m_HammerPrefab, spawn.position, spawn.rotation);
            }

            if (m_CompleteOutlineMaterial != null)
            {
                foreach (var outline in m_OutlineRenderers)
                {
                    if (outline != null)
                        outline.sharedMaterial = m_CompleteOutlineMaterial;
                }
            }

            Play(m_AssembleClip);
            UpdateLabel();
            Game.GameManager.TryAddScore(150, "Hammer assembled");
        }

        void UpdateLabel()
        {
            if (m_Label == null)
                return;

            m_Label.text = m_Assembled
                ? "HAMMER ASSEMBLED"
                : $"PIECES {m_PlacedPieces.Count}/{m_RequiredPieces}";
        }

        void Play(AudioClip clip)
        {
            if (m_AudioSource != null && clip != null)
                m_AudioSource.PlayOneShot(clip);
        }

        static HammerPiece GetPiece(Collider other)
        {
            if (other.attachedRigidbody != null)
                return other.attachedRigidbody.GetComponent<HammerPiece>();

            return other.GetComponentInParent<HammerPiece>();
        }
    }
}
