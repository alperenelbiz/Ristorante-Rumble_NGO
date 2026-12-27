using UnityEngine;

namespace RistoranteRumble
{
    [CreateAssetMenu(fileName = "MatchSettings", menuName = "RistoranteRumble/MatchSettings")]
    public class MatchSettingsSO : ScriptableObject
    {
        [Header("Reputation, 100 points shared by both teams. Served orders: see the recipes")]
        [Tooltip("Points a team loses when a customer runs out of patience.")]
        [Min(0)] public int lostCustomerPenalty = 2;
        [Tooltip("Points a team gains for killing a rival.")]
        [Min(0)] public int killGain = 1;
        [Tooltip("Points the team of the dead player loses. Comes on top of the gain of the killer.")]
        [Min(0)] public int deathPenalty = 1;

        [Header("Winning")]
        [Tooltip("A team with this many points wins, unless the rival gets it below this before the end of the next round.")]
        [Range(51, 100)] public int reputationToWin = 70;
        [Tooltip("The match ends after this many rounds. More reputation wins, then more money. A round takes about 3 minutes.")]
        [Min(1)] public int maxRounds = 7;

        [Header("End")]
        [Tooltip("When everyone in a team has left, the other team wins after this many seconds.")]
        [Min(0f)] public float emptyTeamTimeout = 20f;
        [Tooltip("Seconds between the end of the match and the return to the lobby room.")]
        [Min(1f)] public float returnDelay = 10f;
    }
}
