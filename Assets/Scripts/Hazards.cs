using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum EventKind { None, Ghosts, Bramble, Overdrive, Erosion }
    public enum SoundCue { Jump, Land, Damage, Collapse, Pickup, Throw, Impact, Charge, Beam, End, Select, BossEnter, BossCast, BossSeal, CowWarning, CowLeap, CowFall, BossLaugh, BossSnap, BossPound, PlayerLaugh }

    public sealed class EventManager
    {
        static readonly EventKind[] Rules = { EventKind.Ghosts, EventKind.Bramble, EventKind.Overdrive, EventKind.Erosion };
        readonly System.Random random;
        int previous = -1;
        float next = GameTuning.FirstEvent;
        public EventKind Active { get; private set; }
        public float Remaining { get; private set; }
        public string Title => Active switch {
            EventKind.Ghosts => "GHOST PLATFORMS",
            EventKind.Bramble => "SPIKE SURGE",
            EventKind.Overdrive => "PLATFORM OVERDRIVE",
            EventKind.Erosion => "PLATFORM EROSION",
            _ => ""
        };

        public EventManager(System.Random random) => this.random = random;

        public void Tick(float dt, float time, Difficulty difficulty)
        {
            if (Active != EventKind.None)
            {
                Remaining -= dt;
                if (Remaining > 0) return;
                Active = EventKind.None;
                next = time + Mathf.Lerp(GameTuning.EventCooldownStart, GameTuning.EventCooldownEnd, difficulty.Pace) + random.Next(4);
            }
            if (time < next) return;
            int choice = random.Next(Rules.Length - (previous >= 0 ? 1 : 0));
            if (previous >= 0 && choice >= previous) choice++;
            previous = choice;
            Active = Rules[choice];
            Remaining = GameTuning.EventDuration + random.Next(4);
        }
    }

    public enum BeamPhase { Enter, Charge, Fire, Recovery, Retreat }

    public sealed class BeamEnemy
    {
        public int Side;
        public float Y, Position, Timer, ChargeTime;
        public BeamPhase Phase;
        public bool PlayerTouchedBeam;
        public float DisplayY => Phase == BeamPhase.Enter
            ? Mathf.Lerp(105, Y, Mathf.SmoothStep(0, 1, 1 - Timer / GameTuning.EnemyEntry)) : Y;
        public Rect Body => new Rect(Position - 21, DisplayY - 20, 42, 40);
        public Rect Laser => new Rect(GameTuning.Wall, Y - 8, 720 - 2 * GameTuning.Wall, 16);
    }

    public sealed class EnemyManager
    {
        readonly System.Random random;
        float next = GameTuning.FirstEnemy;
        public BeamEnemy Active { get; private set; }

        public EnemyManager(System.Random random) => this.random = random;

        public void Tick(float dt, float time, Difficulty difficulty, Player player, Action damage, Action<SoundCue> sound,
            Action onDodge = null)
        {
            if (Active == null)
            {
                if (time < next) return;
                int side = random.Next(2) == 0 ? -1 : 1;
                float y = Mathf.Clamp(player.Feet - 16, 185, 567);
                Active = new BeamEnemy { Side = side, Position = side < 0 ? -34 : 754, Y = y,
                    Timer = GameTuning.EnemyEntry, ChargeTime = difficulty.Charge };
            }
            var enemy = Active;
            enemy.Timer -= dt;
            float edge = enemy.Side < 0 ? 30 : 690;
            switch (enemy.Phase)
            {
                case BeamPhase.Enter:
                    enemy.Position = Mathf.MoveTowards(enemy.Position, edge, 175 * dt);
                    if (enemy.Timer <= 0)
                    {
                        enemy.Phase = BeamPhase.Charge;
                        enemy.Timer = enemy.ChargeTime;
                        sound(SoundCue.Charge);
                    }
                    break;
                case BeamPhase.Charge:
                    if (enemy.Timer <= 0)
                    {
                        enemy.Phase = BeamPhase.Fire;
                        enemy.Timer = GameTuning.BeamDuration;
                        sound(SoundCue.Beam);
                    }
                    break;
                case BeamPhase.Fire:
                    if (enemy.Timer <= 0)
                    {
                        enemy.Phase = BeamPhase.Recovery;
                        enemy.Timer = GameTuning.BeamRecovery;
                        if (!enemy.PlayerTouchedBeam) onDodge?.Invoke();
                    }
                    break;
                case BeamPhase.Recovery:
                    if (enemy.Timer <= 0)
                    {
                        enemy.Phase = BeamPhase.Retreat;
                        enemy.Timer = GameTuning.EnemyRetreat;
                    }
                    break;
                case BeamPhase.Retreat:
                    enemy.Position += enemy.Side * 175 * dt;
                    if (enemy.Timer <= 0)
                    {
                        Active = null;
                        next = time + difficulty.EnemyInterval + random.Next(3);
                    }
                    break;
            }
            if (Active != enemy) return;
            bool beamHit = enemy.Phase == BeamPhase.Fire && enemy.Laser.Overlaps(player.Bounds);
            bool bodyHit = (enemy.Phase == BeamPhase.Charge || enemy.Phase == BeamPhase.Fire) && enemy.Body.Overlaps(player.Bounds);
            if (beamHit) enemy.PlayerTouchedBeam = true;
            if (beamHit || bodyHit) damage();
        }

        public void ScheduleFirst(float time) => next = time;
        public void SuppressUntil(float time)
        {
            Active = null;
            next = Mathf.Max(next, time);
        }

        public void Interrupt()
        {
            if (Active == null) return;
            Active.Phase = BeamPhase.Retreat;
            Active.Timer = .38f;
        }
    }

    public sealed class CratePickup
    {
        public Platform Support;
        public float Offset;
        public Vector2 Position => new Vector2(Support.X + Offset, Support.Y - ItemSystem.CrateRadius);
    }

    public sealed class ThrownCrate
    {
        public Vector2 Position, Velocity;
        public float Angle, TiltDirection;
        public bool CanInterrupt;
    }

    public sealed class ItemSystem
    {
        public const float CrateRadius = 10, CrateFootHalfWidth = 9, MaxCrateTilt = 12;
        public static Vector2 HandPosition(Player player, int facing) =>
            new Vector2(ClampCrateX(player.X + facing * 22), player.Feet - 23);
        public readonly List<ThrownCrate> Projectiles = new List<ThrownCrate>(8);
        public CratePickup Pickup { get; private set; }
        float next = GameTuning.CrateRespawnDelay;
        long lastSpawnBatch = -1;

        static ThrownCrate Launch(Player player, Vector2 aim)
        {
            int facing = aim.x < player.X ? -1 : 1;
            Vector2 origin = HandPosition(player, facing);
            float time = GameTuning.CrateAimSeconds;
            Vector2 velocity = (aim - origin) / time;
            // Gravity is applied before movement each fixed step.
            velocity.y -= GameTuning.CrateGravity * (time + GameTuning.Step) * .5f;
            return new ThrownCrate {
                Position = origin, Velocity = velocity, TiltDirection = facing, CanInterrupt = true
            };
        }

        public Vector2? Preview(Player player, Vector2 aim, List<Platform> platforms, EnemyManager enemies,
            List<Vector2> dots, BossEncounter boss = null)
        {
            dots.Clear();
            var box = Launch(player, aim);
            for (int step = 1; step <= 240; step++)
            {
                if (MoveCrate(box, GameTuning.Step, platforms, enemies, null, null, null, out var landing, boss: boss, preview: true))
                {
                    dots.Add(box.Position);
                    return landing;
                }
                if (step % 5 == 0) dots.Add(box.Position);
            }
            return null;
        }

        public void Tick(float dt, float time, RunInput input, Player player, PlatformManager platforms,
            EnemyManager enemies, Action<SoundCue> sound, Action<Vector2, int> impact, Action<int> score,
            PenguinEnemyManager penguins = null, BossEncounter boss = null)
        {
            bool freshSpawns = platforms.SpawnBatch != lastSpawnBatch;
            lastSpawnBatch = platforms.SpawnBatch;
            if (Pickup != null)
            {
                Vector2 position = Pickup.Position;
                if (Pickup.Support.Gone || Mathf.Abs(Pickup.Offset) >= Pickup.Support.Width * .5f + CrateFootHalfWidth)
                {
                    Projectiles.Add(new ThrownCrate {
                        Position = position,
                        Velocity = new Vector2(dt > 0 ? (Pickup.Support.X - Pickup.Support.PreviousX) / dt : 0, 0)
                    });
                    Pickup = null;
                }
            }
            if (freshSpawns && Pickup == null && Projectiles.Count == 0 && !player.HasCrate && time >= next)
            {
                foreach (var p in platforms.SpawnedThisTick)
                {
                    if (p.Gone || p.Origin == PlatformOrigin.Manual || p.Remaining < 3 ||
                        p.Kind is not (PlatformKind.Relay or PlatformKind.Normal or PlatformKind.Swift or PlatformKind.Grow or PlatformKind.Bounce)) continue;
                    Pickup = new CratePickup { Support = p };
                    break;
                }
            }

            if (input.Interact && Pickup != null && !player.HasCrate &&
                Vector2.Distance(new Vector2(player.X, player.Feet - 15), Pickup.Position) < 63)
            {
                sound(SoundCue.Pickup);
                Pickup = null;
                player.HasCrate = true;
                player.PickupClock = .30f;
            }

            if (input.Throw && player.HasCrate)
            {
                var box = Launch(player, input.Aim);
                player.Facing = (int)box.TiltDirection;
                player.HasCrate = false;
                player.PickupClock = 0;
                Projectiles.Add(box);
                sound(SoundCue.Throw);
            }

            for (int i = Projectiles.Count - 1; i >= 0; i--)
            {
                if (!MoveCrate(Projectiles[i], dt, platforms.Active, enemies, sound, impact, score, out _, penguins, boss)) continue;
                if (Pickup == null) next = time + GameTuning.CrateRespawnDelay;
                Projectiles.RemoveAt(i);
            }
            if (Pickup != null || Projectiles.Count > 0 || player.HasCrate)
                next = time + GameTuning.CrateRespawnDelay;
        }

        bool MoveCrate(ThrownCrate box, float dt, List<Platform> platforms, EnemyManager enemies,
            Action<SoundCue> sound, Action<Vector2, int> impact, Action<int> score, out Vector2? landing,
            PenguinEnemyManager penguins = null, BossEncounter boss = null, bool preview = false)
        {
            landing = null;
            Vector2 from = box.Position;
            box.Velocity.y = Mathf.Min(850, box.Velocity.y + GameTuning.CrateGravity * dt);
            Vector2 to = from + box.Velocity * dt;
            float wallX = ClampCrateX(box.Velocity.x < 0 ? 0 : GameTuning.ArenaSize);
            bool hitsWall = (box.Velocity.x < 0 && to.x <= wallX) ||
                (box.Velocity.x > 0 && to.x >= wallX);
            float wallHit = hitsWall
                ? Mathf.InverseLerp(from.x, to.x, wallX)
                : float.PositiveInfinity;
            float tilt = MaxCrateTilt * box.TiltDirection * (1 - Mathf.Clamp01(box.Velocity.y / 155));
            box.Angle = Mathf.MoveTowards(box.Angle, tilt, 112 * dt);

            var enemy = enemies.Active;
            float enemyHit = box.CanInterrupt && enemy != null && enemy.Phase != BeamPhase.Retreat
                ? Collision.SegmentHit(from, to, enemy.Body, CrateRadius) : float.PositiveInfinity;
            PenguinShooter penguin = null;
            float penguinHit = box.CanInterrupt && penguins != null
                ? penguins.CrateContact(from, to, CrateRadius, out penguin) : float.PositiveInfinity;
            bool hitsPenguin = penguinHit < enemyHit;
            enemyHit = Mathf.Min(enemyHit, penguinHit);
            BossCrateTarget bossTarget = BossCrateTarget.None;
            float bossHit = box.CanInterrupt && boss != null
                ? boss.CrateContact(from, to, CrateRadius, preview, out bossTarget) : float.PositiveInfinity;
            bool hitsBoss = bossHit < enemyHit;
            enemyHit = Mathf.Min(enemyHit, bossHit);
            Platform target = null;
            float shieldHit = boss?.ShieldContact(from, to, CrateRadius, preview) ?? float.PositiveInfinity;
            float first = Mathf.Min(shieldHit, Mathf.Min(enemyHit, wallHit));
            Vector2 radius = new Vector2(0, CrateRadius);
            foreach (var platform in platforms)
            {
                if (platform.Kind == PlatformKind.Fake) continue;
                float contact = Collision.TopContact(from + radius, to + radius, CrateFootHalfWidth, platform);
                if (contact >= first) continue;
                first = contact;
                target = platform;
            }

            if (!preview)
            {
                foreach (var platform in platforms)
                {
                    if (platform.Gone || platform.Kind != PlatformKind.Fake) continue;
                    float contact = Collision.SegmentHit(from, to, platform.Bounds, CrateRadius);
                    if (float.IsPositiveInfinity(contact) || contact > first || !platform.BreakFake()) continue;
                    score(GameTuning.FakePlatformPoints);
                    impact(Vector2.Lerp(from, to, contact), 3);
                    sound(SoundCue.Impact);
                }
            }

            if (target != null)
            {
                Vector2 point = Vector2.Lerp(from, to, first);
                float center = Mathf.Lerp(target.PreviousX, target.X, first);
                // Carry the contact point through the rest of this tick as the platform moves.
                float x = ClampCrateX(point.x + (target.X - center));
                box.Position = new Vector2(x, target.Y - CrateRadius);
                var contact = new Vector2(Mathf.Clamp(x, target.Left, target.Right), target.Y);
                impact?.Invoke(contact, 0);
                sound?.Invoke(SoundCue.Impact);
                if (target.Kind == PlatformKind.Bounce)
                {
                    if (preview)
                    {
                        landing = contact;
                        return true;
                    }
                    box.Velocity.y = -415;
                    box.Angle = 0;
                    box.TiltDirection *= .55f;
                    return false;
                }
                landing = contact;
                if (preview) return true;
                target.Trigger();
                Pickup = new CratePickup { Support = target, Offset = box.Position.x - target.X };
                return true;
            }

            if (!float.IsPositiveInfinity(shieldHit) && shieldHit <= enemyHit && shieldHit <= wallHit)
            {
                var point = Vector2.Lerp(from, to, shieldHit);
                box.Position = point;
                if (preview) return true;
                boss.ReflectCrate(box, shieldHit, dt);
                Vector2 onBubble = boss.ShieldCenter + (box.Position - boss.ShieldCenter).normalized * BossEncounter.ShieldRadius;
                impact(onBubble, 2);
                sound(SoundCue.Impact);
                return false;
            }

            if (enemyHit < wallHit)
            {
                box.Position = Vector2.Lerp(from, to, enemyHit);
                if (preview) return true;
                box.Velocity.x *= -.24f;
                box.Velocity.y = Mathf.Min(box.Velocity.y, -90);
                box.TiltDirection *= -.38f;
                box.CanInterrupt = false;
                if (hitsBoss) boss.HitWithCrate(bossTarget);
                else if (hitsPenguin) penguin.KnockDown();
                else
                {
                    enemies.Interrupt();
                    score(GameTuning.CrateBeamInterruptPoints);
                }
                impact(box.Position, 2);
                sound(SoundCue.Impact);
                return false;
            }

            if (!float.IsPositiveInfinity(wallHit))
            {
                box.Position = new Vector2(wallX, Mathf.Lerp(from.y, to.y, wallHit));
                impact?.Invoke(box.Position, 3);
                sound?.Invoke(SoundCue.Impact);
                return true;
            }
            box.Position = to;
            return to.y - CrateRadius > GameTuning.ArenaSize;
        }
        static float ClampCrateX(float x) => Mathf.Clamp(x, GameTuning.Wall + CrateRadius,
            GameTuning.ArenaSize - GameTuning.Wall - CrateRadius);
    }
}
