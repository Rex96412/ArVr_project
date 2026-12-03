using System;
using System.Collections.Generic;
using UnityEngine;
using PixelSurvival;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class GameplayChecks
{
    const float Step = GameTuning.Step;
    static void Silent(SoundCue cue) { }
    static void Ignore(Platform p) { }
    static void IgnoreImpact(Vector2 point, int effect) { }

#if UNITY_EDITOR
    [MenuItem("Pixel Survival/Run gameplay checks")]
#endif
    public static void Run()
    {
        OneWayLanding();
        ReachFirstRelay();
        ScoreUniquePlatforms();
        JumpForgivenessAndCarry();
        DropThroughAndFastFall();
        SpecialPlatforms();
        DamageVoidAndReset();
        BeamTiming();
        BeamDodgeReward();
        CrateInteractions();
        CratePersistsAndFalls();
        CrateLandingKeepsContactPoint();
        SpawnerAndDifficulty();
        BossScoreAndFreeze();
        CowWarningAndFall();
        CowClosesGapAndLocksAim();
        PursuerLandsOrFalls();
        BossSnapAndRetaliation();
        BossLaughHasThreeBeats();
        DoroMilestoneAndLaserGrace();
        DoroDashLocksAndClearsDrop();
        RepeatedMiniBossesAndRewards();
#if UNITY_EDITOR
        Debug.Log("Pixel Survival: twenty-two gameplay check groups passed.");
#else
        Console.WriteLine("Pixel Survival: twenty-two gameplay check groups passed.");
#endif
    }

    static void OneWayLanding()
    {
        var start = Surface(250, 550);
        var high = Surface(250, 470);
        var p = new Player(start);
        var platforms = new List<Platform> { start, high };
        p.Tick(Step, new RunInput { Jump = true }, platforms);
        Check(p.Vy < 0 && p.Ground == null, "Jump leaves standing surface.");
        float peak = p.Feet;
        for (int i = 0; i < 110; i++)
        {
            p.Tick(Step, default, platforms);
            peak = Mathf.Min(peak, p.Feet);
        }
        Check(peak < high.Y - 30 && p.Ground == high && p.Feet == high.Y,
            "Jump passes upward through platform and lands precisely on descent.");
        for (int i = 0; i < 25; i++) p.Tick(Step, new RunInput { Move = 1 }, platforms);
        Check(p.X > 275 && p.Vx > 230, "Movement accelerates to running speed.");
    }

    static void ReachFirstRelay()
    {
        var world = new RunWorld(42, Silent);
        Platform target = world.Platforms.Active[1];
        for (int i = 0; i < 145; i++)
        {
            int move = world.Player.X < target.X - 20 ? 1 : 0;
            world.Tick(Step, new RunInput { Move = move, Jump = i == 15 });
            if (world.Player.Ground == target) break;
        }
        Check(world.Player.Ground == target && world.Score == GameTuning.NormalPlatformPoints, "A start-to-relay jump lands and scores during a full run tick.");
    }

    static void ScoreUniquePlatforms()
    {
        var world = new RunWorld(42, Silent);
        for (int i = 0; i < 145; i++) world.Tick(Step, default);
        Check(world.Score == 0 && world.Time > 1 && world.Platforms.Starter.Visited,
            "Time and the initial foothold do not award points.");

        Platform a = Surface(345, 665), b = Surface(345, 665);
        LandOnFixture(world, a);
        Check(world.Score == 5 && a.Visited, "An ordinary platform awards five and is marked as visited.");
        LandOnFixture(world, b);
        LandOnFixture(world, a);
        Check(world.Score == 10 && b.Visited, "Backtracking between existing platforms cannot farm points.");

        Platform spring = Surface(345, 665);
        spring.Kind = PlatformKind.Bounce;
        LandOnFixture(world, spring);
        Check(world.Score == 20 && spring.Visited && world.Player.Bounced && world.Player.Ground == null,
            "A special bounce surface gives ten even though the player immediately leaves it.");
        spring.Morph(PlatformKind.Grow);
        LandOnFixture(world, spring);
        Check(world.Score == 20 && spring.Visited, "A changed platform keeps its visit history.");

        Platform spike = Surface(345, 665);
        spike.Kind = PlatformKind.Spikes;
        int health = world.Player.Health;
        LandOnFixture(world, spike);
        Check(world.Score == 20 && spike.Visited && world.Player.Health == health - 1, "Spikes never score and still damage the player.");
        world.Player.Invulnerability = 1;
        Platform protectedSpike = Surface(345, 665);
        protectedSpike.Kind = PlatformKind.Spikes;
        LandOnFixture(world, protectedSpike);
        Check(world.Score == 20 && world.Player.Health == health - 1, "An invulnerable spike landing earns zero.");

        Platform fake = Surface(345, 665);
        fake.Kind = PlatformKind.Fake;
        LandOnFixture(world, fake);
        Check(world.Score == 30 && fake.Gone && !fake.Visited && world.Player.Ground == null,
            "Breaking a fake while falling gives ten without counting a landing.");
        Check(!fake.BreakFake(), "A destroyed fake cannot score twice.");
        var enemy = new EnemyManager(new System.Random(42));
        enemy.ScheduleFirst(1);
        enemy.Tick(Step, 1, new Difficulty(1), world.Player, () => { }, Silent);
        var items = new ItemSystem();
        var target = enemy.Active;
        target.Phase = BeamPhase.Recovery;
        items.Projectiles.Add(new ThrownCrate {
            Position = target.Body.center, Velocity = Vector2.zero, CanInterrupt = true
        });
        int robotPoints = 0;
        items.Tick(Step, 1, default, world.Player, world.Platforms, enemy, Silent, IgnoreImpact, points => robotPoints += points);
        Check(target.Phase == BeamPhase.Retreat && robotPoints == 20,
            "Interrupting a laser robot with a crate awards twenty points.");
        items.Projectiles.Add(new ThrownCrate { Position = target.Body.center, CanInterrupt = true });
        items.Tick(Step, 1 + Step, default, world.Player, world.Platforms, enemy, Silent, IgnoreImpact, points => robotPoints += points);
        Check(robotPoints == 20, "A retreating laser robot cannot award points again.");
    }

    static void LandOnFixture(RunWorld world, Platform surface)
    {
        world.Platforms.Active.Add(surface);
        world.Player.Ground = null;
        world.Player.X = surface.X;
        world.Player.Feet = surface.Y - 1;
        world.Player.Vx = 0;
        world.Player.Vy = 250;
        world.Player.Coyote = 0;
        world.Tick(Step, default);
        world.Platforms.Active.Remove(surface);
    }

    static void EarnFixtureScore(RunWorld world, int score)
    {
        var ground = world.Player.Ground;
        float x = world.Player.X, feet = world.Player.Feet;
        while (world.Score < score)
        {
            int before = world.Score;
            LandOnFixture(world, Surface(345, 660));
            Check(world.Score == before + GameTuning.NormalPlatformPoints,
                "Milestone tests earn points from distinct regular platform contacts.");
        }
        world.Player.Ground = ground;
        world.Player.X = x;
        world.Player.Feet = feet;
        world.Player.Vx = world.Player.Vy = 0;
    }

    static void JumpForgivenessAndCarry()
    {
        var surface = Surface(250, 500);
        var platforms = new List<Platform> { surface };
        var p = new Player(surface);
        surface.Direction = 1;
        surface.Speed = 140;
        surface.Tick(Step);
        p.Tick(Step, default, platforms);
        Check(Mathf.Abs(p.X - surface.X) < .01f, "A standing player inherits platform movement.");
        p.X = surface.Right + Player.HalfWidth + 5;
        p.Tick(Step, default, platforms);
        p.Tick(Step, new RunInput { Jump = true }, platforms);
        Check(p.Jumped && p.Vy < 0, "Coyote jump works after walking off.");
        p = new Player(surface) { Ground = null, Feet = 475, Vy = 275, Coyote = 0 };
        p.Tick(Step, new RunInput { Jump = true }, platforms);
        for (int i = 0; i < 16; i++) p.Tick(Step, default, platforms);
        Check(p.Ground == null && p.Vy < 0, "Buffered jump fires on landing.");
    }

    static void DropThroughAndFastFall()
    {
        var upper = Surface(345, 460);
        upper.Speed = 100;
        upper.Direction = 1;
        var lower = Surface(345, 547);
        var platforms = new List<Platform> { upper, lower };
        var player = new Player(upper);
        upper.Tick(Step);
        player.Tick(Step, new RunInput { Drop = true, Jump = true }, platforms);
        Check(player.Ground == null && !player.Jumped && player.Feet > upper.Y &&
            player.Vy >= GameTuning.DropSpeed && player.X > 345,
            "A drop releases the moving platform only after carrying the player and takes precedence over jump.");
        for (int i = 0; i < 120 && player.Ground == null; i++) player.Tick(Step, default, platforms);
        Check(player.Ground == lower && player.Feet == lower.Y,
            "Dropping through the current surface still lands on the next one.");
        player.Tick(Step, new RunInput { Jump = true }, platforms);
        Check(player.Vy < 0 && player.Ground == null, "The player is now rising.");
        player.Tick(Step, new RunInput { Drop = true }, platforms);
        Check(player.Vy >= GameTuning.DropSpeed, "A midair drop cancels the rise and starts falling.");
    }

    static void SpecialPlatforms()
    {
        var bounce = Surface(250, 450);
        bounce.Kind = PlatformKind.Bounce;
        var fake = Surface(250, 430);
        fake.Kind = PlatformKind.Fake;
        var p = new Player(bounce) { Ground = null, Feet = 415, Vy = 840, Coyote = 0 };
        var platforms = new List<Platform> { bounce, fake };
        for (int i = 0; i < 7; i++) p.Tick(Step, default, platforms);
        Check(fake.Gone && p.Vy < -650 && p.Ground == null, "Fake collapses and bounce launches on contact.");
        var crumble = Surface(250, 460);
        crumble.Kind = PlatformKind.Crumble;
        crumble.Trigger();
        crumble.Tick(.72f);
        Check(crumble.Gone, "Crumbling platform expires on countdown.");
        var shrink = Surface(250, 460);
        shrink.Kind = PlatformKind.Shrink;
        shrink.Tick(2);
        Check(shrink.Width < shrink.BaseWidth && !shrink.Gone, "Shrink visibly narrows.");
        shrink.Tick(6);
        Check(shrink.Gone, "Shrink removes itself once too narrow.");
        var grow = Surface(250, 460);
        grow.Kind = PlatformKind.Grow;
        grow.Tick(8);
        Check(grow.Width == grow.BaseWidth + 52, "Growth respects the width limit.");
    }

    static void DamageVoidAndReset()
    {
        var world = new RunWorld(42, Silent);
        world.Platforms.Starter.Kind = PlatformKind.Spikes;
        world.Tick(Step, default);
        Check(world.Player.Health == 2, "Spike contact consumes health.");
        for (int i = 0; i < 75; i++) world.Tick(Step, default);
        Check(world.Player.Health == 2, "Invulnerability suppresses immediate repeated hits.");
        for (int i = 0; i < 290; i++) world.Tick(Step, default);
        Check(world.Player.Health == 0 && world.End == EndReason.NoHealth, "Zero health ends the run.");
        var restart = new RunWorld(42, Silent);
        Check(restart.End == EndReason.None && restart.Time == 0 && restart.Score == 0 && restart.Player.Health == 3
            && !restart.Player.HasCrate && restart.Enemies.Active == null, "A restart has clean state.");
        restart.Player.X = 50;
        restart.Player.Feet = 659;
        restart.Player.Ground = null;
        for (int i = 0; i < 45; i++) restart.Tick(Step, default);
        Check(restart.End == EndReason.Void && restart.Player.Health == 3, "The void ends a run with health remaining.");
    }

    static void BeamTiming()
    {
        var manager = new EnemyManager(new System.Random(99));
        var p = new Player(Surface(360, 495));
        int hits = 0;
        Action damage = () => hits++;
        float time = GameTuning.FirstEnemy;
        manager.Tick(Step, time, new Difficulty(time), p, damage, Silent);
        bool warned = false, fired = false;
        int recoveryTicks = 0, hitsAtRecovery = 0;
        float recoveryX = 0;
        for (int i = 0; i < 720; i++)
        {
            time += Step;
            manager.Tick(Step, time, new Difficulty(time), p, damage, Silent);
            if (manager.Active?.Phase == BeamPhase.Charge)
            {
                warned = true;
                Check(hits == 0, "Charging line has no damage.");
            }
            if (manager.Active?.Phase == BeamPhase.Fire)
            {
                Check(warned, "The beam always warns before firing.");
                fired = true;
            }
            if (manager.Active?.Phase == BeamPhase.Recovery)
            {
                if (recoveryTicks == 0)
                {
                    Check(fired, "Recovery starts after firing.");
                    recoveryX = manager.Active.Position;
                    hitsAtRecovery = hits;
                }
                recoveryTicks++;
                Check(manager.Active.Position == recoveryX && hits == hitsAtRecovery,
                    "The robot stays still and the beam deals no damage during recovery.");
            }
        }
        Check(Mathf.Abs(recoveryTicks * Step - 2f) <= Step * 1.01f,
            "The robot remains in recovery for two seconds.");
        Check(fired && hits > 0 && manager.Active == null, "Beam damages on its drawn band and leaves.");
    }

    static void BeamDodgeReward()
    {
        for (int outcome = 0; outcome < 4; outcome++)
        {
            var manager = new EnemyManager(new System.Random(31));
            var player = new Player(Surface(345, 510)) { Invulnerability = 10 };
            float time = 1;
            int points = 0, damageAttempts = 0;
            void Tick()
            {
                time += Step;
                manager.Tick(Step, time, new Difficulty(time), player, () => {
                    damageAttempts++;
                    player.Damage();
                }, Silent, () => points += GameTuning.BeamDodgePoints);
            }
            manager.ScheduleFirst(time);
            Tick();
            manager.Active.Phase = BeamPhase.Fire;
            manager.Active.Timer = GameTuning.BeamDuration;
            if (outcome != 1) player.Feet -= 90;
            Tick();

            if (outcome == 1) player.Feet -= 90;
            if (outcome == 2) manager.Interrupt();
            if (outcome == 3) manager.SuppressUntil(time + 2f);

            for (int i = 0; i < 120; i++) Tick();
            Check(points == (outcome == 0 ? GameTuning.BeamDodgePoints : 0),
                "Only a complete laser volley with no contact awards ten once.");
            if (outcome == 1)
                Check(damageAttempts > 0 && player.Health == GameTuning.MaxHealth,
                    "Even an invulnerable contact disqualifies the dodge reward.");
            if (outcome == 3)
                Check(manager.Active == null, "An interrupted boss window keeps the laser out and gives no points.");
        }
    }

    static void CrateInteractions()
    {
        var platforms = new PlatformManager(new System.Random(50));
        var enemy = new EnemyManager(new System.Random(80));
        var player = new Player(platforms.Starter);
        var items = new ItemSystem();
        int points = 0;
        Action<int> score = x => points += x;
        platforms.SpawnedThisTick.Add(platforms.Starter); // Fixture: a new safe platform carries the initial crate.
        items.Tick(Step, 3.1f, new RunInput { Interact = true }, player, platforms, enemy, Silent, IgnoreImpact, score);
        Check(player.HasCrate && items.Pickup == null, "E picks up a nearby crate.");
        var decoy = Surface(player.X + 95, player.Feet - 53);
        decoy.Width = 30;
        decoy.Kind = PlatformKind.Fake;
        platforms.Active.Add(decoy);
        var aim = ForwardCrateAim(player);
        var dots = new List<Vector2>();
        items.Preview(player, aim, platforms.Active, enemy, dots);
        Check(dots.Count > 0 && !decoy.Gone && player.HasCrate && items.Projectiles.Count == 0,
            "Aiming draws a trajectory without consuming the crate or breaking the fake platform.");
        items.Tick(Step, 3.2f, new RunInput { Throw = true, Aim = aim }, player, platforms, enemy, Silent, IgnoreImpact, score);
        Check(!player.HasCrate && items.Projectiles.Count == 1, "Mouse aim throws a held crate.");
        for (int i = 0; i < 46; i++)
            items.Tick(Step, 3.2f + i * Step, default, player, platforms, enemy, Silent, IgnoreImpact, score);
        Check(decoy.Gone && points == GameTuning.FakePlatformPoints && items.Projectiles.Count == 1,
            "A thrown crate reveals a fake and stays physical while in flight.");
        Check(float.IsPositiveInfinity(PixelSurvival.Collision.SegmentHit(new Vector2(1, 4), new Vector2(10, 4), new Rect(3, 8, 2, 1), 0)),
            "Swept projectile rejects a missed target.");
        var wallItems = new ItemSystem();
        var wallPlayer = new Player(Surface(640, 500)) { HasCrate = true };
        platforms.Active.Clear();
        var wallAim = new Vector2(GameTuning.ArenaSize, wallPlayer.Feet - 23);
        float wallX = GameTuning.ArenaSize - GameTuning.Wall - ItemSystem.CrateRadius;
        var wallLanding = wallItems.Preview(wallPlayer, wallAim, platforms.Active, enemy, dots);
        Check(!wallLanding.HasValue && dots[dots.Count - 1].x == wallX,
            "The guide stops at the wall without a landing marker.");
        int breaks = 0;
        for (int i = 0; i < 120; i++)
        {
            var input = new RunInput { Throw = i == 0, Aim = wallAim };
            wallItems.Tick(Step, 1 + i * Step, input, wallPlayer, platforms, enemy, Silent,
                (point, _) => { if (point.x == wallX) breaks++; }, score);
        }
        Check(wallItems.Projectiles.Count == 0 && breaks == 1, "The crate breaks at the wall instead of rebounding.");
    }

    static void CratePersistsAndFalls()
    {
        var manager = new PlatformManager(new System.Random(20));
        manager.Active.Clear();
        var upper = Surface(474, 520);
        upper.Speed = 45;
        upper.Direction = 1;
        var lower = Surface(508, 597);
        manager.Active.Add(upper);
        manager.Active.Add(lower);
        var player = new Player(Surface(240, 520)) { HasCrate = true };
        var enemies = new EnemyManager(new System.Random(20));
        var items = new ItemSystem();
        float time = 1;
        void Tick(RunInput input)
        {
            upper.Tick(Step);
            items.Tick(Step, time, input, player, manager, enemies, Silent, IgnoreImpact, _ => { });
            time += Step;
        }

        Tick(new RunInput { Throw = true, Aim = ForwardCrateAim(player) });
        for (int i = 0; i < 175 && items.Pickup == null; i++) Tick(default);
        Check(items.Pickup?.Support == upper && items.Projectiles.Count == 0 &&
            Mathf.Abs(items.Pickup.Position.y + ItemSystem.CrateRadius - upper.Y) < .01f,
            "A thrown box lands on a moving platform and remains a physical pickup at the surface.");
        float oldX = items.Pickup.Position.x;
        for (int i = 0; i < 20; i++) Tick(default);
        Check(items.Pickup.Position.x > oldX + 5, "A resting box moves with its platform.");
        lower.X = lower.PreviousX = items.Pickup.Position.x;
        upper.Gone = true;
        Tick(default);
        Check(items.Pickup == null && items.Projectiles.Count == 1, "A box falls when its platform disappears.");
        for (int i = 0; i < 120 && items.Pickup == null; i++) Tick(default);
        Check(items.Pickup?.Support == lower && items.Projectiles.Count == 0, "The same box lands again on the platform below.");
        var restedBox = items.Pickup;
        for (int i = 0; i < 120 * 4; i++) Tick(default);
        Check(items.Pickup == restedBox && items.Projectiles.Count == 0, "A resting box persists beyond the old respawn timer.");
        player.X = items.Pickup.Position.x;
        player.Feet = lower.Y;
        Tick(new RunInput { Interact = true });
        Check(player.HasCrate && items.Pickup == null, "The box can be picked up again after landing.");
    }

    static Vector2 ForwardCrateAim(Player player)
    {
        float time = GameTuning.CrateAimSeconds;
        return ItemSystem.HandPosition(player, 1) +
            new Vector2(560, -195 + GameTuning.CrateGravity * (time + Step) * .5f) * time;
    }

    static void CrateLandingKeepsContactPoint()
    {
        foreach (int direction in new[] { -1, 1 })
        {
            var manager = new PlatformManager(new System.Random(31));
            manager.Active.Clear();
            var platform = Surface(400, 520);
            platform.PreviousX = platform.X - 2;
            manager.Active.Add(platform);
            var player = new Player(manager.Starter);
            var enemies = new EnemyManager(new System.Random(31));
            var items = new ItemSystem();
            float edgeAtStart = platform.PreviousX + direction * platform.Width * .5f;
            var box = new ThrownCrate {
                Position = new Vector2(edgeAtStart + direction * 6, platform.Y - ItemSystem.CrateRadius - 1),
                Velocity = new Vector2(direction * 60, 240),
                TiltDirection = direction
            };
            Vector2 start = box.Position;
            items.Projectiles.Add(box);
            Vector2 effect = Vector2.zero;
            items.Tick(Step, 1, default, player, manager, enemies, Silent, (p, _) => effect = p, _ => { });
            Check(items.Pickup?.Support == platform && items.Projectiles.Count == 0,
                "The crate can land on either platform edge with a visible overlap.");
            float contactFraction = 1 / ((240 + GameTuning.CrateGravity * Step) * Step);
            float expectedX = start.x + box.Velocity.x * Step * contactFraction +
                (platform.X - platform.PreviousX) * (1 - contactFraction);
            Check(Mathf.Abs(items.Pickup.Position.x - expectedX) < .01f &&
                items.Pickup.Position.y + ItemSystem.CrateRadius == platform.Y,
                "The resting sprite stays at the collision position instead of snapping to the platform.");
            Check(effect.y == platform.Y && effect.x >= platform.Left && effect.x <= platform.Right,
                "Landing dust appears where the crate overlaps the platform.");
            Check(box.Angle == 0, "A descending box squares up before touchdown.");
        }
    }

    static void SpawnerAndDifficulty()
    {
        int mostPlatforms = 0;
        foreach (int seed in new[] { 18, 79, 1101, 4 })
        {
            var platforms = new PlatformManager(new System.Random(seed));
            var events = new EventManager(new System.Random(seed));
            platforms.UnlockSpecials();
            var previous = new Vector2(330, 498);
            var kinds = new HashSet<PlatformKind>();
            var rules = new HashSet<EventKind>();
            int direction = 0, relays = 0;
            float previousSpawn = 0;
            for (int tick = 1; tick <= 120 * 600; tick++)
            {
                float time = tick * Step;
                var d = new Difficulty(time);
                events.Tick(Step, time, d);
                platforms.Tick(Step, time, d, events.Active, Ignore);
                rules.Add(events.Active);
                for (int i = 0; i < platforms.Active.Count; i++)
                {
                    var live = platforms.Active[i];
                    kinds.Add(live.Kind);
                    for (int j = 0; j < i; j++)
                        if (Mathf.Abs(live.Y - platforms.Active[j].Y) < GameTuning.PlatformMinVerticalGap)
                            throw new InvalidOperationException($"Two active platforms share a height band at {time:0.00}s (seed {seed}).");
                }
                mostPlatforms = Math.Max(mostPlatforms, platforms.Active.Count);
                var relay = platforms.NewRelay;
                if (relay == null) continue;
                Check(relay.Direction != direction, "Relays enter from alternating arena sides.");
                Vector2 current = new Vector2(relay.Destination, relay.Y);
                Check(Mathf.Abs(previous.x - current.x) <= GameTuning.MaxRelayHorizontalGap + .1f && Mathf.Abs(previous.y - current.y) <= 90.1f,
                    "Relay destinations stay inside the jump envelope.");
                Check(relay.Life - Mathf.Abs(relay.Destination - relay.X) / relay.Speed > 5.5f,
                    "Relays stay usable after moving in.");
                if (relays > 0)
                    Check(time - previousSpawn <= GameTuning.RelayIntervalStart + .04f, "Relay timing leaves a continuous path.");
                previousSpawn = time;
                direction = relay.Direction;
                previous = current;
                relays++;
            }
            Check(relays > 240 && kinds.Count == 9 && rules.Count == 5, "Long runs exercise every platform and event.");
        }
        Check(mostPlatforms <= GameTuning.MaxLivePlatforms, $"Spawner caps live platforms; max {mostPlatforms}.");
#if UNITY_EDITOR
        Debug.Log($"Pixel Survival platform stress test: {mostPlatforms} active platforms at peak, 45 px height spacing held across all seeds.");
#else
        Console.WriteLine($"Platform stress test peak: {mostPlatforms} platforms.");
#endif
        FurthestRelayJump();
        Check(new Difficulty(150).Pace > new Difficulty(45).Pace && new Difficulty(45).Pace > new Difficulty(0).Pace,
            "Pace increases smoothly over time.");
    }

    static void FurthestRelayJump()
    {
        var start = Surface(285, 556);
        var high = Surface(285 + GameTuning.MaxRelayHorizontalGap, 466);
        var surfaces = new List<Platform> { start, high };
        var player = new Player(start);
        for (int step = 0; step < 120 && player.Ground != high; step++)
            player.Tick(Step, new RunInput {
                Move = player.X < high.X - 15 ? 1 : 0, Jump = step == 0
            }, surfaces);
        Check(player.Ground == high, "A standing player can reach the largest horizontal and upward relay gap in one jump.");
    }

    static void BossScoreAndFreeze()
    {
        var waveCounts = new HashSet<int>();
        RunWorld world = null;
        for (int seed = 1; seed <= 8; seed++)
        {
            var cues = new List<SoundCue>();
            world = new RunWorld(seed, cues.Add);
            var footing = Surface(345, 570);
            footing.Kind = PlatformKind.Normal;
            world.Player.X = footing.X;
            world.Player.Feet = footing.Y;
            world.Player.Ground = footing;

            EarnFixtureScore(world, GameTuning.BossSpellScore);
            Check(world.Boss.Stage == BossStage.Waiting && !world.Platforms.SpecialsUnlocked,
                "Special platforms are locked while waiting for the first score threshold.");
            foreach (var platform in world.Platforms.Active)
                Check(platform.Kind is PlatformKind.Normal or PlatformKind.Relay, "Only regular platforms spawn before the first spell.");
            world.Tick(Step, default);
            Check(world.Score == GameTuning.BossSpellScore && world.Boss.Stage == BossStage.PlatformSpell,
                "The first UFO starts at exactly 50 from platform landings.");

            int visits = 0, freezeSteps = 0, observedSpells = 0;
            float beganAt = world.Time;
            for (; visits < 120 * (GameTuning.BossFirstVisitSeconds + 2) && world.Boss.Stage == BossStage.PlatformSpell; visits++)
            {
                bool frozen = world.Boss.FreezesWorld;
                float time = world.Time, x = world.Player.X, clock = world.Player.AnimationClock;
                world.Tick(Step, frozen ? new RunInput { Jump = true, Move = 1 } : default);
                if (frozen)
                {
                    freezeSteps++;
                    Check(world.Time == time && world.Player.X == x && world.Player.AnimationClock == clock,
                        "A spell's brief impact stop freezes gameplay and ignores input.");
                }
                if (world.Boss.SpellsCompleted == observedSpells) continue;
                observedSpells = world.Boss.SpellsCompleted;
                Check(world.Boss.Marked.Count > 0, "Each wave changes an available platform.");
                foreach (var p in world.Boss.Marked)
                    Check(p.Kind is PlatformKind.Bounce or PlatformKind.Grow or PlatformKind.Crumble ||
                        (p.Kind == PlatformKind.Relay && p.SpellTint == observedSpells), "Every selected surface changes type or tint.");
                Check(world.Platforms.SpecialsUnlocked && footing.Kind == PlatformKind.Normal,
                    "The first wave unlocks specials and the player's current support stays safe.");
            }
            waveCounts.Add(observedSpells);
            Check(world.Boss.Stage == BossStage.BetweenVisits && Mathf.Abs(visits * Step - GameTuning.BossFirstVisitSeconds) < .035f &&
                Mathf.Abs(world.Time - beganAt - (visits - freezeSteps) * Step) < .035f &&
                observedSpells == world.Boss.SpellCount && freezeSteps > 0,
                "The first visit matches its configured duration, with gameplay between all spell impacts.");
            Check(cues.FindAll(cue => cue == SoundCue.BossCast).Count == observedSpells &&
                cues.FindAll(cue => cue == SoundCue.BossLaugh).Count == 1 &&
                cues.LastIndexOf(SoundCue.BossLaugh) > cues.LastIndexOf(SoundCue.BossSeal),
                "Each cast has one cue, then the ship laughs after the final spell.");
        }
        Check(waveCounts.SetEquals(new[] { 2, 3 }), "Both two- and three-wave visits occur across multiple seeds.");

        EarnFixtureScore(world, GameTuning.BossSummonScore);
        world.Tick(Step, default);
        Check(world.Score == GameTuning.BossSummonScore && world.Boss.Stage == BossStage.Summoning,
            "The UFO returns at 250 points to summon the cow.");
        float secondTime = world.Time;
        for (int i = 0; i < 120 * (GameTuning.BossVisitSeconds + 1) && world.Boss.Stage == BossStage.Summoning; i++)
        {
            world.Tick(Step, default);
            Check(world.Enemies.Active == null, "The beam stays out of the UFO encounter.");
        }
        Check(world.Time > secondTime && world.Boss.Stage == BossStage.Pursuit && world.Boss.Cow.Visible,
            "The second encounter summons the cow while the game keeps running.");
        var restart = new RunWorld(18, Silent);
        Check(restart.Boss.Stage == BossStage.Waiting && !restart.Platforms.SpecialsUnlocked && !restart.Boss.Cow.Visible,
            "A fresh round resets both visits and the platform unlock.");
    }

    static void CowWarningAndFall()
    {
        for (int limit = GameTuning.MinPursuitAttacks; limit <= GameTuning.MaxPursuitAttacks; limit++)
        {
            var left = Surface(237, 463);
            var right = Surface(424, 507);
            var platforms = new List<Platform> { left, right };
            var player = new Player(right);
            int hits = 0, warnings = 0;
            var cow = new PlatformPursuit(Silent, IgnoreImpact, () => hits++);
            cow.Summon(player, platforms, limit);
            bool sawFall = false, sawDefeat = false, finished = false;
            PursuitMotion previous = cow.Motion;
            for (int i = 0; i < 120 * 27 && !finished; i++)
            {
                sawFall |= cow.Motion == PursuitMotion.Falling;
                sawDefeat |= cow.Motion == PursuitMotion.Defeat && cow.Feet.y > GameTuning.VoidTop;
                if (cow.Motion == PursuitMotion.Warning && previous != PursuitMotion.Warning) warnings++;
                previous = cow.Motion;
                int before = hits;
                if (cow.Motion is PursuitMotion.Attacking or PursuitMotion.Warning)
                {
                    player.X = cow.Feet.x;
                    player.Feet = cow.Feet.y;
                    player.Ground = null;
                }
                finished = cow.Tick(Step, player, platforms);
                if (previous == PursuitMotion.Warning) Check(hits == before, "The attack warning has no collision damage.");
            }
            Check(warnings == limit && cow.Attacks == limit && hits == limit, "Each warned attack can hit once, and respects its attack budget.");
            Check(sawFall && sawDefeat && finished && !cow.Visible,
                "The cow misjumps into the void, plays defeat and leaves after the attack budget.");
        }
    }

    static void CowClosesGapAndLocksAim()
    {
        var left = Surface(185, 495);
        var center = Surface(376, 448);
        var right = Surface(610, 496);
        var withinReach = Surface(530, 485);
        var platforms = new List<Platform> { left, center, right, withinReach };
        var player = new Player(center);
        var cow = new PlatformPursuit(Silent, IgnoreImpact, () => { });
        cow.Summon(player, platforms, 3);
        float startX = cow.Feet.x;
        player.Ground = right;
        player.X = right.X;
        player.Feet = right.Y;
        for (int i = 0; i < 150 && cow.Motion != PursuitMotion.Following; i++) cow.Tick(Step, player, platforms);
        Check(cow.Motion == PursuitMotion.Following && cow.Marker.x - startX >= 100,
            "A far-away player forces a horizontal pursuit jump toward a reachable platform.");
        for (int i = 0; i < 160 && cow.Motion != PursuitMotion.Warning; i++) cow.Tick(Step, player, platforms);
        Check(cow.Motion == PursuitMotion.Warning && cow.Feet.x - startX >= 100,
            "The cow closes distance and starts attacking without repeat hops on its original spot.");
        Vector2 firstMark = cow.Marker;
        player.Ground = withinReach;
        player.X = withinReach.X - 20;
        player.Feet = withinReach.Y;
        player.Vx = -100;
        for (int i = 0; i < 42 && !cow.WarningLocked; i++) cow.Tick(Step, player, platforms);
        Vector2 redMark = cow.Marker;
        Check(cow.WarningLocked && Vector2.Distance(firstMark, redMark) >= 29,
            "Moving during the early warning changes the predicted pounce location.");
        player.Ground = right;
        player.X = right.X;
        player.Feet = right.Y;
        player.Vx = 150;
        for (int i = 0; i < 30; i++) cow.Tick(Step, player, platforms);
        Check(cow.Motion == PursuitMotion.Warning && Vector2.Distance(redMark, cow.Marker) < 1,
            "The final red marker locks long enough for the player to dodge.");
    }

    static void PursuerLandsOrFalls()
    {
        var high = Surface(315, 450);
        var low = Surface(400, 580);
        low.Width = low.PreviousWidth = 440;
        var surfaces = new List<Platform> { high, low };
        var player = new Player(high);
        var cow = new PlatformPursuit(Silent, IgnoreImpact, () => { });
        cow.Summon(player, new List<Platform> { high }, 4);
        for (int i = 0; i < 220 && cow.Motion != PursuitMotion.Attacking; i++) cow.Tick(Step, player, surfaces);
        Check(cow.Motion == PursuitMotion.Attacking && cow.Ground == null, "The pursuer releases its support on takeoff.");
        high.Gone = true;
        bool fell = false;
        float previousY = cow.Feet.y;
        for (int i = 0; i < 150 && cow.Ground == null; i++)
        {
            cow.Tick(Step, player, surfaces);
            if (cow.Motion == PursuitMotion.Falling && cow.Feet.y > previousY) fell = true;
            previousY = cow.Feet.y;
            if (cow.Motion == PursuitMotion.Ready)
                Check(cow.Ground == low, "The pursuer only recovers after real contact with the lower platform.");
        }
        Check(fell && cow.Ground == low && cow.Feet.y == low.Y,
            "An expired target leads to continuous falling and a real landing, without hovering.");

        low.Gone = true;
        bool finished = false;
        for (int i = 0; i < 240 && !finished; i++) finished = cow.Tick(Step, player, surfaces);
        Check(finished && !cow.Visible, "The pursuer cannot stand midair after its final support disappears.");
    }

    static void BossSnapAndRetaliation()
    {
        var cues = new List<SoundCue>();
        var world = new RunWorld(42, cues.Add);
        var footing = Surface(349, 554);
        world.Player.Ground = footing;
        world.Player.X = footing.X;
        world.Player.Feet = footing.Y;
        bool defeatFinished = false, robotWarned = false, playerLaughFinished = false;
        int snapCount = 0, poundCount = 0, laughCount = 0, playerLaughCount = 0;
        for (int i = 0; i < 120 * 120 && !(robotWarned && world.Boss.Stage == BossStage.BetweenVisits); i++)
        {
            if (world.Boss.Stage == BossStage.Waiting && world.Score < GameTuning.BossSpellScore)
                EarnFixtureScore(world, GameTuning.BossSpellScore);
            if (world.Boss.Stage == BossStage.BetweenVisits && world.Score < GameTuning.BossSummonScore)
                EarnFixtureScore(world, GameTuning.BossSummonScore);
            cues.Clear();
            bool hadCow = world.Boss.Cow.Visible;
            var previousMotion = world.Boss.Cow.Motion;
            bool wasLaughing = world.Boss.PlayerLaughing;
            float previousTime = world.Time, previousX = world.Player.X, previousAge = world.Player.AnimationClock;
            world.Player.Invulnerability = 2;
            world.Tick(Step, wasLaughing ? new RunInput { Jump = true, Move = 1 } : default);
            if (previousMotion == PursuitMotion.Defeat && !world.Boss.Cow.Visible)
            {
                defeatFinished = true;
                Check(world.Boss.PlayerLaughing && !world.Boss.ShowShip, "The player laugh starts after the cow's final defeat frame.");
            }
            if (wasLaughing)
            {
                Check(world.Time == previousTime && world.Player.X == previousX && world.Player.AnimationClock == previousAge,
                    "The laugh freezes scoring and physics without consuming movement or jump input.");
                if (!world.Boss.PlayerLaughing)
                {
                    playerLaughFinished = true;
                    Check(world.Boss.Stage == BossStage.Retaliation && world.Boss.ShowShip, "The UFO returns after the player laugh.");
                }
            }
            foreach (var cue in cues)
            {
                if (cue == SoundCue.BossLaugh)
                {
                    laughCount++;
                    Check(world.Boss.Stage == BossStage.PlatformSpell && world.Boss.ShipRow == 2 &&
                        world.Boss.ShipFrame == 3, "The laugh starts on the first open-mouth frame of the first visit.");
                }
                if (cue == SoundCue.PlayerLaugh)
                {
                    playerLaughCount++;
                    Check(defeatFinished && world.Boss.PlayerLaughing && !world.Boss.ShowShip &&
                        world.Boss.PlayerLaughProgress >= 1 / 3f, "Player laugh audio starts at the first open-mouth frame.");
                }
                if (cue == SoundCue.BossPound)
                {
                    poundCount++;
                    Check(playerLaughFinished && !world.Boss.Cow.Visible && world.Boss.ShipRow == 4 &&
                        world.Boss.ShipFrame == 2 * poundCount && !world.Boss.BeamsUnlocked,
                        "Both dashboard hits play after the defeat and before the robot snap, on their impact poses.");
                }
                if (cue == SoundCue.BossSnap)
                {
                    snapCount++;
                    Check(world.Boss.ShipRow == 3 && world.Boss.ShipFrame == 3, "Snaps land on the spark frame.");
                    if (snapCount == 1)
                        Check(!hadCow && world.Boss.Cow.Motion == PursuitMotion.Arriving && !world.Boss.BeamsUnlocked,
                            "The first snap summons only the cow.");
                    else
                        Check(defeatFinished && poundCount == 2 && world.Boss.BeamsUnlocked && world.Enemies.Active == null,
                            "Only the second snap schedules the beam robot, with a delay before entry.");
                }
            }
            if (snapCount < 2) Check(world.Enemies.Active == null, "No beam robot appears before the second snap.");
            robotWarned |= world.Enemies.Active?.Phase == BeamPhase.Charge;
        }
        Check(laughCount == 1 && playerLaughCount == 1 && snapCount == 2 && poundCount == 2 &&
            robotWarned && world.Boss.Stage == BossStage.BetweenVisits,
            "The UFO and player laugh once each, both snaps occur, and the robot warns before the Doro milestone.");
    }

    static void BossLaughHasThreeBeats()
    {
        float[] samples = ChiptuneAudio.CreateBossLaughSamples();
        Check(Mathf.Abs(samples.Length / 22050f - .85f) < .0001f, "Boss laugh is about 0.85 seconds.");
        float peak = 0;
        foreach (float sample in samples) peak = Mathf.Max(peak, Mathf.Abs(sample));
        Check(peak > .1f && peak <= .72f, "The synthesized laugh is audible with headroom.");
        float Energy(float begin, float end)
        {
            int first = Mathf.RoundToInt(begin * 22050), last = Mathf.RoundToInt(end * 22050);
            float sum = 0;
            for (int i = first; i < last; i++) sum += samples[i] * samples[i];
            return sum / (last - first);
        }
        Check(Energy(.044f, .124f) > Energy(.176f, .198f) * 4 &&
              Energy(.258f, .345f) > Energy(.397f, .421f) * 4 &&
              Energy(.49f, .63f) > Energy(.746f, .82f) * 4,
              "Three voiced beats are separated by clearly quieter intervals.");
    }

    static void DoroMilestoneAndLaserGrace()
    {
        var world = new RunWorld(42, Silent);
        var footing = Surface(349, 554);
        world.Player.Ground = footing;
        world.Player.X = footing.X;
        world.Player.Feet = footing.Y;
        bool arrived = false, warned = false, attacked = false, fell = false, defeated = false;
        bool lasersResumed = false, hadActiveBeamAtEntry = false;
        var lastMotion = DoroMotion.Hidden;
        for (int i = 0; i < 120 * 195 && !lasersResumed; i++)
        {
            if (world.Boss.Stage == BossStage.Waiting && world.Score < GameTuning.BossSpellScore)
                EarnFixtureScore(world, GameTuning.BossSpellScore);
            if (world.Boss.Stage == BossStage.BetweenVisits && world.Score < GameTuning.BossSummonScore)
                EarnFixtureScore(world, GameTuning.BossSummonScore);
            if (world.Boss.Stage == BossStage.BetweenVisits && world.Boss.BeamsUnlocked && world.Score < GameTuning.DoroScore)
            {
                EarnFixtureScore(world, GameTuning.DoroScore);
                if (world.Enemies.Active == null)
                {
                    world.Enemies.ScheduleFirst(world.Time);
                    world.Enemies.Tick(Step, world.Time, world.Difficulty, world.Player, () => { }, Silent);
                }
                world.Enemies.Active.Phase = BeamPhase.Fire;
                world.Enemies.Active.Timer = GameTuning.BeamDuration;
                hadActiveBeamAtEntry = true;
            }
            var previousEnemy = world.Enemies.Active;
            world.Player.Invulnerability = 2;
            world.Tick(Step, default);
            var doro = world.Boss.Doro;
            if (world.Score < GameTuning.DoroScore) Check(!doro.Visible, "Doro stays hidden before 700 points.");
            if (doro.Visible)
            {
                Check(world.Boss.Stage == BossStage.DoroPursuit && !world.Boss.Cow.Visible,
                    "Only one pursuer appears at a time.");
                Check(world.Enemies.Active == null, "The existing laser is canceled and no new laser overlaps the encounter.");
            }
            if (!arrived && doro.Motion == DoroMotion.Arriving)
            {
                arrived = true;
                Check(world.Score == GameTuning.DoroScore && world.Boss.BeamsUnlocked,
                    "Doro enters at 700 points after the UFO retaliation.");
            }
            warned |= doro.Motion == DoroMotion.Warning;
            attacked |= doro.Motion == DoroMotion.Dashing;
            fell |= doro.Motion == DoroMotion.Falling;
            if (lastMotion == DoroMotion.Defeat && doro.Motion == DoroMotion.Hidden)
            {
                defeated = true;
                Check(world.Boss.Stage == BossStage.BetweenVisits && doro.Attacks == doro.AttackLimit &&
                    world.Score == GameTuning.DoroScore + GameTuning.MiniBossDefeatPoints &&
                    doro.Attacks >= GameTuning.MinPursuitAttacks && doro.Attacks <= GameTuning.MaxPursuitAttacks,
                    "Doro finishes its dash budget, falls and leaves permanently.");
            }
            if (defeated)
            {
                Check(!doro.Visible, "Doro does not respawn when the score keeps rising.");
                lasersResumed |= previousEnemy == null && world.Enemies.Active != null;
            }
            lastMotion = doro.Motion;
        }
        Check(hadActiveBeamAtEntry && arrived && warned && attacked && fell && defeated && lasersResumed,
            "Doro enters, warns, attacks, retires into the void and laser robots resume.");
    }

    static void DoroDashLocksAndClearsDrop()
    {
        for (int limit = 2; limit <= 5; limit++)
        {
            var platform = Surface(340, 606);
            var platforms = new List<Platform> { platform };
            var player = new Player(Surface(340, 515));
            int hits = 0;
            var doro = new DoroDash(Silent, IgnoreImpact, () => hits++);
            doro.Summon(player, limit);
            int warns = 0, hitsAtWarning = 0;
            float warningSeconds = 0;
            var lastMotion = DoroMotion.Hidden;
            Vector2 fixedStart = default, fixedEnd = default;
            bool inserted = false, fellAfterExplosion = false, finished = false;

            for (int i = 0; i < 120 * 35 && !finished; i++)
            {
                if (doro.Motion == DoroMotion.Warning)
                {
                    if (lastMotion != DoroMotion.Warning)
                    {
                        warns++;
                        hitsAtWarning = hits;
                        warningSeconds = 0;
                        fixedStart = doro.RouteStart;
                        fixedEnd = doro.RouteEnd;
                        if (warns == 1)
                        {
                            Check(Mathf.Abs(fixedEnd.x - fixedStart.x) > 100 && Mathf.Abs(fixedEnd.y - fixedStart.y) > 25,
                                "Doro supports a diagonal dash.");
                            Vector2 intercept = Vector2.Lerp(fixedStart, fixedEnd, .55f);
                            player.X = intercept.x;
                            player.Feet = intercept.y + Player.Height * .5f;
                        }
                    }
                    warningSeconds += Step;
                    Check(doro.RouteStart == fixedStart && doro.RouteEnd == fixedEnd && hits == hitsAtWarning,
                        "A warning stays fixed and cannot cause damage.");
                }
                if (doro.Motion == DoroMotion.Dashing)
                {
                    Check(warningSeconds + .01f >= GameTuning.DoroDashWarning, "Every dash has a full warning window.");
                    Vector2 traveled = doro.Feet - Vector2.up * DoroDash.RideHeight - fixedStart;
                    Vector2 line = fixedEnd - fixedStart;
                    Check(Mathf.Abs(traveled.x * line.y - traveled.y * line.x) < .055f * line.magnitude &&
                        doro.Feet == doro.PlatformPosition, "Doro follows exactly the marked straight line while supported by the platform.");
                    Check(hits <= hitsAtWarning + 1, "A dash can only hit once.");
                }
                if (doro.Motion == DoroMotion.Cracking && !inserted)
                {
                    platforms.Add(Surface(doro.PlatformPosition.x, 635));
                    inserted = true;
                }
                if (doro.Motion == DoroMotion.Falling)
                {
                    fellAfterExplosion = true;
                    foreach (var p in platforms)
                        Check(doro.PlatformPosition.y >= p.Y + GameTuning.DoroDropClearance - .01f,
                            "The platform explodes below all live platforms, even a platform introduced during cracking.");
                    Check(doro.Feet.x == doro.PlatformPosition.x && doro.Feet.y >= doro.PlatformPosition.y,
                        "Doro falls straight into the void from the explosion site.");
                }
                lastMotion = doro.Motion;
                finished = doro.Tick(Step, player, platforms);
            }
            Check(finished && warns == limit && doro.Attacks == limit && hits > 0 && fellAfterExplosion && !doro.Visible,
                "Doro completes the selected two-to-five dashes, explodes and falls out of play.");
        }
    }

    static void RepeatedMiniBossesAndRewards()
    {
        var world = new RunWorld(42, Silent);
        var footing = Surface(349, 554);
        world.Player.Ground = footing;
        world.Player.X = footing.X;
        world.Player.Feet = footing.Y;
        void TickProtected()
        {
            world.Player.Ground = footing;
            world.Player.X = footing.X;
            world.Player.Feet = footing.Y;
            world.Player.Invulnerability = 2;
            world.Tick(Step, default);
        }

        EarnFixtureScore(world, GameTuning.BossSpellScore);
        for (int i = 0; i < 120 * 16 && world.Boss.Stage != BossStage.BetweenVisits; i++) TickProtected();
        Check(world.Boss.Stage == BossStage.BetweenVisits && world.Score == GameTuning.BossSpellScore,
            "The initial flying saucer carries no mini-boss bonus.");

        int[] thresholds = { 250, 700, 1100, 1500 };
        for (int wave = 0; wave < thresholds.Length; wave++)
        {
            bool isDoro = wave % 2 == 1;
            int threshold = thresholds[wave];
            Check(world.Boss.NextMiniBossScore == threshold, "Cow first appears at 250, Doro at 700, then every 400 points.");
            if (world.BossProgressScore < threshold) EarnFixtureScore(world, threshold + world.Boss.PatrickBonus);
            TickProtected();
            if (wave == 2)
            {
                Check(world.Boss.Stage == BossStage.PatrickSummoning, "Patrick's 1000-point visit precedes this Cow.");
                for (int i = 0; i < 120 * 9 && world.Boss.Stage != BossStage.PatrickFight; i++) TickProtected();
                Check(world.Boss.Patrick.Visible, "Patrick finds a platform during the summon.");
                int progress = world.BossProgressScore;
                for (int hit = 0; hit < PatrickBoss.MaxHealth; hit++) world.Boss.Patrick.HitWithCrate();
                Check(world.LatestPoints == 400 && world.Score == progress + 400 && world.BossProgressScore == progress,
                    "Patrick's reward changes the displayed score while preserving boss progress.");
                for (int i = 0; i < 120 * 4 && world.Boss.Stage == BossStage.PatrickFight; i++) TickProtected();
                TickProtected();
            }
            Check(world.Boss.Stage == (isDoro ? BossStage.DoroPursuit : BossStage.Summoning),
                "Cow and Doro alternate when each threshold is crossed.");

            bool firstActorFrame = false;
            if (wave == 0)
            {
                for (int i = 0; i < 120 * 6 && world.Boss.Stage != BossStage.Pursuit; i++)
                {
                    TickProtected();
                    if (firstActorFrame || !world.Boss.Cow.Visible) continue;
                    firstActorFrame = true;
                    Check(world.Boss.Cow.Attacks == 0, "The first cow begins with a fresh attack budget.");
                }
                Check(world.Boss.Stage == BossStage.Pursuit && world.Boss.Cow.Visible, "Cow reaches its first pursuit.");
                EarnFixtureScore(world, GameTuning.DoroScore - 150);
            }

            int before = world.Score, bonuses = 0, ordinaryPoints = 0;
            for (int i = 0; i < 120 * 40 && world.Boss.Stage != BossStage.BetweenVisits; i++)
            {
                if (!firstActorFrame && (isDoro ? world.Boss.Doro.Visible : world.Boss.Cow.Visible))
                {
                    firstActorFrame = true;
                    int attacks = isDoro ? world.Boss.Doro.Attacks : world.Boss.Cow.Attacks;
                    Check(attacks == 0, "Each recurring actor starts with a fresh attack budget.");
                }
                int scoreAtStart = world.Score;
                TickProtected();
                Check(!world.Boss.Cow.Visible || !world.Boss.Doro.Visible, "Mini-bosses cannot overlap.");
                int earned = world.Score - scoreAtStart;
                if (earned < GameTuning.MiniBossDefeatPoints)
                {
                    ordinaryPoints += earned;
                    continue;
                }
                bonuses++;
                ordinaryPoints += earned - GameTuning.MiniBossDefeatPoints;
                Check(!world.Boss.Cow.Visible && !world.Boss.Doro.Visible, "The bonus waits until the actor finishes falling.");
                Check(world.Boss.Stage == (isDoro ? BossStage.BetweenVisits : BossStage.PlayerLaugh),
                    "Crossing a threshold via reward waits until the current closing sequence ends.");
            }
            Check(firstActorFrame && bonuses == 1 && world.Score == before + ordinaryPoints + GameTuning.MiniBossDefeatPoints &&
                world.Boss.Stage == BossStage.BetweenVisits, "All attacks, rewards and closing sequences resolve in order.");
            if (wave == 0) Check(world.Score > GameTuning.DoroScore, "The defeat reward can cross the next threshold.");
        }

        var restart = new RunWorld(42, Silent);
        Check(restart.Score == 0 && restart.Boss.NextMiniBossScore == GameTuning.BossSummonScore,
            "A new run starts with the first mini-boss threshold again.");
    }

    static Platform Surface(float x, float y) => new Platform {
        X = x, PreviousX = x, Y = y, Width = 120, PreviousWidth = 120, BaseWidth = 120, Life = 99
    };

    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
