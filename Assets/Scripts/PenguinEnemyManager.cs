using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public sealed class PenguinEnemyManager
    {
        public readonly List<PenguinShooter> Active = new List<PenguinShooter>();
        readonly PenguinShooterSettings settings;
        readonly System.Random random;
        readonly int interval;
        public long NextScore { get; private set; }
        public int Spawned { get; private set; }
        // Spawn relative to the visible frame, not the screen edge or player collision wall.
        // Side frames are painted over the body; the top remains below the HUD.
        public static Rect SpawnBounds => Rect.MinMaxRect(GameTuning.FrameLeft, GameTuning.FrameTop,
            GameTuning.FrameRight, GameTuning.FrameBottom);
        static Rect FlightBounds => new Rect(GameTuning.Wall - 12, GameTuning.HudBottom - 12,
            GameTuning.ArenaSize - 2 * GameTuning.Wall + 24, GameTuning.DeathLine - GameTuning.HudBottom + 24);

        public PenguinEnemyManager(int seed, PenguinShooterSettings settings = null)
        {
            this.settings = settings != null ? settings : Resources.Load<PenguinShooterSettings>("PenguinShooterSettings");
            if (this.settings == null) throw new InvalidOperationException("Missing Resources/PenguinShooterSettings.asset");
            random = new System.Random(seed);
            NextScore = Mathf.Max(0, this.settings.firstScore);
            interval = Mathf.Max(1, this.settings.scoreInterval);
        }

        public float CrateContact(Vector2 from, Vector2 to, float radius, out PenguinShooter hit)
        {
            float first = float.PositiveInfinity;
            hit = null;
            foreach (PenguinShooter enemy in Active)
            {
                if (!enemy.CanBeHit) continue;
                Rect body = PenguinPoseGeometry.VisibleBody(enemy);
                if (body.width <= 0 || body.height <= 0) continue;
                float contact = Collision.SegmentHit(from, to, body, radius);
                if (contact >= first) continue;
                first = contact;
                hit = enemy;
            }
            return first;
        }

        public void Tick(float dt, int score, Player player, Vector2 previousPlayerCenter,
            Action<int> damage, Action<SoundCue> sound)
        {
            bool visible = false;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                PenguinShooter enemy = Active[i];
                bool bulletWasActive = enemy.Bullet != null && enemy.Bullet.Active;
                int before = enemy.ShotsFired;
                enemy.Tick(dt, player.Bounds.center);
                PenguinBullet bullet = enemy.Bullet;
                if (enemy.ShotsFired != before) sound(SoundCue.Throw);
                if (bullet != null && (bulletWasActive || enemy.ShotsFired != before))
                {
                    // Relative sweep also catches a player moving across the projectile between ticks.
                    Vector2 movement = player.Bounds.center - previousPlayerCenter;
                    if (Collision.SegmentHit(bullet.PreviousPosition + movement, bullet.Position,
                        player.Bounds, bullet.Radius) != float.PositiveInfinity)
                    {
                        bullet.Consume();
                        damage(bullet.Damage);
                    }
                    else if (!FlightBounds.Contains(bullet.Position)) bullet.Consume();
                }
                visible |= enemy.Phase != PenguinShooterPhase.Retired;
                if (enemy.Phase == PenguinShooterPhase.Retired && (bullet == null || !bullet.Active)) Active.RemoveAt(i);
            }
            // Crossed milestones are preserved, but arrivals are serialized so a reward cannot spawn a pile.
            if (!visible && score >= NextScore && player.Health > 0)
            {
                Active.Add(new PenguinShooter(settings, SpawnBounds, random));
                Spawned++;
                NextScore += interval;
            }
        }
    }
}
