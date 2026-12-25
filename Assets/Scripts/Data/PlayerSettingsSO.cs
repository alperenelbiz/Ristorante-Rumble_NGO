using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "PlayerSettings", menuName = "RistoranteRumble/PlayerSettings")]
    public class PlayerSettingsSO : ScriptableObject
    {
        [Header("Movement")]
        [Min(0f)] public float moveSpeed = 5f;
        [Min(0f)] public float sprintSpeed = 8f;
        [Min(0f)] public float rotationSpeed = 10f;
        [Min(0f)] public float jumpForce = 5f;

        [Header("Night Look")]
        [Tooltip("Degrees per pixel the mouse moves.")]
        [Min(0f)] public float lookSensitivity = 0.12f;
        [Range(0f, 89f)] public float maxLookUp = 40f;
        [Range(0f, 89f)] public float maxLookDown = 60f;

        [Header("Interaction")]
        [Tooltip("How far E reaches. The server allows a little more, because the player keeps moving.")]
        [Min(0f)] public float interactRange = 2.5f;
    }
}
