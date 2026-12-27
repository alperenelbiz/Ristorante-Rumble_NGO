using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>Loads the player's settings once, before anything asks for them.</summary>
    [DefaultExecutionOrder(-1000)]
    public class GameSettingsLoader : MonoBehaviour
    {
        [SerializeField] private GameOptionsSO options;

        private void Awake()
        {
            if (GameSettings.Options == null) GameSettings.Load(options);
        }
    }
}
