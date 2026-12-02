using UnityEngine;

namespace PixelSurvival
{
    public enum ScreenEdge { Left, Right, Top, Bottom }

    [CreateAssetMenu(menuName = "Pixel Survival/Penguin shooter settings")]
    public sealed class PenguinShooterSettings : ScriptableObject
    {
        [Header("Spawn (arena pixels, Y increases downwards)")]
        public ScreenEdge edge = ScreenEdge.Left;
        public bool randomEdge = true;
        [Min(0)] public float edgeInset = 28;
        [Range(0, 1)] public float edgePosition = .5f;
        [Header("One shot per appearance")]
        [Min(0)] public float fireDelay = 1;
        [Min(0)] public float retreatDelay = .65f;
        [Min(1)] public float bulletSpeed = 260;
        [Min(.1f)] public float bulletRadius = 6;
        [Min(.01f)] public float bulletLifetime = 4;
        [Min(1)] public int damage = 1;
    }
}
