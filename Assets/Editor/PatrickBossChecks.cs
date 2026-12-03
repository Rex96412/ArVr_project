using System;
using System.Collections.Generic;
using PixelSurvival;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class PatrickBossChecks
{
    const float Step = GameTuning.Step;
    static void Sound(SoundCue _) { }
    static void Effect(Vector2 _, int __) { }

#if UNITY_EDITOR
    [MenuItem("Pixel Survival/Run Patrick boss checks")]
#endif
    public static void Run()
    {
        CheckMotion();
        CheckEncounterAndCrates();
        CheckAdvanceShortcut();
        CheckStunOnlyBosses();
        CheckStunnedVoidDeaths();
#if UNITY_EDITOR
        Debug.Log("Pixel Survival: Patrick boss checks passed.");
#else
        Console.WriteLine("Pixel Survival: Patrick boss checks passed.");
#endif
    }

    static void CheckMotion()
    {
        var surface = Surface(500, 460);
        var player = new Player(Surface(320, 440));
        var platforms = new List<Platform> { surface };
        int damage = 0;
        var patrick = new PatrickBoss(Sound, Effect, () => damage++);
        Check(patrick.TrySummon(player, platforms), "Patrick chooses a solid spawn platform.");
        float initialX = patrick.Center.x;
        for (int i = 0; i < 119; i++) patrick.Tick(Step, player, platforms);
        Check(patrick.Motion == PatrickMotion.Walking && Mathf.Abs(patrick.Center.x - initialX) > 1 &&
            patrick.Center.y + PatrickBoss.StandHeight == surface.Y, "Patrick walks on the platform for a second.");
        while (patrick.Motion == PatrickMotion.Walking) patrick.Tick(Step, player, platforms);
        player.Feet = 360;
        while (patrick.Motion == PatrickMotion.Jumping) patrick.Tick(Step, player, platforms);
        Check(patrick.Motion == PatrickMotion.Spinning && patrick.Center.y < surface.Y - 80,
            "Patrick jumps before switching to the spin.");
        Vector2 locked = patrick.Velocity;
        player.X = 640;
        player.Feet = 620;
        for (int i = 0; i < 12; i++) patrick.Tick(Step, player, platforms);
        Check(patrick.Velocity == locked && Mathf.Abs(locked.magnitude - GameTuning.PatrickSpinSpeed) < .01f,
            "Moving the player after lock-on does not change the current spin direction.");

        Vector2 beforeCrossing = patrick.Center;
        var blocker = Surface(beforeCrossing.x - 65, beforeCrossing.y - 21);
        blocker.Width = blocker.PreviousWidth = 42;
        for (int i = 0; i < 82; i++) patrick.Tick(Step, player, platforms);
        Check(patrick.Velocity == locked && patrick.Center.x < blocker.Left &&
            !float.IsPositiveInfinity(PixelSurvival.Collision.SegmentHit(beforeCrossing, patrick.Center, blocker.Bounds, PatrickBoss.Radius)),
            "Patrick flies through a solid platform at the same heading and speed.");
        player.X = 45;
        player.Feet = 635;
        while (patrick.Age < GameTuning.PatrickRelockSeconds - 3 * Step)
        {
            patrick.Tick(Step, player, platforms);
            Check(Mathf.Abs(Mathf.Abs(patrick.Velocity.y) - Mathf.Abs(locked.y)) < .01f,
                "Moving players cannot trigger an early re-lock, even after a bounce.");
        }
        while (patrick.Age < GameTuning.PatrickRelockSeconds + Step) patrick.Tick(Step, player, platforms);
        Check(Mathf.Abs(Mathf.Abs(patrick.Velocity.y) - Mathf.Abs(locked.y)) > 10,
            "The next lock uses the player's new position after the full interval.");

        player.X = patrick.Center.x;
        player.Feet = patrick.Center.y + Player.Height * .5f;
        patrick.Tick(Step, player, platforms);
        Check(damage > 0, "The spin can hurt the player.");

        bool wallBounce = false;
        for (int i = 0; i < 1000 && !wallBounce; i++)
        {
            player.X = 675;
            player.Feet = patrick.Center.y + 17;
            Vector2 previous = patrick.Velocity;
            patrick.Tick(Step, player, platforms);
            Check(Mathf.Abs(patrick.Velocity.magnitude - GameTuning.PatrickSpinSpeed) < .01f,
                "The spin keeps the same speed through wall contacts and lock-ons.");
            bool rightBounce = patrick.Center.x > GameTuning.FrameRight - PatrickBoss.Radius - 5 &&
                previous.x > 0 && patrick.Velocity.x < 0;
            bool leftBounce = patrick.Center.x < GameTuning.FrameLeft + PatrickBoss.Radius + 5 &&
                previous.x < 0 && patrick.Velocity.x > 0;
            wallBounce = rightBounce || leftBounce;
        }
        Check(wallBounce, "The spin reflects at the arena boundary.");
    }

    static void CheckEncounterAndCrates()
    {
        var platforms = new PlatformManager(new System.Random(12));
        var player = new Player(platforms.Starter);
        platforms.Active.Clear();
        platforms.Active.Add(Surface(555, 445));
        int earned = 0, damage = 0;
        var boss = new BossEncounter(90, Sound, Effect, () => damage++, points => earned += points);
        boss.CheckScore(GameTuning.PatrickScore, player);
        AdvanceVisit(boss, player, platforms);
        boss.CheckScore(GameTuning.PatrickScore, player);
        Check(boss.Stage == BossStage.Summoning, "An earlier Cow visit takes precedence.");
        AdvanceVisit(boss, player, platforms);
        boss.CheckScore(GameTuning.PatrickScore, player);
        Check(boss.Stage == BossStage.DoroPursuit, "An earlier Doro visit takes precedence.");
        AdvanceVisit(boss, player, platforms);

        boss.CheckScore(GameTuning.PatrickScore - 1, player);
        Check(boss.Stage == BossStage.BetweenVisits, "Patrick waits for the score of 1000.");
        boss.CheckScore(GameTuning.PatrickScore, player);
        Check(boss.ShowShip && boss.HoldsBackBeams && !boss.Patrick.Visible, "The UFO enters before Patrick spawns.");
        for (int i = 0; i < 700 && boss.Stage != BossStage.PatrickFight; i++) boss.Tick(Step, player, platforms);
        Check(boss.Stage == BossStage.PatrickFight && boss.Patrick.Health == 3 && boss.Patrick.Motion == PatrickMotion.Spinning,
            "Patrick completes his entrance and starts with three health.");
        boss.CheckScore(1100, player);
        Check(boss.Stage == BossStage.PatrickFight, "The next Cow waits for the fight to end.");

        int before = earned;
        var catchPlatform = Surface(boss.Patrick.Center.x, 505);
        platforms.Active.Add(catchPlatform);
        var items = new ItemSystem();
        var enemies = new EnemyManager(new System.Random(5));
        for (int i = 0; i < 3; i++)
        {
            Vector2 center = boss.Patrick.Center;
            var crate = new ThrownCrate {
                Position = center + Vector2.left * (PatrickBoss.Radius + ItemSystem.CrateRadius + 2),
                Velocity = Vector2.right * 650, CanInterrupt = true
            };
            items.Projectiles.Add(crate);
            items.Tick(Step, 1, default, player, platforms, enemies, Sound, Effect, _ => { }, boss: boss);
            Check(boss.Patrick.Health == 2 - i && !crate.CanInterrupt &&
                boss.Patrick.StunRemaining == GameTuning.MiniBossStunSeconds,
                "Each thrown crate removes one cell and starts two seconds of stun.");
            crate.Position = center;
            items.Tick(Step, 1, default, player, platforms, enemies, Sound, Effect, _ => { }, boss: boss);
            Check(boss.Patrick.Health == 2 - i, "The same throw cannot remove another cell.");
            items.Projectiles.Clear();
            if (i == 0)
            {
                int beforeDamage = damage;
                player.X = center.x;
                player.Feet = center.y + Player.Height * .5f;
                boss.Tick(Step, player, platforms);
                Check(boss.Patrick.Center.x == center.x && boss.Patrick.Center.y > center.y,
                    "Stunned Patrick drops vertically under gravity.");
                for (int tick = 1; tick < 239; tick++) boss.Tick(Step, player, platforms);
                Check(boss.Patrick.Center.y >= platforms.Active[0].Y - PatrickBoss.StandHeight &&
                    boss.Patrick.Center.y <= catchPlatform.Y - PatrickBoss.StandHeight &&
                    damage == beforeDamage && boss.Patrick.StunRemaining > 0,
                    "A solid platform catches Patrick and contact stays harmless during stun.");
                for (int tick = 0; tick < 4; tick++) boss.Tick(Step, player, platforms);
                Check(boss.Patrick.Motion == PatrickMotion.Spinning && boss.Patrick.StunRemaining == 0,
                    "Patrick resumes flying after a nonfatal stun.");
            }
        }
        Check(boss.Patrick.Motion == PatrickMotion.Stunned && boss.Patrick.Health == 0 && boss.HoldsBackBeams, "The third hit still causes a stun drop.");
        Check(earned - before == 400 && boss.PatrickBonus == 400, "The third hit grants exactly 400 bonus points.");
        for (int tick = 0; tick < 239; tick++) boss.Tick(Step, player, platforms);
        Check(boss.Patrick.Visible && boss.Patrick.StunRemaining > 0 && boss.Patrick.Motion == PatrickMotion.Stunned,
            "A fatal hit still shows two seconds of stun before the defeat animation.");
        boss.CheckScore(1300, player);
        Check(boss.Stage == BossStage.PatrickFight, "Even a crossed threshold waits for Patrick's defeat animation.");
        AdvanceVisit(boss, player, platforms);
        Check(earned - before == 400, "Finishing the defeat animation cannot award the bonus again.");
        Check(!boss.HoldsBackBeams, "The fight releases the laser suppression after defeat.");
        int displayedScore = GameTuning.PatrickScore + boss.PatrickBonus;
        boss.CheckScore(displayedScore - boss.PatrickBonus, player);
        Check(boss.Stage == BossStage.BetweenVisits, "At 1400 display points and 1000 progress points the next Cow still waits.");
        boss.CheckScore(1100, player);
        Check(boss.Stage == BossStage.Summoning, "The recurring fight can start once Patrick is gone.");
    }

    static void CheckAdvanceShortcut()
    {
        var platforms = new PlatformManager(new System.Random(42));
        var player = new Player(platforms.Starter);
        int awarded = 0;
        var boss = new BossEncounter(42, Sound, Effect, () => { }, points => awarded += points);
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.PlatformSpell, "The first press starts the platform spell.");
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.Summoning && platforms.SpecialsUnlocked, "Skipping the spell preserves platform unlocks.");
        for (int i = 0; i < 240 && !boss.Cow.Visible; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.Visible, "The Cow is visible before skipping.");
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.DoroPursuit && boss.Doro.Visible && !boss.Cow.Visible && boss.BeamsUnlocked,
            "A press clears the active Cow and starts Doro directly.");
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.PatrickSummoning && !boss.Doro.Visible, "A press clears Doro and starts Patrick.");
        for (int i = 0; i < 240 && !boss.Patrick.Visible; i++) boss.Tick(Step, player, platforms);
        Check(boss.Patrick.Visible, "Patrick is visible before skipping.");
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.Summoning && !boss.Patrick.Visible && awarded == 0 && boss.PatrickBonus == 0,
            "Skipping Patrick starts the next Cow without any defeat points.");
        boss.AdvanceToNext(player, platforms);
        Check(boss.Stage == BossStage.DoroPursuit, "Later presses follow the Cow and Doro cycle.");
    }

    static void CheckStunOnlyBosses()
    {
        var platforms = new PlatformManager(new System.Random(12));
        var player = new Player(platforms.Starter);
        platforms.Active.Clear();
        platforms.Active.Add(Surface(490, 450));
        int awarded = 0, damage = 0;
        var boss = new BossEncounter(13, Sound, Effect, () => damage++, points => awarded += points);
        var items = new ItemSystem();
        var enemies = new EnemyManager(new System.Random(12));
        boss.AdvanceToNext(player, platforms);
        boss.AdvanceToNext(player, platforms);
        for (int i = 0; i < 800 && boss.Cow.Motion != PursuitMotion.Warning; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.Motion == PursuitMotion.Warning, "The Cow starts a warning before stun.");
        ThrowAt(boss.Cow.Body);
        Check(boss.Cow.StunRemaining == GameTuning.MiniBossStunSeconds &&
            boss.Cow.Motion == PursuitMotion.Ready && !boss.Doro.Visible, "A real crate hit cancels the Cow's warning.");
        for (int i = 0; i < 239; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.StunRemaining > 0 && boss.Cow.Attacks == 0 && awarded == 0 && damage == 0,
            "The Cow stays out of combat during the stun and earns no defeat reward.");
        for (int i = 0; i < 200 && boss.Cow.Motion != PursuitMotion.Attacking; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.Motion == PursuitMotion.Attacking && boss.Cow.StunRemaining == 0,
            "The Cow resumes its attack cycle afterward.");
        for (int i = 0; i < 15; i++) boss.Tick(Step, player, platforms);
        Vector2 airborne = boss.Cow.Feet;
        ThrowAt(boss.Cow.Body);
        boss.Tick(Step, player, platforms);
        Check(boss.Cow.Motion == PursuitMotion.Falling && boss.Cow.Feet.x == airborne.x &&
            boss.Cow.Feet.y > airborne.y, "A struck Cow drops vertically instead of finishing the leap.");
        int beforeDamage = damage;
        for (int i = 0; i < 55; i++)
        {
            player.X = boss.Cow.Feet.x;
            player.Feet = boss.Cow.Feet.y;
            boss.Tick(Step, player, platforms);
        }
        Check(damage == beforeDamage, "Stunning an airborne Cow prevents the pounce from dealing damage.");

        boss.AdvanceToNext(player, platforms);
        player.X = 330;
        player.Feet = 480;
        for (int i = 0; i < 400 && boss.Doro.Motion != DoroMotion.Dashing; i++) boss.Tick(Step, player, platforms);
        Check(boss.Doro.Motion == DoroMotion.Dashing, "Doro starts a dash before stun.");
        ThrowAt(boss.Doro.Body);
        Vector2 perch = boss.Doro.PlatformPosition;
        platforms.Active.Clear();
        int damageBeforeDoroStun = damage;
        for (int i = 0; i < 239; i++)
        {
            player.X = perch.x;
            player.Feet = perch.y;
            boss.Tick(Step, player, platforms);
            Check(boss.Doro.Feet == perch && boss.Doro.PlatformPosition == perch,
                "Doro stays on the hover platform while stunned over empty space.");
        }
        Check(boss.Doro.StunRemaining > 0 && boss.Doro.Attacks == 0 && awarded == 0 && damage == damageBeforeDoroStun,
            "A stunned Doro cannot dash or cause damage.");
        for (int i = 0; i < 120 && boss.Doro.Motion != DoroMotion.Warning; i++) boss.Tick(Step, player, platforms);
        Check(boss.Doro.StunRemaining == 0 && boss.Doro.Motion == DoroMotion.Warning &&
            boss.Doro.Age < .05f, "Doro shows a new warning before dashing again.");

        void ThrowAt(Rect body)
        {
            items.Projectiles.Clear();
            var crate = new ThrownCrate {
                Position = new Vector2(body.xMin - ItemSystem.CrateRadius - 2, body.center.y),
                Velocity = Vector2.right * 650, CanInterrupt = true
            };
            items.Projectiles.Add(crate);
            items.Tick(Step, 1, default, player, platforms, enemies, Sound, Effect, _ => { }, boss: boss);
            Check(!crate.CanInterrupt && crate.Velocity.x < 0, "The boss blocks and reflects the thrown crate.");
            items.Projectiles.Clear();
        }
    }

    static void CheckStunnedVoidDeaths()
    {
        var platforms = new PlatformManager(new System.Random(9));
        var player = new Player(platforms.Starter);
        platforms.Active.Clear();
        int points = 0;
        var boss = new BossEncounter(9, Sound, Effect, () => { }, award => points += award);

        boss.AdvanceToNext(player, platforms);
        boss.AdvanceToNext(player, platforms);
        for (int i = 0; i < 400 && !boss.Cow.Visible; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.Visible, "The Cow can be struck over the void.");
        PlaceFakeUnder(boss.Cow.Feet);
        boss.Cow.HitWithCrate();
        for (int i = 0; i < 120 && boss.Cow.Motion != PursuitMotion.Defeat; i++) boss.Tick(Step, player, platforms);
        Check(boss.Cow.Motion == PursuitMotion.Defeat && boss.Cow.StunRemaining == 0,
            "A stunned Cow falls through a fake platform and dies before the stun wears off.");
        AdvanceVisit(boss, player, platforms);
        Check(points == GameTuning.MiniBossDefeatPoints, "A Cow void death grants the ordinary reward once.");

        boss.AdvanceToNext(player, platforms);
        for (int i = 0; i < 150 && boss.Doro.Motion != DoroMotion.Warning; i++) boss.Tick(Step, player, platforms);
        Check(boss.Doro.Motion == DoroMotion.Warning, "Doro is hovering over the void.");
        AdvanceVisit(boss, player, platforms);
        Check(points == 2 * GameTuning.MiniBossDefeatPoints,
            "Doro's original platform failure still grants the ordinary reward once.");

        boss.AdvanceToNext(player, platforms);
        platforms.Active.Add(Surface(535, 460));
        for (int i = 0; i < 680 && boss.Patrick.Motion != PatrickMotion.Spinning; i++) boss.Tick(Step, player, platforms);
        Check(boss.Patrick.Motion == PatrickMotion.Spinning, "Patrick has a chance to spin before the void test.");
        PlaceFakeUnder(boss.Patrick.Center + Vector2.up * PatrickBoss.StandHeight);
        boss.Patrick.HitWithCrate();
        Check(boss.Patrick.Health == 2, "Patrick still has two cells after the first hit.");
        for (int i = 0; i < 120 && boss.Patrick.Motion != PatrickMotion.Defeat; i++) boss.Tick(Step, player, platforms);
        Check(boss.Patrick.Motion == PatrickMotion.Defeat && boss.Patrick.StunRemaining == 0 && boss.Patrick.Health == 0,
            "Falling into the void defeats Patrick with health remaining.");
        AdvanceVisit(boss, player, platforms);
        Check(points == 2 * GameTuning.MiniBossDefeatPoints + GameTuning.PatrickDefeatPoints &&
            boss.PatrickBonus == GameTuning.PatrickDefeatPoints, "A Patrick void death grants the 400 point bonus once.");

        void PlaceFakeUnder(Vector2 feet)
        {
            platforms.Active.Clear();
            Platform fake = Surface(feet.x, feet.y + 65);
            fake.Kind = PlatformKind.Fake;
            platforms.Active.Add(fake);
        }
    }

    static void AdvanceVisit(BossEncounter boss, Player player, PlatformManager platforms)
    {
        for (int i = 0; i < 6000 && boss.Stage != BossStage.BetweenVisits; i++) boss.Tick(Step, player, platforms);
        Check(boss.Stage == BossStage.BetweenVisits, "The encounter finishes within 50 seconds.");
    }

    static Platform Surface(float x, float y) => new Platform {
        X = x, PreviousX = x, Y = y, Width = 126, PreviousWidth = 126, BaseWidth = 126, Life = 99
    };

    static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
