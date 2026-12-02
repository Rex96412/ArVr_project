using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum PlatformKind { Relay, Normal, Spikes, Swift, Shrink, Grow, Crumble, Bounce, Fake }
    public enum PlatformOrigin { Random, PlayerNearby, Manual }

    public sealed class Platform
    {
        public PlatformKind Kind;
        public PlatformOrigin Origin;
        public Vector2 SpawnReference;
        public float X, Y, Width, BaseWidth, PreviousX, PreviousWidth, Speed, Age, Life;
        float kindStart;
        public int SpellTint { get; private set; }
        public void TintBySpell(int round) => SpellTint = round;
        public float Destination, Collapse = -1;
        public int Direction;
        public bool Anchored, Gone;
        public bool Entering { get; private set; }
        public void BeginEntry(int direction, float speed)
        {
            Direction = direction;
            Speed = speed;
            X = PreviousX = direction > 0 ? -Width / 2 : GameTuning.ArenaSize + Width / 2;
            Life += Mathf.Abs(Destination - X) / Speed;
            Entering = true;
        }
        public float Left => X - Width / 2f;
        public float Right => X + Width / 2f;
        public Rect Bounds => new Rect(Left, Y, Width, 14);
        public float Remaining => Life - Age;

        public bool Visited { get; private set; }
        public bool IsAboutToDisappear => Crumbling ||
            (Kind == PlatformKind.Shrink && Width < 47) ||
            Remaining < (Kind == PlatformKind.Relay ? GameTuning.RelayWarning : 1f);

        public bool Visit()
        {
            if (Visited) return false;
            Visited = true;
            return true;
        }

        public bool BreakFake()
        {
            if (Kind != PlatformKind.Fake || Gone) return false;
            Gone = true;
            return true;
        }

        public void Tick(float dt)
        {
            PreviousX = X;
            PreviousWidth = Width;
            Age += dt;
            if (Anchored && (Kind == PlatformKind.Relay || Origin == PlatformOrigin.PlayerNearby))
                X = Mathf.MoveTowards(X, Destination, Speed * dt);
            else
                X += Direction * Speed * dt;

            float kindAge = Age - kindStart;
            if (Kind == PlatformKind.Shrink)
                Width = BaseWidth - Mathf.Max(0, kindAge - 1.5f) * 17f;
            if (Kind == PlatformKind.Grow)
                Width = Mathf.Min(BaseWidth + 52, BaseWidth + Mathf.Max(0, kindAge - .8f) * 19);
            if (Origin == PlatformOrigin.PlayerNearby)
            {
                Width = Mathf.Min(Width, GameTuning.FrameRight - GameTuning.FrameLeft - 8);
                Destination = Mathf.Clamp(Destination, GameTuning.FrameLeft + 4 + Width / 2,
                    GameTuning.FrameRight - 4 - Width / 2);
                if (Entering && Mathf.Abs(X - Destination) < .001f) Entering = false;
                if (!Entering) X = Mathf.Clamp(X, GameTuning.FrameLeft + 4 + Width / 2,
                    GameTuning.FrameRight - 4 - Width / 2);
            }
            if (Collapse >= 0) Collapse -= dt;

            Gone |= Age >= Life || Width < 23 || (Collapse < 0 && Crumbling);
            if (!Anchored && (Right < -95 && Direction < 0 || Left > 815 && Direction > 0)) Gone = true;
        }

        public void Morph(PlatformKind kind)
        {
            Kind = kind;
            BaseWidth = Width;
            kindStart = Age;
        }

        public bool Crumbling { get; private set; }
        public void Trigger()
        {
            if (Kind != PlatformKind.Crumble || Crumbling) return;
            Crumbling = true;
            Collapse = .70f;
        }
    }

    public sealed class PlatformManager
    {
        public readonly List<Platform> Active = new List<Platform>(GameTuning.MaxLivePlatforms);
        public readonly List<Platform> SpawnedThisTick = new List<Platform>(3);
        public long SpawnBatch { get; private set; }
        readonly List<Platform> testPlatforms = new List<Platform>(GameTuning.MaxTestPlatforms);
        public int AutomaticCount
        {
            get
            {
                int count = 0;
                foreach (Platform p in Active)
                    if (!p.Gone && p.Origin != PlatformOrigin.Manual) count++;
                return count;
            }
        }
        static readonly PlatformKind[] Specials = {
            PlatformKind.Spikes, PlatformKind.Swift, PlatformKind.Shrink, PlatformKind.Grow, PlatformKind.Crumble, PlatformKind.Bounce
        };
        // The relay order keeps jumps below 90 px vertically and avoids reusing a height before the old one expires.
        static readonly int[] RelayHeights = { 556, 466, 376, 421, 511 };
        static readonly int[] DriftingHeights = { 276, 326, 606 };
        readonly System.Random random;
        float nextRelay, nextExtra;
        float nextRandomNormal = 3.5f;
        bool preferNearby = true;
        float lastX = 330;
        int direction = -1, nextRelayHeight = 3;
        public Platform NewRelay { get; private set; }
        public Platform NewNearby { get; private set; }
        public Platform Starter { get; private set; }
        public bool SpecialsUnlocked { get; private set; }
        public void UnlockSpecials() => SpecialsUnlocked = true;

        public PlatformManager(System.Random random)
        {
            this.random = random;
            Starter = Parked(345, RelayHeights[0], 153, 5.50f);
            Parked(464, RelayHeights[1], 124, 7.75f);
            Parked(255, RelayHeights[2], 119, 3.12f);
            Parked(139, DriftingHeights[0], 101, 21, PlatformKind.Normal);
            Parked(564, DriftingHeights[1], 102, 21, PlatformKind.Normal);
            nextRelay = .7f;
            nextExtra = 2f;
        }

        Platform Parked(float x, float y, float width, float life, PlatformKind kind = PlatformKind.Relay)
        {
            var p = new Platform {
                X = x, PreviousX = x, Y = y, Width = width, BaseWidth = width, PreviousWidth = width,
                Destination = x, Life = life, Anchored = true, Kind = kind
            };
            Active.Add(p);
            return p;
        }

        // Manual platforms have a separate FIFO budget and never occupy an automatic spawn slot.
        public Platform AddTestPlatform(Vector2 pointer)
        {
            testPlatforms.RemoveAll(p => p.Gone || !Active.Contains(p));
            if (testPlatforms.Count >= GameTuning.MaxTestPlatforms)
            {
                Platform oldest = testPlatforms[0];
                oldest.Gone = true; // Player / crate support references detach on their next update.
                Active.Remove(oldest);
                testPlatforms.RemoveAt(0);
            }
            const float width = 120;
            float x = Mathf.Clamp(pointer.x, GameTuning.FrameLeft + width / 2 + 4,
                GameTuning.FrameRight - width / 2 - 4);
            float y = Mathf.Clamp(pointer.y, GameTuning.FrameTop + 4, GameTuning.FrameBottom - 18);
            Platform platform = Parked(x, y, width, float.PositiveInfinity, PlatformKind.Normal);
            platform.Origin = PlatformOrigin.Manual;
            testPlatforms.Add(platform);
            return platform;
        }

        public void Tick(float dt, float time, Difficulty difficulty, EventKind rule, Action<Platform> onGone,
            Player player = null)
        {
            NewRelay = null;
            NewNearby = null;
            SpawnedThisTick.Clear();
            SpawnBatch++;
            int liveRelays = 0;
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                Platform p = Active[i];
                p.Tick(dt);
                if (p.Gone)
                {
                    if (p.X >= 0 && p.X <= 720) onGone(p);
                    Active.RemoveAt(i);
                }
                else if (p.Kind == PlatformKind.Relay && p.Origin != PlatformOrigin.Manual) liveRelays++;
            }

            float relayHeight = RelayHeights[nextRelayHeight];
            if (time >= nextRelay && liveRelays < GameTuning.MaxRelayPlatforms &&
                AutomaticCount < GameTuning.MaxLivePlatforms && HeightIsClear(relayHeight))
            {
                direction = -direction;
                float width = Range(111, 145);
                float target = SpreadX(Mathf.Max(GameTuning.FrameLeft + width / 2 + 4, lastX - GameTuning.MaxRelayHorizontalGap),
                    Mathf.Min(GameTuning.FrameRight - width / 2 - 4, lastX + GameTuning.MaxRelayHorizontalGap));
                nextRelayHeight = (nextRelayHeight + 1) % RelayHeights.Length;
                lastX = target;
                NewRelay = Parked(target, relayHeight, width, GameTuning.RelayLifetime);
                NewRelay.Direction = direction;
                NewRelay.Speed = difficulty.DriftSpeed + 150;
                NewRelay.X = NewRelay.PreviousX = direction > 0 ? -width / 2 : 720 + width / 2;
                SpawnedThisTick.Add(NewRelay);
                nextRelay = time + difficulty.RelayInterval;
            }

            if (time >= nextExtra)
            {
                if (AutomaticCount < GameTuning.MaxLivePlatforms)
                {
                    bool nearby = preferNearby && player != null && SpawnNearby(player, difficulty);
                    if (!nearby) SpawnExtra(difficulty, SpecialsUnlocked ? rule : EventKind.None);
                    preferNearby = !preferNearby;
                }
                float boost = rule == EventKind.Overdrive ? .81f : 1f;
                nextExtra = time + difficulty.ExtraInterval * boost * Range(.84f, 1.15f);
            }
            // Additional ordinary drifters have their own clock, leaving nearby attempts at their current cadence.
            if (time >= nextRandomNormal)
            {
                bool spawned = AutomaticCount < GameTuning.MaxLivePlatforms && SpawnExtra(difficulty, EventKind.None, true);
                nextRandomNormal = time + (spawned
                    ? Mathf.Lerp(GameTuning.RandomNormalIntervalStart, GameTuning.RandomNormalIntervalEnd, difficulty.Pace)
                    : .4f);
            }
        }

        float SpreadX(float min, float max)
        {
            float best = (min + max) * .5f, bestSpace = -1;
            for (int i = 0; i < 18; i++)
            {
                float candidate = i == 0 ? min : i == 1 ? max : Range(min, max);
                float space = GameTuning.ArenaSize;
                foreach (Platform p in Active)
                {
                    if (p.Gone) continue;
                    float x = p.Anchored && (p.Kind == PlatformKind.Relay || p.Origin == PlatformOrigin.PlayerNearby)
                        ? p.Destination : p.X;
                    if (x < GameTuning.FrameLeft || x > GameTuning.FrameRight) continue;
                    space = Mathf.Min(space, Mathf.Abs(candidate - x));
                }
                if (space <= bestSpace) continue;
                best = candidate;
                bestSpace = space;
            }
            return best;
        }

        bool SpawnNearby(Player player, Difficulty difficulty)
        {
            int count = 0;
            foreach (Platform p in Active)
                if (!p.Gone && p.Origin == PlatformOrigin.PlayerNearby) count++;
            if (count >= GameTuning.MaxNearbyPlatforms) return false;
            float maxRise = Player.MaximumJumpRise - GameTuning.NearbyJumpMargin;
            float minY = Mathf.Max(GameTuning.HudBottom + Player.Height + 4, player.Feet - maxRise);
            float maxY = Mathf.Min(GameTuning.VoidTop - 20, player.Feet - GameTuning.PlatformMinVerticalGap);
            if (minY > maxY) return false;
            float width = Range(80, 112);
            // The complete platform, not just its center, stays inside both the screen and the nearby range.
            float minX = Mathf.Max(GameTuning.FrameLeft + 4 + width / 2,
                player.X - GameTuning.NearbyHorizontalRange + width / 2);
            float maxX = Mathf.Min(GameTuning.FrameRight - 4 - width / 2,
                player.X + GameTuning.NearbyHorizontalRange - width / 2);
            if (minX > maxX) return false;
            for (int i = 0; i < 34; i++)
            {
                float y = i == 0 ? maxY : i == 1 ? minY : Range(minY, maxY);
                if (!HeightIsClear(y)) continue;
                // Keep extreme high/side placements within a normal standing jump's landing envelope.
                float rise = player.Feet - y;
                float flight = (GameTuning.JumpSpeed + Mathf.Sqrt(Mathf.Max(0,
                    GameTuning.JumpSpeed * GameTuning.JumpSpeed - 2 * GameTuning.Gravity * rise))) / GameTuning.Gravity;
                float reach = Mathf.Max(0, GameTuning.RunSpeed * flight -
                    GameTuning.RunSpeed * GameTuning.RunSpeed / (2 * GameTuning.AirAcceleration) + width / 2 + Player.HalfWidth - 12);
                float left = Mathf.Max(minX, player.X - reach), right = Mathf.Min(maxX, player.X + reach);
                if (left > right) continue;
                NewNearby = Parked(SpreadX(left, right), y, width, GameTuning.NearbyLifetime, PlatformKind.Normal);
                NewNearby.Origin = PlatformOrigin.PlayerNearby;
                NewNearby.SpawnReference = new Vector2(player.X, player.Feet);
                NewNearby.BeginEntry(NewNearby.Destination < GameTuning.ArenaSize / 2 ? 1 : -1,
                    difficulty.DriftSpeed + 150);
                SpawnedThisTick.Add(NewNearby);
                return true;
            }
            return false;
        }

        bool SpawnExtra(Difficulty difficulty, EventKind rule, bool normalOnly = false)
        {
            float height = OpenDriftHeight();
            if (height < 0) return false;

            int dir = random.Next(2) == 0 ? 1 : -1;
            int roll = random.Next(100);
            PlatformKind kind = PlatformKind.Normal;
            if (!normalOnly && SpecialsUnlocked && roll < 53 + 22 * difficulty.Pace)
            {
                kind = Specials[random.Next(Specials.Length)];
            }
            if (rule == EventKind.Ghosts && roll < 43) kind = PlatformKind.Fake;
            if (rule == EventKind.Bramble && roll < 47) kind = PlatformKind.Spikes;
            if (rule == EventKind.Erosion && roll < 55) kind = PlatformKind.Shrink;

            float speed = difficulty.DriftSpeed * Range(.59f, 1.12f);
            if (kind == PlatformKind.Swift) speed *= 1.66f;
            if (rule == EventKind.Overdrive) speed *= 1.28f;
            float width = Range(87, 139);
            float x = dir > 0 ? -width / 2 : 720 + width / 2;
            var spawned = new Platform {
                X = x, PreviousX = x, Y = height, Width = width, PreviousWidth = width, BaseWidth = width,
                Kind = kind, Direction = dir, Speed = speed, Life = 13f
            };
            Active.Add(spawned);
            SpawnedThisTick.Add(spawned);
            return true;
        }

        float OpenDriftHeight()
        {
            int offset = random.Next(DriftingHeights.Length);
            for (int i = 0; i < DriftingHeights.Length; i++)
            {
                float height = DriftingHeights[(offset + i) % DriftingHeights.Length];
                if (HeightIsClear(height)) return height;
            }
            return -1;
        }

        bool HeightIsClear(float height)
        {
            // Reserve the full lane while a platform can still enter, cross or grow inside the arena.
            foreach (var p in Active)
                if (!p.Gone && Mathf.Abs(p.Y - height) < GameTuning.PlatformMinVerticalGap) return false;
            return true;
        }

        float Range(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
    }
}
