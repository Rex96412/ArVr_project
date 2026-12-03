using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum PatrickMotion { Hidden, Walking, Jumping, Spinning, Defeat, Stunned }

    public sealed class PatrickBoss
    {
        public const int MaxHealth = 3;
        public const float Radius = 39f, StandHeight = 42f, DefeatSeconds = .80f;
        const float StunFootHalfWidth = 22;
        const float JumpSeconds = .31f, JumpSpeed = 330f, WalkSpeed = 71f;
        const float MinX = GameTuning.FrameLeft + Radius, MaxX = GameTuning.FrameRight - Radius;
        const float MinY = GameTuning.FrameTop + Radius, MaxY = GameTuning.FrameBottom - Radius;
        readonly Action<SoundCue> play;
        readonly Action<Vector2, int> burst;
        readonly Action damage, defeated;
        Platform support;
        Vector2 previousCenter, velocity;
        float walkOffset, relockIn;
        public PatrickMotion Motion { get; private set; }
        public Vector2 Center { get; private set; }
        public Vector2 Velocity => velocity;
        public int Health { get; private set; }
        public int Facing { get; private set; }
        public float Age { get; private set; }
        public float Hurt { get; private set; }
        public float StunRemaining { get; private set; }
        public bool Visible => Motion != PatrickMotion.Hidden;

        public PatrickBoss(Action<SoundCue> play, Action<Vector2, int> burst, Action damage, Action defeated = null)
        {
            this.play = play;
            this.burst = burst;
            this.damage = damage;
            this.defeated = defeated;
        }

        public void Hide()
        {
            support = null;
            StunRemaining = 0;
            Motion = PatrickMotion.Hidden;
        }

        public bool TrySummon(Player player, List<Platform> platforms)
        {
            float preferredX = Mathf.Clamp(player.X + (player.X < 360 ? 170 : -170), MinX, MaxX);
            Vector2 preferred = new Vector2(preferredX, Mathf.Clamp(player.Feet, 260, 550));
            float best = float.PositiveInfinity;
            foreach (var platform in platforms)
            {
                if (platform.Gone || platform.Entering || platform.IsAboutToDisappear || platform.Width < 52 ||
                    platform.Remaining < GameTuning.PatrickWalkSeconds + .2f ||
                    platform.Kind is PlatformKind.Fake or PlatformKind.Spikes ||
                    platform.X < MinX + 14 || platform.X > MaxX - 14 || platform.Y < MinY + StandHeight)
                    continue;
                float distance = (new Vector2(platform.X, platform.Y) - preferred).sqrMagnitude;
                if (platform == player.Ground) distance += 120000;
                if (distance >= best) continue;
                support = platform;
                best = distance;
            }
            if (support == null) return false;

            Health = MaxHealth;
            Age = Hurt = walkOffset = StunRemaining = 0;
            Motion = PatrickMotion.Walking;
            Center = previousCenter = new Vector2(support.X, support.Y - StandHeight);
            Facing = player.X < Center.x ? -1 : 1;
            burst(Center, 4);
            play(SoundCue.BossSeal);
            return true;
        }

        public bool Tick(float dt, Player player, List<Platform> platforms)
        {
            if (!Visible) return false;
            previousCenter = Center;
            Hurt = Mathf.Max(0, Hurt - dt);
            if (Motion == PatrickMotion.Stunned)
            {
                TickStunDrop(dt, player, platforms);
                return false;
            }
            Age += dt;
            switch (Motion)
            {
                case PatrickMotion.Walking:
                    if (!support.Gone && support.X >= MinX && support.X <= MaxX)
                    {
                        float half = Mathf.Max(0, support.Width * .5f - 15);
                        float left = Mathf.Max(-half, MinX - support.X);
                        float right = Mathf.Min(half, MaxX - support.X);
                        walkOffset += Facing * WalkSpeed * dt;
                        if (walkOffset <= left || walkOffset >= right) Facing = -Facing;
                        walkOffset = Mathf.Clamp(walkOffset, left, right);
                        Center = new Vector2(support.X + walkOffset, support.Y - StandHeight);
                        if (Age < GameTuning.PatrickWalkSeconds) break;
                    }
                    support = null;
                    Motion = PatrickMotion.Jumping;
                    Age = 0;
                    velocity = new Vector2(Facing * 52f, -JumpSpeed);
                    play(SoundCue.CowLeap);
                    break;

                case PatrickMotion.Jumping:
                    velocity.y += 675f * dt;
                    MoveWithinArena(dt);
                    if (Age >= JumpSeconds)
                    {
                        Motion = PatrickMotion.Spinning;
                        Age = 0;
                        AimAt(player.Bounds.center);
                    }
                    break;

                case PatrickMotion.Spinning:
                    relockIn -= dt;
                    if (relockIn <= 0) AimAt(player.Bounds.center);
                    MoveWithinArena(dt);
                    if (!float.IsPositiveInfinity(Collision.SegmentHit(previousCenter, Center, player.Bounds, Radius)))
                        damage();
                    break;

                case PatrickMotion.Defeat:
                    if (Age < DefeatSeconds) break;
                    Motion = PatrickMotion.Hidden;
                    return true;
            }
            return false;
        }

        void TickStunDrop(float dt, Player player, List<Platform> platforms)
        {
            StunRemaining = Mathf.Max(0, StunRemaining - dt);
            if (support != null)
            {
                float x = Mathf.Clamp(support.X + walkOffset, MinX, MaxX);
                if (!support.Gone && support.Kind != PlatformKind.Fake &&
                    x + StunFootHalfWidth > support.Left && x - StunFootHalfWidth < support.Right)
                {
                    Center = new Vector2(x, support.Y - StandHeight);
                    if (StunRemaining <= 0)
                    {
                        support = null;
                        if (Health == 0) StartDefeat(SoundCue.Collapse);
                        else
                        {
                            Motion = PatrickMotion.Spinning;
                            Age = 0;
                            AimAt(player.Bounds.center);
                        }
                    }
                    return;
                }
                support = null;
            }

            Vector2 feet = Center + Vector2.up * StandHeight;
            velocity.y = Mathf.Min(850, velocity.y + GameTuning.Gravity * dt);
            Vector2 to = feet + Vector2.up * (velocity.y * dt);
            Platform landing = Collision.FirstTopSurface(feet, to, StunFootHalfWidth, platforms, out _);
            if (landing != null && landing.Y < GameTuning.DeathLine)
            {
                support = landing;
                walkOffset = Center.x - landing.X;
                velocity.y = 0;
                Center = new Vector2(Center.x, landing.Y - StandHeight);
            }
            else if (to.y >= GameTuning.DeathLine)
            {
                Center = new Vector2(Center.x, GameTuning.DeathLine - StandHeight);
                if (Health > 0)
                {
                    Health = 0;
                    defeated?.Invoke();
                }
                StartDefeat(SoundCue.CowFall);
            }
            else Center = to - Vector2.up * StandHeight;
        }

        void StartDefeat(SoundCue cue)
        {
            Motion = PatrickMotion.Defeat;
            Age = StunRemaining = 0;
            burst(Center, 4);
            play(cue);
        }

        void AimAt(Vector2 target)
        {
            Vector2 direction = (target - Center).normalized;
            if (direction.sqrMagnitude == 0) direction = Vector2.right;
            velocity = direction * GameTuning.PatrickSpinSpeed;
            relockIn = GameTuning.PatrickRelockSeconds;
        }

        void MoveWithinArena(float dt)
        {
            float x = ReflectAtBoundary(Center.x, ref velocity.x, dt, MinX, MaxX);
            float y = ReflectAtBoundary(Center.y, ref velocity.y, dt, MinY, MaxY);
            Center = new Vector2(x, y);
        }

        static float ReflectAtBoundary(float position, ref float speed, float dt, float min, float max)
        {
            float next = Mathf.Clamp(position, min, max) + speed * dt;
            if (next >= min && next <= max) return next;

            float edge = next < min ? min : max;
            speed = -speed;
            return 2 * edge - next;
        }

        public float CrateContact(Vector2 from, Vector2 to, float crateRadius, bool preview)
        {
            if (!Visible || Health == 0) return float.PositiveInfinity;
            Vector2 offset = from - (preview ? Center : previousCenter);
            Vector2 delta = to - Center - offset;
            float radius = Radius + crateRadius;
            float c = offset.sqrMagnitude - radius * radius;
            if (c <= 0) return 0;
            float a = delta.sqrMagnitude, b = Vector2.Dot(offset, delta);
            float discriminant = b * b - a * c;
            if (a < .00001f || b >= 0 || discriminant < 0) return float.PositiveInfinity;
            float entry = (-b - Mathf.Sqrt(discriminant)) / a;
            return entry <= 1 ? entry : float.PositiveInfinity;
        }

        public void HitWithCrate()
        {
            if (!Visible || Health == 0) return;
            Health--;
            StunRemaining = GameTuning.MiniBossStunSeconds;
            Hurt = .25f;
            if (Motion != PatrickMotion.Stunned)
            {
                Motion = PatrickMotion.Stunned;
                velocity = Vector2.zero;
            }
            if (Health == 0) defeated?.Invoke();
        }
    }
}
