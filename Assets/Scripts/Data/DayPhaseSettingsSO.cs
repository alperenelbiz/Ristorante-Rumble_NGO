using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "DayPhaseSettings", menuName = "RistoranteRumble/DayPhaseSettings")]
    public class DayPhaseSettingsSO : ScriptableObject
    {
        [Header("Economy")]
        public int startingMoney = 200;

        [Header("Kitchen")]
        public float burnTimeAfterDone = 15f;
    }
}
