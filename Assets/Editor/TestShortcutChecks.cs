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
        for (int i = 0; i < 8; i++) world.AddTestPlatform(new Vector2(360, 500));
        Check(world.Platforms.Active.Count > GameTuning.MaxLivePlatforms,
            "Manual testing can add platforms even when the procedural platform budget is full.");
        var ended = new RunWorld(42, _ => { });
        ended.Player.Health = 0;
        ended.Tick(GameTuning.Step, default);
        ended.AddTestScore();
        Check(ended.Score == 0 && ended.AddTestPlatform(new Vector2(360, 450)) == null,
            "Test tools do not alter a finished run.");
        var fresh = new RunWorld(42, _ => { });
        Check(fresh.Score == 0 && fresh.Platforms.Active.Count == 5, "Restart clears test points and platforms.");
        Debug.Log("Test shortcuts passed: score encounters, instant placement, collision, bounds, manual budget override and restart.");
    }

    static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
}
