using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class AmmoView : MonoBehaviour
    {
        [SerializeField] private TMP_Text count;
        [SerializeField] private TMP_Text state;

        private Shown<(int, int, bool)> shown;

        public void Show(int ammo, int magazineSize, bool reloading)
        {
            if (!shown.Changes((ammo, magazineSize, reloading))) return;

            count.text = $"{ammo} / {magazineSize}";
            state.text = reloading ? "Reloading..." : ammo <= 0 ? "Empty!" : "Ammo";
        }
    }
}
