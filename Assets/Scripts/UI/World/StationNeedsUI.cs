using System.Collections.Generic;
using UnityEngine;

namespace RistoranteRumble
{
    /// <summary>
    /// Shows above every station that waits for ingredients what its recipe needs.
    /// One object for all stations, so the stations do not have to know about it.
    /// </summary>
    public class StationNeedsUI : MonoBehaviour
    {
        [Tooltip("Copied for every station.")]
        [SerializeField] private StationNeedsView template;
        [Tooltip("How high above the floor the lower edge of the list floats, in metres.")]
        [SerializeField] private float height = 1.6f;

        private readonly Dictionary<CookingStation, StationNeedsView> views = new();

        private void Awake() => template.gameObject.SetActive(false);

        // Late, so the camera already stands where this frame shows it
        private void LateUpdate()
        {
            foreach (var restaurant in RestaurantRegistry.All)
                foreach (var station in restaurant.CookingStations)
                    if (station != null) Refresh(station);
        }

        private void Refresh(CookingStation station)
        {
            views.TryGetValue(station, out var view);
            if (!station.IsWaiting)
            {
                if (view != null) view.gameObject.SetActive(false);
                return;
            }

            if (view == null)
                views[station] = view = Instantiate(template, transform);
            view.gameObject.SetActive(true);
            view.transform.position = station.transform.position + Vector3.up * height;
            if (Camera.main != null) view.transform.forward = Camera.main.transform.forward;
            view.Show(station.StationState.Value);
        }
    }
}
