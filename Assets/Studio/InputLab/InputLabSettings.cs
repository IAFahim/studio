using UnityEngine;

namespace Studio.InputLab
{
    [CreateAssetMenu(menuName = "Studio/Input Lab settings")]
    public sealed class InputLabSettings : ScriptableObject
    {
        [Header("Training")]
        [Range(2, 100), Tooltip("Number of individual recipients in the shared squad.")]
        public int SquadSize = 100;
        [Min(1), Tooltip("Number of fixed ticks for which attacks are disabled.")]
        public int BlockTicks = 90;
        [Range(2, 60), Tooltip("Ticks between the two supplied presses in Show combo.")]
        public int AssistGap = 14;
        [Min(1), Tooltip("Duration of the hit highlight in fixed ticks.")]
        public int ImpactTicks = 22;
        [Header("Presentation")]
        public Color Background = new Color32(12, 19, 29, 255);
        public Color Surface = new Color32(24, 35, 49, 255);
        public Color Accent = new Color32(108, 239, 202, 255);
        public Color Impact = new Color32(255, 178, 91, 255);
        public Color Ink = new Color32(241, 245, 252, 255);
        public Color Muted = new Color32(160, 180, 200, 255);
    }
}
