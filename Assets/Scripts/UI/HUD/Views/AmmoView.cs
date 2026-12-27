using TMPro;
using UnityEngine;

namespace RistoranteRumble
{
    public class AmmoView : MonoBehaviour
    {
        [SerializeField] private TMP_Text count;
        [SerializeField] private TMP_Text state;

        public void Show(int ammo, int magazineSize, bool reloading)
        {
            count.text = $"{ammo} / {magazineSize}";
            state.text = reloading ? "Reloading..." : ammo <= 0 ? "Empty!" : "Ammo";
        }
    }
}
