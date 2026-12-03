using System;
using System.Collections.Generic;
using UnityEngine;

namespace PixelSurvival
{
    public enum EndReason { None, Void, NoHealth }

    public struct Particle
    {
        public Vector2 Position, Velocity;
        public float Life, Maximum;
        public int Palette, Size;
    }

    public sealed class RunWorld
    {
        public readonly PlatformManager Platforms;
        public readonly EnemyManager Enemies;
        public readonly PenguinEnemyManager Penguins;
        public readonly EventManager Events;
        public readonly ItemSystem Items = new ItemSystem();
        public readonly Player Player;
        public readonly BossEncounter Boss;
        public readonly List<Particle> Particles = new List<Particle>(180);
        readonly System.Random effects;
        readonly Action<SoundCue> sound;
        readonly Action damage, beamDodged;
        readonly Action<Platform> collapse;
        readonly Action<Vector2, int> impact;
        readonly Action<int> addScore;
        public int Score { get; private set; }
        public int BossProgressScore => Score - Boss.PatrickBonus;
        public int LatestPoints { get; private set; }
        public float ScoreFlash { get; private set; }
        public float Time { get; private set; }
        public float DamageFlash { get; private set; }
        public EndReason End { get; private set; }
        public Difficulty Difficulty => new Difficulty(Time);

        public RunWorld(int seed, Action<SoundCue> sound, PenguinShooterSettings penguinSettings = null)
        {
            this.sound = sound;
            var random = new System.Random(seed);
            effects = new System.Random(seed ^ 0x52B8);
            Platforms = new PlatformManager(random);
            Enemies = new EnemyManager(random);
            Penguins = new PenguinEnemyManager(seed ^ 0x3197, penguinSettings);
            Events = new EventManager(random);
            Player = new Player(Platforms.Starter);
            Platforms.Starter.Visit();
            damage = Damage;
            beamDodged = () => AddScore(GameTuning.BeamDodgePoints);
            collapse = Collapse;
            impact = Impact;
            addScore = AddScore;
            Boss = new BossEncounter(seed ^ 0x75C4, sound, impact, damage, addScore);
        }

        public void Tick(float dt, RunInput input)
        {
            if (End != EndReason.None) return;
            Boss.CheckScore(BossProgressScore, Player);
            if (Boss.FreezesWorld)
            {
                Boss.Tick(dt, Player, Platforms);
                return;
            }
            Time += dt;
            DamageFlash = Mathf.Max(0, DamageFlash - dt);
            ScoreFlash = Mathf.Max(0, ScoreFlash - dt);
            Difficulty difficulty = Difficulty;
            if (Platforms.SpecialsUnlocked) Events.Tick(dt, Time, difficulty);
            Platforms.Tick(dt, Time, difficulty, Events.Active, collapse, Player);
            Vector2 previousPlayerCenter = Player.Bounds.center;
            Player.Tick(dt, input, Platforms.Active);

            if (Player.Jumped)
            {
                sound(SoundCue.Jump);
                Burst(new Vector2(Player.X, Player.Feet - 2), 6, 0, 72);
            }
            if (Player.Landed)
            {
                sound(Player.Bounced ? SoundCue.Jump : SoundCue.Land);
                Burst(new Vector2(Player.X, Player.Feet - 2), Player.Bounced ? 12 : 5, Player.Bounced ? 2 : 0, 92);
                ScoreLanding(Player.Landing);
            }
            if (Player.FakePlatformsBroken > 0) AddScore(Player.FakePlatformsBroken * GameTuning.FakePlatformPoints);
            if (Player.Ground?.Kind == PlatformKind.Spikes) Damage();
            bool beamsWereUnlocked = Boss.BeamsUnlocked;
            Boss.Tick(dt, Player, Platforms);
            if (!beamsWereUnlocked && Boss.BeamsUnlocked)
                Enemies.ScheduleFirst(Time + GameTuning.BossBeamDelay);
            if (Boss.HoldsBackBeams) Enemies.SuppressUntil(Time + GameTuning.MiniBossBeamGrace);
            Items.Tick(dt, Time, input, Player, Platforms, Enemies, sound, impact, addScore, Penguins, Boss);
            if (Boss.BeamsUnlocked && !Boss.HoldsBackBeams)
                Enemies.Tick(dt, Time, difficulty, Player, damage, sound, beamDodged);
            Penguins.Tick(dt, Score, Player, previousPlayerCenter, Damage, sound);
            TickParticles(dt);
            if (Player.Health <= 0) Finish(EndReason.NoHealth);
            else if (Player.Feet > GameTuning.DeathLine) Finish(EndReason.Void);
        }

