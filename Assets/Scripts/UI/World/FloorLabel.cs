using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>The name of a place on the floor. By day only, and not below a station that shows its own state.</summary>
    [RequireComponent(typeof(Canvas))]
    public class FloorLabel : MonoBehaviour
    {
        private Canvas canvas;
        private CookingStation station;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            station = GetComponentInParent<CookingStation>();
        }

        private void Update()
        {
            bool night = GameManager.Instance != null && CameraManager.IsNightView(GameManager.Instance.CurrentState.Value);
            canvas.enabled = !night && (station == null || station.IsIdle);
        }
    }
}
