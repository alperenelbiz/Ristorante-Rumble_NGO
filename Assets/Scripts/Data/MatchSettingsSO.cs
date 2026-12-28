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
        [Tooltip("At this many points the last chance of the rival starts: the rest of the round and the whole next one. Then the match ends.")]
        [Range(51, 100)] public int reputationToWin = 70;
        [Tooltip("The last chance ends when the leading team falls below this many points. Lower than the points above, so that a team going up and down around them does not start it again and again. Never counts as more than them.")]
        [Range(51, 100)] public int lastChanceEndsBelow = 65;
        [Tooltip("The match ends after this many rounds. More reputation wins, then more money. A round takes about 3 minutes.")]
        [Min(1)] public int maxRounds = 7;

        [Header("End")]
        [Tooltip("When everyone in a team has left, the other team wins after this many seconds.")]
        [Min(0f)] public float emptyTeamTimeout = 20f;
        [Tooltip("When everyone in a team has left this many seconds into the first day at the latest, nobody has served yet and enough players are left to start, the match waits for players again. A crash in the countdown is only noticed after about 10 seconds.")]
        [Min(0f)] public float restartWithin = 15f;
        [Tooltip("Seconds between the end of the match and the return to the lobby room.")]
        [Min(1f)] public float returnDelay = 10f;

        /// <summary>What a team needs to keep the last chance of its rival running.</summary>
        public int ReputationToStayAhead => Mathf.Min(lastChanceEndsBelow, reputationToWin);
    }
}
