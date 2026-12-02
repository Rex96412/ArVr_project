using System;
using UnityEditor;
using UnityEngine;

namespace PixelSurvival
{
    public static class PenguinShooterChecks
    {
        const string SettingsPath = "Assets/Settings/PenguinShooter.asset";

        [MenuItem("Pixel Survival/Check penguin shooter preparation")]
        public static void Run()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Settings")) AssetDatabase.CreateFolder("Assets", "Settings");
            if (AssetDatabase.LoadAssetAtPath<PenguinShooterSettings>(SettingsPath) == null)
            {
                var defaults = ScriptableObject.CreateInstance<PenguinShooterSettings>();
                AssetDatabase.CreateAsset(defaults, SettingsPath);
                AssetDatabase.SaveAssets();
            }
            var s = ScriptableObject.CreateInstance<PenguinShooterSettings>();
            try
            {
                s.randomEdge = false;
                var bounds = new Rect(26, 82, 668, 548);
                var target = new Vector2(360, 350);
                foreach (ScreenEdge edge in Enum.GetValues(typeof(ScreenEdge)))
                {
                    s.edge = edge;
                    var enemy = new PenguinShooter(s, bounds, null);
                    Check(bounds.Contains(enemy.Position), "Spawn must remain inside supplied bounds.");
                    float edgeDistance = edge switch {
                        ScreenEdge.Left => enemy.Position.x - bounds.xMin,
                        ScreenEdge.Right => bounds.xMax - enemy.Position.x,
                        ScreenEdge.Top => enemy.Position.y - bounds.yMin,
                        _ => bounds.yMax - enemy.Position.y
                    };
                    Check(Mathf.Abs(edgeDistance - s.edgeInset) < .001f, "Spawn must use the selected edge.");
                    enemy.Tick(.75f, Vector2.zero);
                    enemy.Tick(.24f, Vector2.zero);
                    Check(enemy.Bullet == null, "Must not fire before one second.");
                    enemy.Tick(.011f, target);
                    Check(enemy.ShotsFired == 1 && enemy.LockedTarget == target, "Must lock the player's position at firing time.");
                    Vector2 velocity = enemy.Bullet.Velocity;
                    Check(Vector2.Distance(velocity, (target - enemy.Position).normalized * s.bulletSpeed) < .001f,
                        "Bullet must aim from the edge toward the player.");
                    enemy.Tick(.1f, new Vector2(100, 100));
                    Check(enemy.Bullet.Velocity == velocity, "Bullet must not home after firing.");
                    enemy.Tick(10, target);
                    Check(enemy.Phase == PenguinShooterPhase.Retired && enemy.ShotsFired == 1 && !enemy.Bullet.Active,
                        "One shot, retirement and bounded bullet lifetime.");
                }
                var coarse = new PenguinShooter(s, bounds, null);
                coarse.Tick(1.25f, target);
                Check(Mathf.Abs(Vector2.Distance(coarse.Position, coarse.Bullet.Position) - s.bulletSpeed * .25f) < .01f,
                    "Large time step must preserve the one-second delay.");
                var overlap = new PenguinShooter(s, bounds, null);
                overlap.Tick(1, overlap.Position);
                Check(Mathf.Abs(overlap.Bullet.Velocity.magnitude - s.bulletSpeed) < .001f, "Coincident aim must be defined.");
                overlap.Bullet.Consume();
                Vector2 stopped = overlap.Bullet.Position;
                overlap.Tick(.1f, target);
                Check(!overlap.Bullet.Active && overlap.Bullet.Position == stopped, "Consumed bullet must remain inactive.");
                Debug.Log("Penguin shooter preparation passed: four edges, one-second delay, fire-time aim, straight shot, retirement, expiry, coarse steps and consumption. No gameplay registration.");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }

        static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
    }
}
