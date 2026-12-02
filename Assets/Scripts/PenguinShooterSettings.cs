using UnityEngine;

namespace PixelSurvival
{
    public enum ScreenEdge { Left, Right, Top, Bottom }

    [CreateAssetMenu(menuName = "Pixel Survival/Penguin shooter settings")]
    public sealed class PenguinShooterSettings : ScriptableObject
    {
        [Header("Score milestones")]
        [Min(0)] public int firstScore = 100;
        [Min(1)] public int scoreInterval = 50;
        [Header("Spawn (arena pixels, Y increases downwards)")]
        public ScreenEdge edge = ScreenEdge.Left;
        public bool randomEdge = true;
        public bool randomEdgePosition = true;
        [Tooltip("Mouth distance inside the frame when fully revealed. 6 reveals approximately half the character.")]
        [Min(0)] public float edgeInset = 6;
        [Range(0, 1)] public float edgePosition = .5f;
        [Header("One shot per appearance")]
        [Min(0)] public float enterSeconds = .45f;
        [Min(0)] public float exitSeconds = .45f;
        [Min(48)] public float hiddenDistance = 56;
        [Min(0)] public float fireDelay = 1;
        [Min(0)] public float retreatDelay = .65f;
        [Min(1)] public float bulletSpeed = 260;
        [Min(.1f)] public float bulletRadius = 6;
        [Min(.01f)] public float bulletLifetime = 4;
        [Min(1)] public int damage = 1;
    }
}
