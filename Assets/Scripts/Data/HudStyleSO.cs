using UnityEngine;

namespace RistoranteRumble
{
    // Numbers are saved in scenes and prefabs: add new ones at the end
    public enum HudColor
    {
        Paper,
        Ink,
        Wood,
        WoodLine,
        Cream,
        Accent,
        Quiet,
        Money,
        Good,
        Danger,
        TeamA,
        TeamB
    }

    public enum HudTextSize
    {
        Title,
        Heading,
        Number,
        Body,
        Small
    }

    /// <summary>One place for the look of every screen. HudStyled puts it on the texts and images.</summary>
    [CreateAssetMenu(fileName = "HudStyle", menuName = "RistoranteRumble/HudStyle")]
    public class HudStyleSO : ScriptableObject
    {
        [Header("Colors")]
        [Tooltip("Background of menus, tickets and order bubbles.")]
        [SerializeField] private Color paper = new Color32(0xFF, 0xF3, 0xDC, 0xFF);
        [Tooltip("Text on paper.")]
        [SerializeField] private Color ink = new Color32(0x4A, 0x24, 0x18, 0xFF);
        [Tooltip("Background of everything that lies over the game.")]
        [SerializeField] private Color wood = new Color32(0x38, 0x1B, 0x12, 0xEB);
        [Tooltip("Border around paper and wood.")]
        [SerializeField] private Color woodLine = new Color32(0x6B, 0x34, 0x20, 0xFF);
        [Tooltip("Text on wood and on buttons.")]
        [SerializeField] private Color cream = new Color32(0xFF, 0xF3, 0xDC, 0xFF);
        [Tooltip("The button most players want.")]
        [SerializeField] private Color accent = new Color32(0x12, 0x73, 0x6E, 0xFF);
        [Tooltip("All other buttons, input fields and list rows.")]
        [SerializeField] private Color quiet = new Color32(0xF0, 0xD9, 0xAE, 0xFF);
        [SerializeField] private Color money = new Color32(0xFF, 0xC2, 0x57, 0xFF);
        [SerializeField] private Color good = new Color32(0x4F, 0xB8, 0x4A, 0xFF);
        [SerializeField] private Color danger = new Color32(0xE2, 0x3B, 0x2E, 0xFF);
        [SerializeField] private Color teamA = new Color32(0xF0, 0x3E, 0x3E, 0xFF);
        [SerializeField] private Color teamB = new Color32(0x2F, 0x7B, 0xFF, 0xFF);

        [Header("Text sizes, for a screen 1080 pixels high")]
        [SerializeField, Min(1f)] private float title = 104f;
        [SerializeField, Min(1f)] private float heading = 52f;
        [SerializeField, Min(1f)] private float number = 44f;
        [SerializeField, Min(1f)] private float body = 32f;
        [Tooltip("Below 24 it is hard to read on a 1280x720 screen.")]
        [SerializeField, Min(1f)] private float small = 26f;

        [Header("Seconds")]
        [Tooltip("How long the message at the start of a phase stays.")]
        [Min(0f)] public float bannerDuration = 4.5f;
        [Min(0.01f)] public float hitMarkerDuration = 0.25f;
        [Min(0.01f)] public float damageFlashDuration = 0.7f;
        [Tooltip("How many seconds the picture takes to come back after the camera jumped between day and night.")]
        [Min(0.01f)] public float cameraFadeDuration = 0.6f;

        [Header("Health")]
        [Tooltip("From this part of the health down the bar warns.")]
        [Range(0f, 1f)] public float lowHealth = 0.3f;

        public Color GetColor(HudColor color) => color switch
        {
            HudColor.Paper => paper,
            HudColor.Ink => ink,
            HudColor.Wood => wood,
            HudColor.WoodLine => woodLine,
            HudColor.Cream => cream,
            HudColor.Accent => accent,
            HudColor.Quiet => quiet,
            HudColor.Money => money,
            HudColor.Good => good,
            HudColor.Danger => danger,
            HudColor.TeamA => teamA,
            HudColor.TeamB => teamB,
            _ => Color.magenta
        };

        public Color GetTeamColor(int team) => team == TeamManager.TEAM_A ? teamA : teamB;

        public float GetTextSize(HudTextSize size) => size switch
        {
            HudTextSize.Title => title,
            HudTextSize.Heading => heading,
            HudTextSize.Number => number,
            HudTextSize.Body => body,
            _ => small
        };
    }
}
