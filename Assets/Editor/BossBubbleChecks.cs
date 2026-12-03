using System;
using System.Collections.Generic;
using PixelSurvival;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class BossBubbleChecks
{
#if UNITY_EDITOR
    [MenuItem("Pixel Survival/Run boss bubble checks")]
#endif
    public static void Run()
    {
        var platforms = new PlatformManager(new System.Random(5));
        var player = new Player(platforms.Starter);
        platforms.Active.Clear();
        var enemy = new EnemyManager(new System.Random(5));
        var items = new ItemSystem();
        var boss = new BossEncounter(6, _ => { }, (_, _) => { }, () => { }, _ => { });
        var left = new Vector2(180, 169);
        var right = new Vector2(550, 169);
        Check(float.IsPositiveInfinity(boss.ShieldContact(left, right, 10)), "No shield is active off stage.");
        boss.CheckScore(GameTuning.BossSpellScore, player);
        for (int i = 0; i < 123; i++) boss.Tick(GameTuning.Step, player, platforms);

        Vector2 center = boss.ShieldCenter;
        float boundary = BossEncounter.ShieldRadius + ItemSystem.CrateRadius;
        Check(float.IsPositiveInfinity(boss.ShieldContact(center + new Vector2(-145, -140),
            center + new Vector2(145, -140), ItemSystem.CrateRadius)), "Crates can pass outside the bubble.");

        var dots = new List<Vector2>();
        player.X = center.x - 220;
        player.Feet = center.y + 23;
        items.Preview(player, center, platforms.Active, enemy, dots, boss);
        Check(dots.Count > 0 && Mathf.Abs(Vector2.Distance(dots[dots.Count - 1], center) - boundary) < 2 &&
            boss.ShieldFlash == 0 && items.Projectiles.Count == 0, "The aim guide stops at the shield without changing its state.");

        int score = 0, hits = 0;
        foreach (float side in new[] { -1f, 1f })
        {
            items.Projectiles.Clear();
            var box = new ThrownCrate {
                Position = center + Vector2.right * (side * (boundary + 3)),
                Velocity = Vector2.right * (side * -810), CanInterrupt = true
            };
            items.Projectiles.Add(box);
            items.Tick(GameTuning.Step, 1, default, player, platforms, enemy, _ => { },
                (_, _) => hits++, points => score += points, boss: boss);
            Check(items.Projectiles.Contains(box) && box.Velocity.x * side > 0 &&
                Vector2.Distance(box.Position, boss.ShieldCenter) > boundary,
                "A crate reflects outwards and remains a physical projectile.");
        }
        Check(hits == 2 && score == 0 && boss.ShowShip && boss.ShieldFlash > 0,
            "Repeated hits flash the shield and give no points.");

        for (int i = 0; i < 1500 && boss.ShowShip; i++) boss.Tick(GameTuning.Step, player, platforms);
        Check(!boss.ShowShip && float.IsPositiveInfinity(boss.ShieldContact(left, right, 10)),
            "The shield leaves with the UFO.");
#if UNITY_EDITOR
        Debug.Log("Pixel Survival: boss bubble checks passed.");
#else
        Console.WriteLine("Pixel Survival: boss bubble checks passed.");
#endif
    }

    static void Check(bool pass, string message)
    {
        if (!pass) throw new InvalidOperationException(message);
    }
}
