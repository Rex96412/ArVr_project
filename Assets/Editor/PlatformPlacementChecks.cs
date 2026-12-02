using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using PixelSurvival;

public static class PlatformPlacementChecks
{
    [MenuItem("Pixel Survival/Check nearby platform placement")]
    public static void Run()
    {
        float measured = MeasureJump();
        Check(Mathf.Abs(measured - Player.MaximumJumpRise) < .02f, "Jump limit must match the actual player simulation.");
        foreach (float x in new[] { 40f, 360f, 680f })
        foreach (float feet in new[] { 220f, 550f })
        {
            var manager = new PlatformManager(new System.Random(42));
            manager.Active.Clear();
            var player = new Player(Surface(x, feet));
            manager.Tick(0, 2, new Difficulty(0), EventKind.None, _ => { }, player);
            Platform p = manager.NewNearby;
            Check(p != null, "Spawn a nearby platform even when the player is close to either wall.");
            Validate(p, measured);
            Reach(p);
            Check(p.Entering && (p.Right <= 0 || p.Left >= GameTuning.ArenaSize),
                "Nearby ordinary platform starts off screen and slides toward its landing point.");
            float oldDistance = Mathf.Abs(p.X - p.Destination);
            p.Tick(GameTuning.Step);
            Check(p.Entering && Mathf.Abs(p.X - p.Destination) < oldDistance,
                "Entry must progress smoothly without snapping to the visible boundary.");
            for (int i = 0; i < 360 && p.Entering; i++) p.Tick(GameTuning.Step);
            Check(!p.Entering && Mathf.Abs(p.X - p.Destination) < .001f && p.Kind == PlatformKind.Normal,
                "Platform stops at its complete visible landing point using the ordinary appearance.");
            float parkedX = p.X;
            p.Tick(.2f);
            Check(p.X == parkedX && p.Remaining > 8, "It stays parked and retains its usable lifetime after entry.");
            p.Morph(PlatformKind.Grow);
            for (int i = 0; i < 240; i++) p.Tick(GameTuning.Step);
            Check(p.Left >= GameTuning.FrameLeft && p.Right <= GameTuning.FrameRight,
                "A transformed growing nearby platform must remain fully on screen.");
        }

        int totalNearby = 0, randomNormals = 0, peakNearby = 0;
        foreach (int seed in new[] { 18, 79, 1101, 4 })
        {
            var manager = new PlatformManager(new System.Random(seed));
            var player = new Player(manager.Starter);
            var seen = new HashSet<Platform>();
            for (int tick = 1; tick <= 120 * 240; tick++)
            {
                float time = tick * GameTuning.Step;
                player.X = Mathf.Lerp(40, 680, .5f + .5f * Mathf.Sin(time * .17f));
                player.Feet = Mathf.Lerp(350, 620, .5f + .5f * Mathf.Sin(time * .13f));
                manager.Tick(GameTuning.Step, time, new Difficulty(time), EventKind.None, _ => { }, player);
                int nearby = 0;
                foreach (Platform p in manager.Active)
                {
                    if (p.Origin == PlatformOrigin.PlayerNearby)
                    {
                        nearby++;
                        Validate(p, measured);
                        if (seen.Add(p)) { totalNearby++; Reach(p); }
                    }
                    else if (p.Kind == PlatformKind.Normal && !p.Anchored && seen.Add(p)) randomNormals++;
                }
                peakNearby = Mathf.Max(peakNearby, nearby);
                Check(nearby <= 3, "At most three player-nearby platforms may exist.");
                Check(manager.Active.Count <= GameTuning.MaxLivePlatforms, "Keep the existing total platform cap.");
            }
        }
        Check(totalNearby > 10 && randomNormals > 10 && peakNearby > 0,
            "Stress run must exercise both nearby and random ordinary platform generation.");
        var capped = new PlatformManager(new System.Random(42));
        capped.Active.Clear();
        for (int i = 0; i < 3; i++)
        {
            Platform p = Surface(100 + i * 200, 150 + i * 50);
            p.Origin = PlatformOrigin.PlayerNearby;
            if (i == 0) p.Morph(PlatformKind.Grow);
            capped.Active.Add(p);
        }
        capped.Tick(0, 2, new Difficulty(0), EventKind.None, _ => { }, new Player(Surface(360, 620)));
        Check(capped.NewNearby == null, "Three existing nearby platforms block a fourth, including a transformed platform.");
        var extraRandom = new PlatformManager(new System.Random(42));
        extraRandom.Active.Clear();
        extraRandom.Tick(0, 2, new Difficulty(0), EventKind.None, _ => { });
        var beforeExtra = new HashSet<Platform>(extraRandom.Active);
        extraRandom.UnlockSpecials();
        extraRandom.Tick(0, 3.5f, new Difficulty(0), EventKind.Erosion, _ => { });
        bool addedOrdinaryDrifter = false;
        foreach (Platform p in extraRandom.Active)
            if (!beforeExtra.Contains(p) && !p.Anchored && p.Kind == PlatformKind.Normal && p.Origin == PlatformOrigin.Random)
                addedOrdinaryDrifter = true;
        Check(addedOrdinaryDrifter && extraRandom.NewNearby == null,
            "The extra timer adds a second-category ordinary drifter without advancing the nearby spawn clock.");
        PixelSurvival.PenguinShooterChecks.Run();
        Debug.Log($"Platform placement passed: jump rise {measured:0.00}, nearby {totalNearby}, random {randomNormals}, nearby peak {peakNearby}; all edge, jump and gameplay checks passed.");
    }

