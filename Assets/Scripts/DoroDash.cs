using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum DoroMotion { Hidden, Arriving, Repositioning, Warning, Dashing, Docking, Cracking, Falling, Defeat, Stunned }

    public sealed class DoroDash
    {
        public const float RideHeight = 18, AttackRadius = 22;
        const float LeftEdge = 73, RightEdge = GameTuning.ArenaSize - LeftEdge;
        static readonly Rect DashArea = new Rect(LeftEdge, 183, RightEdge - LeftEdge, GameTuning.VoidTop - 30 - 183);
        readonly Action<SoundCue> play;
        readonly Action<Vector2, int> burst;
        readonly Action damage;
        Vector2 moveStart, moveEnd;
        float duration, fallSpeed, explosionAge;
        bool hit;
        public DoroMotion Motion { get; private set; }
        public Vector2 PlatformPosition { get; private set; }
        public Vector2 Feet { get; private set; }
        public Vector2 RouteStart { get; private set; }
        public Vector2 RouteEnd { get; private set; }
        public int Facing { get; private set; } = 1;
        public int Attacks { get; private set; }
        public int AttackLimit { get; private set; }
        public float Age { get; private set; }
        public float Progress => duration > 0 ? Mathf.Clamp01(Age / duration) : 0;
        public float ExplosionProgress => Mathf.Clamp01(explosionAge / .64f);
        public bool Visible => Motion != DoroMotion.Hidden;
        public bool CanBeStunned => Visible && Motion is not (DoroMotion.Falling or DoroMotion.Defeat);
        public float StunRemaining { get; private set; }
        public Rect Body => new Rect(Feet.x - 28, Feet.y - 62, 56, 42);

        public DoroDash(Action<SoundCue> play, Action<Vector2, int> burst, Action damage)
        {
            this.play = play;
            this.burst = burst;
            this.damage = damage;
        }

        public void Hide()
        {
            StunRemaining = 0;
            Begin(DoroMotion.Hidden, 0);
        }

        public void HitWithCrate()
        {
            if (!CanBeStunned) return;
            StunRemaining = GameTuning.MiniBossStunSeconds;
            Begin(DoroMotion.Stunned, 0);
        }

        public void Summon(Player player, int count)
        {
            Attacks = 0;
            StunRemaining = 0;
            explosionAge = 0;
            AttackLimit = count;
            Vector2 perch = ChoosePerch(player);
            Face(player.X - perch.x);
            Carry(new Vector2(perch.x < 360 ? -65 : 785, perch.y - 30));
            StartMove(DoroMotion.Arriving, perch, .82f);
            play(SoundCue.BossSeal);
        }

        public bool Tick(float dt, Player player, List<Platform> platforms)
        {
            if (!Visible) return false;
            if (Motion == DoroMotion.Stunned)
            {
                StunRemaining = Mathf.Max(0, StunRemaining - dt);
                if (StunRemaining <= 0)
                {
                    if (Attacks >= AttackLimit) Dock(platforms);
                    else if (DashArea.Contains(PlatformPosition - Vector2.up * RideHeight)) Warn(player);
                    else StartMove(DoroMotion.Repositioning, ChoosePerch(player), .82f);
                }
                return false;
            }
            Age += dt;
            if (Motion is DoroMotion.Falling or DoroMotion.Defeat) explosionAge += dt;

            switch (Motion)
            {
                case DoroMotion.Arriving:
                case DoroMotion.Repositioning:
                    MovePlatform();
                    if (Age >= duration) Warn(player);
                    break;
                case DoroMotion.Warning:
                    if (Age >= duration)
                    {
                        hit = false;
                        Begin(DoroMotion.Dashing, Mathf.Max(.22f, Vector2.Distance(RouteStart, RouteEnd) / GameTuning.DoroDashSpeed));
                        play(SoundCue.CowLeap);
                    }
                    break;
                case DoroMotion.Dashing:
                    Vector2 previous = Feet - Vector2.up * RideHeight;
                    Vector2 current = Vector2.Lerp(RouteStart, RouteEnd, Progress);
                    Carry(current + Vector2.up * RideHeight);
                    if (!hit && !float.IsPositiveInfinity(Collision.SegmentHit(previous, current, player.Bounds, AttackRadius)))
                    {
                        hit = true;
                        damage();
                    }
                    if (Age >= duration)
                    {
                        Attacks++;
                        if (Attacks >= AttackLimit) Dock(platforms);
                        else StartMove(DoroMotion.Repositioning, ChoosePerch(player), .82f);
                    }
                    break;
                case DoroMotion.Docking:
                    MovePlatform();
                    if (Age >= duration) Begin(DoroMotion.Cracking, .72f);
                    break;
                case DoroMotion.Cracking:
                    if (Age < duration) break;
                    if (PlatformPosition.y < LowestPlatform(platforms) + GameTuning.DoroDropClearance)
                    {
                        Dock(platforms);
                        break;
                    }
                    explosionAge = 0;
                    fallSpeed = 0;
                    burst(PlatformPosition, 4);
                    play(SoundCue.Collapse);
                    Begin(DoroMotion.Falling, 1);
                    break;
                case DoroMotion.Falling:
                    fallSpeed += GameTuning.Gravity * dt;
                    Feet += Vector2.up * (fallSpeed * dt);
                    if (Feet.y >= GameTuning.DeathLine)
                    {
                        Feet = new Vector2(Feet.x, GameTuning.DeathLine);
                        play(SoundCue.CowFall);
                        Begin(DoroMotion.Defeat, .65f);
                    }
                    break;
                case DoroMotion.Defeat:
                    if (Age >= duration)
                    {
                        Begin(DoroMotion.Hidden, 0);
                        return true;
                    }
                    break;
            }
            return false;
        }

        Vector2 ChoosePerch(Player player)
        {
            float side = player.X < 360 ? 597 : 123;
            float offsetY = Attacks % 2 == 0 ? -78 : 54;
            return new Vector2(side, Mathf.Clamp(player.Feet + offsetY, 249, 537));
        }

        void Warn(Player player)
        {
            RouteStart = Feet - Vector2.up * RideHeight;
            var target = new Vector2(
                Mathf.Clamp(player.X + player.Vx * .17f, DashArea.xMin, DashArea.xMax),
                Mathf.Clamp(player.Feet - Player.Height * .5f + player.Vy * .08f, DashArea.yMin, DashArea.yMax));
            Vector2 displacement = target - RouteStart;
            float length = displacement.magnitude;
            Vector2 direction = length < 6 ? new Vector2(RouteStart.x < 360 ? 1 : -1, 0) : displacement / length;
            float allowedX = AxisTravel(RouteStart.x, direction.x, DashArea.xMin, DashArea.xMax);
            float allowedY = AxisTravel(RouteStart.y, direction.y, DashArea.yMin, DashArea.yMax);
            float distance = Mathf.Min(Mathf.Max(length + 66, 104), Mathf.Min(allowedX, allowedY));
            RouteEnd = RouteStart + direction * distance;
            Face(direction.x);
            play(SoundCue.CowWarning);
            Begin(DoroMotion.Warning, GameTuning.DoroDashWarning);
        }

        static float AxisTravel(float origin, float direction, float min, float max)
        {
            if (Mathf.Abs(direction) < .0001f) return float.PositiveInfinity;
            return ((direction > 0 ? max : min) - origin) / direction;
        }

        void Dock(List<Platform> platforms)
        {
            // Lower than every live lane, including drifting platforms still entering from either side.
            float y = Mathf.Max(GameTuning.VoidTop - 6, LowestPlatform(platforms) + GameTuning.DoroDropClearance);
            float x = PlatformPosition.x < 360 ? 95 : 625;
            StartMove(DoroMotion.Docking, new Vector2(x, y), .78f);
        }

        static float LowestPlatform(List<Platform> platforms)
        {
            float lowest = 0;
            foreach (var p in platforms)
                if (!p.Gone) lowest = Mathf.Max(lowest, p.Y);
            return lowest;
        }

        void Face(float horizontal)
        {
            if (Mathf.Abs(horizontal) > .01f) Facing = horizontal > 0 ? 1 : -1;
        }

        void StartMove(DoroMotion state, Vector2 destination, float seconds)
        {
            moveStart = PlatformPosition;
            moveEnd = destination;
            if (state != DoroMotion.Arriving) Face(moveEnd.x - moveStart.x);
            Begin(state, seconds);
        }

        void MovePlatform() => Carry(Vector2.Lerp(moveStart, moveEnd, Mathf.SmoothStep(0, 1, Progress)));

        void Carry(Vector2 point)
        {
            PlatformPosition = point;
            Feet = point;
        }

        void Begin(DoroMotion state, float seconds)
        {
            Motion = state;
            duration = seconds;
            Age = 0;
        }
    }
}
