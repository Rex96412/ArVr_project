using System;
using UnityEditor;
using UnityEngine;
using PixelSurvival;

public static class TestShortcutChecks
{
    [MenuItem("Pixel Survival/Check test shortcuts")]
    public static void Run()
    {
        var world = new RunWorld(42, _ => { });
        for (int i = 0; i < 10; i++) world.AddTestScore();
        Check(world.Score == 100 && world.LatestPoints == 10 && world.ScoreFlash > 0,
            "Ten V presses award exactly 100 points through the normal score feedback.");
        world.Tick(GameTuning.Step, default);
        Check(world.Penguins.Spawned == 1 && world.Boss.Stage == BossStage.PlatformSpell,
            "Test score uses the actual penguin and boss encounter thresholds.");
        Platform p = world.AddTestPlatform(new Vector2(360, 450));
        Check(p != null && p.Kind == PlatformKind.Normal && p.X == 360 && p.Y == 450 && !p.Entering,
            "Middle click instantly creates an ordinary platform at the arena-space pointer.");
        float x = p.X;
        p.Tick(30);
        Check(!p.Gone && p.X == x, "Test platforms stay parked until a new run.");
        var player = new Player(p) { Ground = null, Feet = p.Y - 1, Vy = 160 };
        player.Tick(GameTuning.Step, default, world.Platforms.Active);
        Check(player.Ground == p, "The test platform supports normal player collision.");
        foreach (Vector2 point in new[] { new Vector2(24, 79), new Vector2(696, 687) })
        {
            Platform edge = world.AddTestPlatform(point);
            Check(edge.Left >= GameTuning.FrameLeft && edge.Right <= GameTuning.FrameRight &&
                edge.Y >= GameTuning.FrameTop && edge.Y + 18 <= GameTuning.FrameBottom,
                "A click next to a frame keeps the complete platform visible.");
        }
        Check(world.AddTestPlatform(new Vector2(360, 30)) == null, "Clicks on the HUD must not spawn a platform.");
        var manual = new System.Collections.Generic.List<Platform>();
        int autoCount = world.Platforms.AutomaticCount;
        for (int i = 0; i < 8; i++) manual.Add(world.AddTestPlatform(new Vector2(300 + i * 10, 500)));
        int manualCount = 0;
        foreach (Platform surface in world.Platforms.Active)
            if (surface.Origin == PlatformOrigin.Manual && !surface.Gone) manualCount++;
        Check(manualCount == 3 && world.Platforms.AutomaticCount == autoCount,
            "Manual platforms have their own three-platform budget, separate from automatic platforms.");
        for (int i = 0; i < manual.Count; i++)
            Check(world.Platforms.Active.Contains(manual[i]) == (i >= 5) && manual[i].Gone == (i < 5),
                "Keep exactly the three newest manual platforms, removing oldest first.");
        Check(p.Gone && !world.Platforms.Active.Contains(p), "The removed support must be marked gone.");
        player.Tick(GameTuning.Step, default, world.Platforms.Active);
        Check(player.Ground != p, "A player standing on a replaced platform detaches safely.");
        manual[6].Gone = true;
        world.AddTestPlatform(new Vector2(360, 520));
        Check(world.Platforms.Active.Contains(manual[5]) && !manual[5].Gone,
            "An already destroyed manual platform frees a slot without evicting another live platform.");
        Check(world.Platforms.Active.Count > GameTuning.MaxLivePlatforms,
            "The independent manual budget can coexist with automatic platforms above the automatic-only cap.");
        var budget = new PlatformManager(new System.Random(42));
        for (int i = 0; i < 3; i++) budget.AddTestPlatform(new Vector2(250 + i * 100, 670));
        Check(budget.Active.Count == 8 && budget.AutomaticCount == 5, "Three manual platforms do not fill automatic slots.");
        budget.Tick(0, .7f, new Difficulty(0), EventKind.None, _ => { });
        Check(budget.NewRelay != null && budget.AutomaticCount == 6,
            "Automatic generation continues even when combined visible count exceeds seven.");
        var ended = new RunWorld(42, _ => { });
        ended.Player.Health = 0;
        ended.Tick(GameTuning.Step, default);
        ended.AddTestScore();
        ended.AdvanceTestBoss();
        Check(ended.Score == 0 && ended.Boss.Stage == BossStage.Waiting && ended.AddTestPlatform(new Vector2(360, 450)) == null,
            "Test tools do not alter a finished run.");
        var fresh = new RunWorld(42, _ => { });
        Check(fresh.Score == 0 && fresh.Platforms.Active.Count == 5, "Restart clears test points and platforms.");
        fresh.AdvanceTestBoss();
        fresh.AdvanceTestBoss();
        Check(fresh.Boss.Stage == BossStage.Summoning && fresh.Score == 0 && fresh.BossProgressScore == 0,
            "P advances encounter stages without changing the score.");
        Debug.Log("Test shortcuts passed: score encounters, instant placement, collision, bounds, three-platform FIFO, independent automatic budget and restart.");
    }

    static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
}
