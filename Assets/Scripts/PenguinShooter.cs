using System;
using UnityEngine;

namespace PixelSurvival
{
    public enum PenguinShooterPhase { Waiting, Fired, Retired }

    // Prepared simulation only: no MonoBehaviour, scheduler, input, renderer or RunWorld registration.
    // The future caller supplies playable bounds and the player's center in the same pixel coordinates.
    public sealed class PenguinShooter
    {
        readonly float fireDelay, retreatDelay, speed, radius, lifetime;
        readonly int damage;
        double age;
        public ScreenEdge Edge { get; }
        public Vector2 Position { get; }
        public Vector2 LockedTarget { get; private set; }
        public PenguinShooterPhase Phase { get; private set; }
        public PenguinBullet Bullet { get; private set; }
        public int ShotsFired { get; private set; }
        public float WarningProgress => fireDelay <= 0 ? 1 : Mathf.Clamp01((float)(age / fireDelay));

        public PenguinShooter(PenguinShooterSettings settings, Rect bounds, System.Random random)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (bounds.width <= 0 || bounds.height <= 0) throw new ArgumentException("Arena bounds must have positive size.");
            if (settings.randomEdge && random == null) throw new ArgumentNullException(nameof(random));
            Edge = settings.randomEdge ? (ScreenEdge)random.Next(4) : settings.edge;
            float inset = Mathf.Clamp(settings.edgeInset, 0, Mathf.Min(bounds.width, bounds.height) / 2);
            float t = Mathf.Clamp01(settings.edgePosition);
            float x = Mathf.Lerp(bounds.xMin + inset, bounds.xMax - inset, t);
            float y = Mathf.Lerp(bounds.yMin + inset, bounds.yMax - inset, t);
            Position = Edge switch {
                ScreenEdge.Left => new Vector2(bounds.xMin + inset, y),
                ScreenEdge.Right => new Vector2(bounds.xMax - inset, y),
                ScreenEdge.Top => new Vector2(x, bounds.yMin + inset),
                ScreenEdge.Bottom => new Vector2(x, bounds.yMax - inset),
                _ => throw new ArgumentOutOfRangeException(nameof(settings.edge))
            };
            fireDelay = Mathf.Max(0, settings.fireDelay);
            retreatDelay = Mathf.Max(0, settings.retreatDelay);
            speed = Mathf.Max(1, settings.bulletSpeed);
            radius = Mathf.Max(.1f, settings.bulletRadius);
            lifetime = Mathf.Max(.01f, settings.bulletLifetime);
            damage = Mathf.Max(1, settings.damage);
        }

        public void Tick(float dt, Vector2 playerCenter)
        {
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
            double previousAge = age;
            age += dt;
            if (Phase == PenguinShooterPhase.Waiting && age >= fireDelay)
            {
                LockedTarget = playerCenter;
                Vector2 direction = LockedTarget - Position;
                // A coincident target still gives a defined inward trajectory.
                if (direction.sqrMagnitude < .0001f)
                    direction = Edge switch {
                        ScreenEdge.Left => Vector2.right, ScreenEdge.Right => Vector2.left,
                        ScreenEdge.Top => Vector2.up, _ => Vector2.down
                    };
                Bullet = new PenguinBullet(Position, direction.normalized * speed, radius, lifetime, damage);
                ShotsFired++;
                Phase = PenguinShooterPhase.Fired;
            }
            // A long simulation step only moves the bullet for time AFTER its firing instant.
            if (Bullet != null) Bullet.Tick((float)Math.Max(0, age - Math.Max(previousAge, fireDelay)));
            if (Phase == PenguinShooterPhase.Fired && age >= fireDelay + retreatDelay)
                Phase = PenguinShooterPhase.Retired;
        }
    }

    public sealed class PenguinBullet
    {
        float remaining;
        public Vector2 Position { get; private set; }
        public Vector2 PreviousPosition { get; private set; }
        public Vector2 Velocity { get; }
        public float Radius { get; }
        public int Damage { get; }
        public bool Active { get; private set; } = true;

        public PenguinBullet(Vector2 origin, Vector2 velocity, float radius, float lifetime, int damage)
        {
            Position = PreviousPosition = origin;
            Velocity = velocity;
            Radius = radius;
            remaining = lifetime;
            Damage = damage;
        }

        public void Tick(float dt)
        {
            if (dt < 0 || float.IsNaN(dt) || float.IsInfinity(dt)) throw new ArgumentOutOfRangeException(nameof(dt));
            if (!Active) return;
            PreviousPosition = Position;
            Position += Velocity * Mathf.Min(dt, remaining);
            remaining = Mathf.Max(0, remaining - dt);
            if (remaining <= 0) Active = false;
        }

        // Future integration must explicitly consume the bullet and apply Damage using existing invulnerability rules.
        public void Consume() => Active = false;
    }
}
