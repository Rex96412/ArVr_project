using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public struct RunInput
    {
        public int Move;
        public bool Jump, Drop, Interact, Throw;
        public Vector2 Aim;
    }

    public sealed class Player
    {
        public const float HalfWidth = 14, Height = 35;
        // Semi-implicit integration matches Tick's gravity-before-position update at the fixed simulation step.
        public static float MaximumJumpRise
        {
            get
            {
                int steps = Mathf.FloorToInt(GameTuning.JumpSpeed / (GameTuning.Gravity * GameTuning.Step));
                return steps * GameTuning.Step * GameTuning.JumpSpeed - GameTuning.Gravity *
                    GameTuning.Step * GameTuning.Step * steps * (steps + 1) * .5f;
            }
        }
        public float X, Feet, Vx, Vy, Invulnerability, JumpBuffer, Coyote, AnimationClock, PickupClock;
        public int Facing = 1, Health = GameTuning.MaxHealth;
        public bool HasCrate, Jumped, Landed, Bounced;
        public Platform Ground;
        public Platform Landing { get; private set; }
        public int FakePlatformsBroken { get; private set; }
        public Rect Bounds => new Rect(X - HalfWidth, Feet - Height, HalfWidth * 2, Height);

        public Player(Platform start)
        {
            X = start.X;
            Feet = start.Y;
            Ground = start;
            Coyote = GameTuning.CoyoteTime;
        }

        public void Tick(float dt, RunInput input, List<Platform> platforms)
        {
            Jumped = Landed = Bounced = false;
            Landing = null;
            FakePlatformsBroken = 0;
            AnimationClock += dt;
            PickupClock = Mathf.Max(0, PickupClock - dt);
            Invulnerability = Mathf.Max(0, Invulnerability - dt);
            JumpBuffer = input.Jump ? GameTuning.JumpBuffer : Mathf.Max(0, JumpBuffer - dt);
            if (Ground != null && Ground.Gone) Ground = null;
            Platform dropThrough = input.Drop ? Ground : null;
            Coyote = Ground != null ? GameTuning.CoyoteTime : Mathf.Max(0, Coyote - dt);
            if (input.Move != 0) Facing = input.Move;
            float acceleration = Ground != null ? GameTuning.GroundAcceleration : GameTuning.AirAcceleration;
            Vx = Mathf.MoveTowards(Vx, input.Move * GameTuning.RunSpeed, acceleration * dt);
            float oldX = X;
            if (Ground != null) X += Ground.X - Ground.PreviousX;
            X = Mathf.Clamp(X + Vx * dt, GameTuning.Wall + HalfWidth, 720 - GameTuning.Wall - HalfWidth);
            if (Ground != null && (X + HalfWidth <= Ground.Left || X - HalfWidth >= Ground.Right))
                Ground = null;
            if (input.Drop)
            {
                Ground = null;
                Vy = Mathf.Max(Vy, GameTuning.DropSpeed);
                Coyote = JumpBuffer = 0;
            }
            else if (JumpBuffer > 0 && Coyote > 0) Jump();

            if (Ground != null) return;
            float oldFeet = Feet;
            Vy = Mathf.Min(850, Vy + GameTuning.Gravity * dt);
            Feet += Vy * dt;
            float ceiling = GameTuning.HudBottom + Height;
            if (Feet < ceiling)
            {
                Feet = ceiling;
                Vy = Mathf.Max(0, Vy);
            }
            if (Vy < 0) return;

            var from = new Vector2(oldX, oldFeet);
            var to = new Vector2(X, Feet);
            Platform hit = null;
            float first = float.PositiveInfinity;
            foreach (var platform in platforms)
            {
                if (platform == dropThrough || platform.Kind == PlatformKind.Fake) continue;
                float contact = Collision.TopContact(from, to, HalfWidth, platform);
                if (contact >= first) continue;
                first = contact;
                hit = platform;
            }
            foreach (var platform in platforms)
            {
                if (platform.Kind != PlatformKind.Fake || platform.Gone) continue;
                float contact = Collision.TopContact(from, to, HalfWidth, platform);
                if (contact < first && platform.BreakFake()) FakePlatformsBroken++;
            }

            if (hit == null) return;
            Landing = hit;
            Feet = hit.Y;
            Landed = true;
            hit.Trigger();
            if (hit.Kind == PlatformKind.Bounce)
            {
                Ground = null;
                Coyote = 0;
                JumpBuffer = 0;
                Vy = -GameTuning.BounceSpeed;
                Bounced = true;
            }
            else
            {
                Vy = 0;
                Ground = hit;
                Coyote = GameTuning.CoyoteTime;
                // A spike contact must register even when jump was buffered.
                if (JumpBuffer > 0 && hit.Kind != PlatformKind.Spikes) Jump();
            }
        }

        void Jump()
        {
            Ground = null;
            Vy = -GameTuning.JumpSpeed;
            Coyote = JumpBuffer = 0;
            Jumped = true;
        }

        public bool Damage(int amount = 1)
        {
            if (Invulnerability > 0 || Health == 0) return false;
            Health = Mathf.Max(0, Health - Mathf.Max(1, amount));
            Invulnerability = GameTuning.Invulnerability;
            return true;
        }
    }

    public static class Collision
    {
        public static Platform FirstTopSurface(Vector2 from, Vector2 to, float halfWidth, List<Platform> platforms,
            out float first)
        {
            Platform surface = null;
            first = float.PositiveInfinity;
            foreach (var platform in platforms)
            {
                if (platform.Kind == PlatformKind.Fake) continue;
                float contact = TopContact(from, to, halfWidth, platform);
                if (contact >= first) continue;
                first = contact;
                surface = platform;
            }
            return surface;
        }

        public static float TopContact(Vector2 fromFeet, Vector2 toFeet, float width, Platform surface)
        {
            if (surface.Gone || toFeet.y <= fromFeet.y || fromFeet.y > surface.Y || toFeet.y < surface.Y)
                return float.PositiveInfinity;
            float fraction = Mathf.InverseLerp(fromFeet.y, toFeet.y, surface.Y);
            float x = Mathf.Lerp(fromFeet.x, toFeet.x, fraction);
            float center = Mathf.Lerp(surface.PreviousX, surface.X, fraction);
            float half = Mathf.Lerp(surface.PreviousWidth, surface.Width, fraction) * .5f;
            if (x + width <= center - half || x - width >= center + half) return float.PositiveInfinity;
            return fraction;
        }

        public static float SegmentHit(Vector2 from, Vector2 to, Rect rect, float radius)
        {
            float enter = 0, exit = 1;
            Vector2 delta = to - from;
            if (!Slab(from.x, delta.x, rect.xMin - radius, rect.xMax + radius, ref enter, ref exit)) return float.PositiveInfinity;
            if (!Slab(from.y, delta.y, rect.yMin - radius, rect.yMax + radius, ref enter, ref exit)) return float.PositiveInfinity;
            return enter;
        }

        static bool Slab(float origin, float delta, float min, float max, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < .0001f) return origin >= min && origin <= max;
            float a = (min - origin) / delta, b = (max - origin) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter <= exit;
        }
    }
}
