using System;
using UnityEditor;
using UnityEngine;
using PixelSurvival;

public static class CrateSpawnChecks
{
    [MenuItem("Pixel Survival/Check crate replenishment")]
    public static void Run()
    {
        var platforms = new PlatformManager(new System.Random(42));
        var player = new Player(platforms.Starter);
        var items = new ItemSystem();
        var enemies = new EnemyManager(new System.Random(42));
        float time = 0;
        void Step(bool generate = true)
        {
            time += GameTuning.Step;
            if (generate) platforms.Tick(GameTuning.Step, time, new Difficulty(time), EventKind.None, _ => { }, player);
            items.Tick(GameTuning.Step, time, default, player, platforms, enemies, _ => { }, (_, __) => { }, _ => { });
        }
        while (time < 2.99f)
        {
            Step();
            Check(items.Pickup == null, "No box before the empty-field delay expires.");
        }
        // Freeze platform generation while the game clock continues: existing supports are not eligible.
        for (int i = 0; i < 120; i++) Step(false);
        Check(items.Pickup == null, "Wait for a genuinely new platform instead of reusing an old spawn batch.");
        while (items.Pickup == null && time < 20) Step();
        Check(items.Pickup != null && platforms.SpawnedThisTick.Contains(items.Pickup.Support),
            "The replenished box must arrive on a platform generated in that exact tick.");
        CratePickup initial = items.Pickup;
        Check(initial.Offset == 0 && initial.Position.x == initial.Support.X,
            "Box starts at the platform center, including while the platform is outside the frame.");
        for (int i = 0; i < 30; i++)
        {
            Step();
            Check(items.Pickup == initial && items.Projectiles.Count == 0 &&
                Mathf.Abs(initial.Position.x - initial.Support.X) < .001f && initial.Offset == 0,
                "Box follows its sliding support without snapping to the screen edge or duplicating.");
        }
        // Pick up, hold beyond the delay, then throw it beyond the void to start a fresh empty period.
        player.X = initial.Position.x;
        player.Feet = initial.Position.y + 15;
        items.Tick(GameTuning.Step, time, new RunInput { Interact = true }, player, platforms, enemies,
            _ => { }, (_, __) => { }, _ => { });
        Check(player.HasCrate && items.Pickup == null, "Carry the original box.");
        for (int i = 0; i < 480; i++) { Step(); Check(items.Pickup == null, "Holding a box suppresses replenishment."); }
        player.HasCrate = false;
        items.Projectiles.Add(new ThrownCrate { Position = new Vector2(360, 800), Velocity = Vector2.down });
        Step();
        Check(items.Projectiles.Count == 0 && items.Pickup == null, "The last box leaves the playfield.");
        float lostAt = time;
        while (time - lostAt < GameTuning.CrateRespawnDelay - GameTuning.Step)
        {
            Step();
            Check(items.Pickup == null, "Restart the complete delay after the last box disappears.");
        }
        while (items.Pickup == null && time - lostAt < 20) Step();
        Check(items.Pickup != null && platforms.SpawnedThisTick.Contains(items.Pickup.Support),
            "A lost box is replenished only with a subsequent safe platform.");
        PlatformPlacementChecks.Run();
        TestShortcutChecks.Run();
        Debug.Log("Crate replenishment passed: empty delay, fresh spawn batch, sliding attachment, held-box suppression, loss and regeneration; gameplay checks passed.");
    }
    static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
}
