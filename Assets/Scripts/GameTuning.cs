using UnityEngine;

namespace PixelSurvival
{
    public static class GameTuning
    {
        public const int ArenaSize = 720, Wall = 26, HudBottom = 82, VoidTop = 630, DeathLine = 692;
        public const int FrameLeft = 23, FrameRight = 697, FrameTop = 78, FrameBottom = 688;
        public const int MaxHealth = 3;
        public const int NormalPlatformPoints = 5, SpecialPlatformPoints = 10, FakePlatformPoints = 10;
        public const int BossSpellScore = 50, BossSummonScore = 250, MiniBossInterval = 400;
        public const int DoroScore = 700, MiniBossDefeatPoints = 200, BeamDodgePoints = 10;
        public const int PatrickScore = 1000, PatrickDefeatPoints = 400;
        public const float PatrickWalkSeconds = 1f, PatrickSpinSpeed = 180f, PatrickRelockSeconds = 3.2f;
        public const int CrateBeamInterruptPoints = 20;
        public const int MinPursuitAttacks = 2, MaxPursuitAttacks = 5;
        public const float BossFirstVisitSeconds = 12f, BossCastHitStop = .32f;
        public const int BossMinSpells = 2, BossMaxSpells = 3;
        public const float BossVisitSeconds = 3.98f, BossRetaliationSeconds = 4.20f;
        public const float BossBeamDelay = .42f, MiniBossBeamGrace = 1.30f;
        public const float DoroDashWarning = .98f, DoroDashSpeed = 715f, DoroDropClearance = 12f;
        public const float MiniBossStunSeconds = 2f;
        public const float PlayerLaughSeconds = .96f;
        public const float CowWarning = .74f, CowLockedWarning = .49f;
        public const float CowFollowFlight = .46f, CowAttackFlight = .59f, CowAttackArc = 73f;
        public const float Step = 1f / 120f;
        public const float Gravity = 1660f, JumpSpeed = 655f, BounceSpeed = 785f, DropSpeed = 245f;
        public const float RunSpeed = 248f, GroundAcceleration = 2800f, AirAcceleration = 1480f;
        public const float JumpBuffer = .13f, CoyoteTime = .11f, Invulnerability = 1.10f;
        public const float ProgressSeconds = 165f;
        public const float RelayIntervalStart = 2.60f, RelayIntervalEnd = 2.18f;
        public const float RelayLifetime = 8.1f, RelayWarning = 1.9f;
        public const float ExtraIntervalStart = 2.65f, ExtraIntervalEnd = 2.12f;
        public const float RandomNormalIntervalStart = 7f, RandomNormalIntervalEnd = 5.5f;
        public const float PlatformMinVerticalGap = 45f;
        public const int MaxNearbyPlatforms = 3;
        public const int MaxTestPlatforms = 3;
        public const float PlayerModelWidth = 62, NearbyHorizontalRange = PlayerModelWidth * 3;
        public const float NearbyJumpMargin = 10, NearbyLifetime = 8.5f, MaxRelayHorizontalGap = 170;
        public const int MaxRelayPlatforms = 4, MaxLivePlatforms = MaxRelayPlatforms + 3;
        public const float FirstEnemy = 23f, EnemyIntervalStart = 13f, EnemyIntervalEnd = 7.3f;
        public const float EnemyEntry = .62f, EnemyRetreat = .45f;
        public const float FirstEvent = 36f, EventDuration = 9f, EventCooldownStart = 15f, EventCooldownEnd = 7.5f;
        public const float ChargeStart = 1.50f, ChargeEnd = .96f, BeamDuration = .40f;
        public const float BeamRecovery = 2f;
        public const float CrateAimSeconds = .6f, CrateGravity = 1120f;
        public const float CrateRespawnDelay = 3f;
    }

    public readonly struct Difficulty
    {
        public readonly float Pace;
        public int Level => 1 + Mathf.FloorToInt(Pace * 5.001f);
        public float RelayInterval => Mathf.Lerp(GameTuning.RelayIntervalStart, GameTuning.RelayIntervalEnd, Pace);
        public float ExtraInterval => Mathf.Lerp(GameTuning.ExtraIntervalStart, GameTuning.ExtraIntervalEnd, Pace);
        public float DriftSpeed => Mathf.Lerp(145, 230, Pace);
        public float EnemyInterval => Mathf.Lerp(GameTuning.EnemyIntervalStart, GameTuning.EnemyIntervalEnd, Pace);
        public float Charge => Mathf.Lerp(GameTuning.ChargeStart, GameTuning.ChargeEnd, Pace);

        public Difficulty(float seconds)
        {
            Pace = 1 - Mathf.Exp(-seconds / (GameTuning.ProgressSeconds * .47f));
        }
    }
}
