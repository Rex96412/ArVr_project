using System;
using UnityEngine;

namespace PixelSurvival
{
    public enum PenguinShooterPhase { Waiting, Fired, Retreating, Falling, Retired }

    // Simulation coordinates match the arena: +X right, +Y down.
    public sealed class PenguinShooter
    {
        readonly float fireDelay, retreatDelay, speed, radius, lifetime;
        readonly float enterSeconds, exitSeconds, hiddenDistance;
        readonly int damage;
        double age;
        Vector2 fallingPosition, fallingVelocity;
        public float FallTime { get; private set; }
        public ScreenEdge Edge { get; }
        public Vector2 PeekPosition { get; }
        public Vector2 Inward => Edge switch {
            ScreenEdge.Left => Vector2.right, ScreenEdge.Right => Vector2.left,
            ScreenEdge.Top => new Vector2(0, 1), _ => new Vector2(0, -1)
        };
        double FireTime => enterSeconds + (double)fireDelay;
        public float Reveal
        {
            get
            {
                if (age < enterSeconds) return Mathf.SmoothStep(0, 1, (float)(age / enterSeconds));
                double exitAge = age - FireTime - retreatDelay;
                if (exitAge < 0) return 1;
                return exitSeconds <= 0 ? 0 : 1 - Mathf.SmoothStep(0, 1, (float)(exitAge / exitSeconds));
            }
        }
        public Vector2 Position => Phase == PenguinShooterPhase.Falling ? fallingPosition
            : PeekPosition - Inward * hiddenDistance * (1 - Reveal);
        public bool CanBeHit => Phase != PenguinShooterPhase.Falling && Phase != PenguinShooterPhase.Retired && Reveal > 0;
        public bool Aiming => Phase == PenguinShooterPhase.Waiting && age >= enterSeconds;
        public Vector2 LockedTarget { get; private set; }
        public PenguinShooterPhase Phase { get; private set; }
        public PenguinBullet Bullet { get; private set; }
        public int ShotsFired { get; private set; }
        public int AnimationFrame => Phase == PenguinShooterPhase.Waiting
            ? Mathf.Min(7, (int)(WarningProgress * 8))
            : Phase == PenguinShooterPhase.Falling ? 8 : Mathf.Min(15, 8 + (int)(Math.Max(0, age - FireTime) * 12));
        public float WarningProgress => fireDelay <= 0 ? 1 : Mathf.Clamp01((float)((age - enterSeconds) / fireDelay));

        public PenguinShooter(PenguinShooterSettings settings, Rect bounds, System.Random random)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            if (bounds.width <= 0 || bounds.height <= 0) throw new ArgumentException("Arena bounds must have positive size.");
            if ((settings.randomEdge || settings.randomEdgePosition) && random == null) throw new ArgumentNullException(nameof(random));
            Edge = settings.randomEdge ? (ScreenEdge)random.Next(4) : settings.edge;
            float inset = Mathf.Clamp(settings.edgeInset, 0, Mathf.Min(bounds.width, bounds.height) / 2);
            float t = settings.randomEdgePosition ? .12f + (float)random.NextDouble() * .76f : Mathf.Clamp01(settings.edgePosition);
            float x = Mathf.Lerp(bounds.xMin + inset, bounds.xMax - inset, t);
            float y = Mathf.Lerp(bounds.yMin + inset, bounds.yMax - inset, t);
            PeekPosition = Edge switch {
                ScreenEdge.Left => new Vector2(bounds.xMin + inset, y),
                ScreenEdge.Right => new Vector2(bounds.xMax - inset, y),
                ScreenEdge.Top => new Vector2(x, bounds.yMin + inset),
                ScreenEdge.Bottom => new Vector2(x, bounds.yMax - inset),
                _ => throw new ArgumentOutOfRangeException(nameof(settings.edge))
            };
            fireDelay = Mathf.Max(0, settings.fireDelay);
            enterSeconds = Mathf.Max(0, settings.enterSeconds);
            exitSeconds = Mathf.Max(0, settings.exitSeconds);
            hiddenDistance = Mathf.Max(48, settings.hiddenDistance);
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
            if (Phase == PenguinShooterPhase.Falling)
            {
                FallTime += dt;
                fallingPosition += fallingVelocity * dt + new Vector2(0, 560 * dt * dt);
                fallingVelocity.y += 1120 * dt;
                if (fallingPosition.y > GameTuning.ArenaSize + 100) Phase = PenguinShooterPhase.Retired;
            }
            if (Phase == PenguinShooterPhase.Waiting && age >= FireTime)
            {
                LockedTarget = playerCenter;
                Vector2 direction = LockedTarget - PeekPosition;
                // A coincident target still gives a defined inward trajectory.
                if (direction.sqrMagnitude < .0001f)
                    direction = Edge switch {
                        ScreenEdge.Left => Vector2.right, ScreenEdge.Right => Vector2.left,
                        ScreenEdge.Top => Vector2.up, _ => Vector2.down
                    };
                Bullet = new PenguinBullet(PeekPosition, direction.normalized * speed, radius, lifetime, damage);
                ShotsFired++;
                Phase = PenguinShooterPhase.Fired;
            }
            // A long simulation step only moves the bullet for time AFTER its firing instant.
            if (Bullet != null) Bullet.Tick((float)Math.Max(0, age - Math.Max(previousAge, FireTime)));
            if (Phase == PenguinShooterPhase.Fired && age >= FireTime + retreatDelay)
                Phase = PenguinShooterPhase.Retreating;
            if (Phase == PenguinShooterPhase.Retreating && age >= FireTime + retreatDelay + exitSeconds)
                Phase = PenguinShooterPhase.Retired;
        }

        public bool KnockDown()
        {
            if (!CanBeHit) return false;
            fallingPosition = Position;
            fallingVelocity = new Vector2(Inward.x * 110, -115);
            Phase = PenguinShooterPhase.Falling;
            return true;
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

        // The manager consumes on contact, including contact during player invulnerability.
        public void Consume() => Active = false;
    }
}