        void ScoreLanding(Platform platform)
        {
            if (!platform.Visit() || platform.Kind == PlatformKind.Spikes) return;
            int points = platform.Kind is PlatformKind.Normal or PlatformKind.Relay
                ? GameTuning.NormalPlatformPoints : GameTuning.SpecialPlatformPoints;
            AddScore(points);
        }

        void AddScore(int points)
        {
            Score += points;
            LatestPoints = points;
            ScoreFlash = .66f;
        }

        public void AdvanceTestBoss()
        {
            if (End != EndReason.None) return;
            bool beamsWereUnlocked = Boss.BeamsUnlocked;
            Boss.AdvanceToNext(Player, Platforms);
            if (!beamsWereUnlocked && Boss.BeamsUnlocked)
                Enemies.ScheduleFirst(Time + GameTuning.BossBeamDelay);
        }

        public void AddTestScore()
        {
            if (End == EndReason.None) AddScore(10);
        }

        public Platform AddTestPlatform(Vector2 pointer)
        {
            if (End != EndReason.None || !PenguinEnemyManager.SpawnBounds.Contains(pointer)) return null;
            return Platforms.AddTestPlatform(pointer);
        }

        void Finish(EndReason reason)
        {
            End = reason;
            sound(SoundCue.End);
        }

        void Damage()
        {
            Damage(1);
        }

        void Damage(int amount)
        {
            if (!Player.Damage(amount)) return;
            DamageFlash = .22f;
            Burst(new Vector2(Player.X, Player.Feet - 18), 18, 1, 140);
            sound(SoundCue.Damage);
        }

        void Collapse(Platform platform)
        {
            int palette = platform.Kind == PlatformKind.Fake ? 3 : 0;
            Burst(new Vector2(platform.X, platform.Y + 4), 14, palette, 150);
            if (platform.Crumbling || Player.Ground == platform) sound(SoundCue.Collapse);
        }

        void Impact(Vector2 point, int palette) => Burst(point, 13, palette, 150);

        void Burst(Vector2 point, int count, int palette, float speed)
        {
            for (int i = 0; i < count && Particles.Count < 170; i++)
            {
                double angle = effects.NextDouble() * 6.283185;
                float life = .22f + (float)effects.NextDouble() * .38f;
                float strength = speed * (.2f + (float)effects.NextDouble() * .8f);
                Particles.Add(new Particle {
                    Position = point, Velocity = new Vector2((float)Math.Cos(angle) * strength, (float)Math.Sin(angle) * strength - 48),
                    Life = life, Maximum = life, Palette = palette, Size = 2 + effects.Next(4)
                });
            }
        }

        void TickParticles(float dt)
        {
            for (int i = Particles.Count - 1; i >= 0; i--)
            {
                Particle p = Particles[i];
                p.Life -= dt;
                if (p.Life <= 0)
                {
                    Particles[i] = Particles[Particles.Count - 1];
                    Particles.RemoveAt(Particles.Count - 1);
                    continue;
                }
                p.Velocity.y += 360 * dt;
                p.Position += p.Velocity * dt;
                Particles[i] = p;
            }
        }
    }
}