    static void Validate(Platform p, float jumpRise)
    {
        float x = p.Entering ? p.Destination : p.X;
        float left = x - p.Width / 2, right = x + p.Width / 2;
        Check(p.Y >= p.SpawnReference.y - jumpRise + 10 - .01f && p.Y < p.SpawnReference.y,
            "Nearby top must stay below jump maximum minus ten pixels.");
        Check(left >= p.SpawnReference.x - 62 * 3 - .01f && right <= p.SpawnReference.x + 62 * 3 + .01f,
            "Entire nearby platform stays within three model widths of the spawn-time player position.");
        Check(left >= GameTuning.FrameLeft && right <= GameTuning.FrameRight &&
            p.Y >= GameTuning.HudBottom && p.Y + 18 < GameTuning.FrameBottom,
            "The complete nearby platform must be visible.");
    }

    static void Reach(Platform p)
    {
        Platform start = Surface(p.SpawnReference.x, p.SpawnReference.y);
        var landing = Surface(p.Destination, p.Y);
        landing.Width = landing.PreviousWidth = p.Width;
        var player = new Player(start);
        var surfaces = new List<Platform> { start, landing };
        for (int i = 0; i < 150 && player.Ground != landing; i++)
            player.Tick(GameTuning.Step, new RunInput { Jump = i == 0,
                Move = Mathf.Abs(player.X - landing.X) < 12 ? 0 : player.X < landing.X ? 1 : -1 }, surfaces);
        Check(player.Ground == landing, "A nearby landing must be reachable with the actual normal jump controller.");
    }

    static float MeasureJump()
    {
        Platform start = Surface(360, 600);
        var player = new Player(start);
        float minimum = player.Feet;
        for (int i = 0; i < 150; i++)
        {
            player.Tick(GameTuning.Step, new RunInput { Jump = i == 0 }, new List<Platform> { start });
            minimum = Mathf.Min(minimum, player.Feet);
        }
        return 600 - minimum;
    }

    static Platform Surface(float x, float y) => new Platform {
        X = x, PreviousX = x, Y = y, Width = 120, PreviousWidth = 120, BaseWidth = 120, Life = 100
    };
    static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
}
