using System;
using UnityEditor;
using UnityEngine;

namespace PixelSurvival
{
    public static class PenguinShooterChecks
    {
        const string SettingsPath = "Assets/Resources/PenguinShooterSettings.asset";

        [MenuItem("Pixel Survival/Check penguin shooter")]
        public static void Run()
        {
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
                s.randomEdgePosition = false;
                s.enterSeconds = s.exitSeconds = 0;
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
                IntegrationChecks(s);
                MotionAndCrates(s);
                GameplayChecks.Run();
                Debug.Log("Penguin shooter passed: mouth alignment, half-body reveal, smooth entry/exit, crate knockdown, four edges, delay, score queue and existing gameplay checks.");
            }
            finally { UnityEngine.Object.DestroyImmediate(s); }
        }

        static void IntegrationChecks(PenguinShooterSettings s)
        {
            s.edge = ScreenEdge.Left;
            var player = new Player(new Platform { X = 360, Y = 350 });
            Action<SoundCue> silent = _ => { };
            Action<int> damage = amount => player.Damage(amount);
            var manager = new PenguinEnemyManager(42, s);
            void Tick(float dt, int score) => manager.Tick(dt, score, player, player.Bounds.center, damage, silent);
            Tick(0, 99);
            Check(manager.Spawned == 0, "No penguin below 100 points.");
            Tick(0, 100);
            Check(manager.Spawned == 1 && manager.NextScore == 150, "First penguin exactly at 100.");
            Tick(.9f, 100);
            Check(manager.Active[0].Bullet == null, "A real spawn must wait a full second.");
            Tick(.11f, 100);
            Check(manager.Active[0].Bullet != null, "Spawned penguin must fire after one second.");
            Tick(6, 149);
            Check(manager.Spawned == 1 && manager.Active.Count == 0 && player.Health == 2,
                "Swept bullet hits once and cleans up; unchanged score cannot respawn.");
            Tick(0, 150);
            Check(manager.Spawned == 2 && manager.NextScore == 200, "Next penguin at 150.");
            Tick(0, 250);
            Check(manager.Spawned == 2, "A score jump must queue instead of stacking enemies.");
            Tick(6, 250);
            Tick(6, 250);
            Check(manager.Spawned == 4 && manager.NextScore == 300, "200 and 250 milestones must each spawn once.");
            Tick(6, 250);
            Check(manager.Spawned == 4, "No repeating spawn at the same milestone.");

            player.Health = 3;
            player.Invulnerability = 10;
            var invulnerable = new PenguinEnemyManager(7, s);
            invulnerable.Tick(0, 100, player, player.Bounds.center, damage, silent);
            invulnerable.Tick(3, 100, player, player.Bounds.center, damage, silent);
            Check(player.Health == 3 && invulnerable.Active.Count == 0,
                "Invulnerability prevents damage while consuming the colliding bullet.");
            var fresh = new PenguinEnemyManager(42, s);
            Check(fresh.NextScore == 100 && fresh.Spawned == 0 && fresh.Active.Count == 0,
                "Restart clears enemies, bullets and milestone progress.");
            s.damage = 2;
            player.Invulnerability = 0;
            var strong = new PenguinEnemyManager(7, s);
            strong.Tick(0, 100, player, player.Bounds.center, damage, silent);
            strong.Tick(3, 100, player, player.Bounds.center, damage, silent);
            Check(player.Health == 1, "Configured bullet damage is applied in one invulnerability-aware hit.");
            s.damage = 1;

            var world = new RunWorld(42, silent, s);
            // Real scoring path: unique ordinary platform landings award five points each.
            var scoreLanding = typeof(RunWorld).GetMethod("ScoreLanding", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic);
            for (int i = 0; i < 20; i++)
                scoreLanding.Invoke(world, new object[] { new Platform { Kind = PlatformKind.Normal } });
            Check(world.Score == 100, "Fixture uses actual landing scoring.");
            for (int i = 0; i < 1800 && world.Penguins.Spawned == 0; i++)
            {
                world.Player.Invulnerability = 1;
                world.Player.Feet = world.Platforms.Starter.Y;
                world.Player.X = world.Platforms.Starter.X;
                world.Player.Ground = world.Platforms.Starter;
                world.Tick(GameTuning.Step, default);
            }
            Check(world.Penguins.Spawned == 1, "RunWorld schedules penguins after score-triggered boss freeze.");
            bool checkedFreeze = false;
            for (int i = 0; i < 1800 && !checkedFreeze; i++)
            {
                world.Player.Invulnerability = 1;
                if (world.Boss.FreezesWorld)
                {
                    int spawned = world.Penguins.Spawned;
                    float time = world.Time;
                    world.Tick(GameTuning.Step, default);
                    Check(world.Penguins.Spawned == spawned && world.Time == time,
                        "Boss hit-stop freezes the world and penguin schedule together.");
                    checkedFreeze = true;
                }
                else
                {
                    world.Player.Feet = world.Platforms.Starter.Y;
                    world.Player.X = world.Platforms.Starter.X;
                    world.Player.Ground = world.Platforms.Starter;
                    world.Tick(GameTuning.Step, default);
                }
            }
            Check(checkedFreeze, "Exercise the actual boss hit-stop.");
            Check(new RunWorld(42, silent, s).Penguins.Spawned == 0, "New game starts with no penguin.");
        }

        static void MotionAndCrates(PenguinShooterSettings s)
        {
            s.enterSeconds = s.exitSeconds = .45f;
            var target = new Vector2(360, 350);
            Texture2D atlas = Resources.Load<Texture2D>("PenguinAtlas");
            Check(atlas != null && atlas.isReadable, "Pose cache requires the readable source atlas.");
            var poses = new PenguinPoses(atlas);
            try
            {
                foreach (ScreenEdge edge in Enum.GetValues(typeof(ScreenEdge)))
                {
                    s.edge = edge;
                    var enemy = new PenguinShooter(s, PenguinEnemyManager.SpawnBounds, null);
                    Vector2 hidden = enemy.Position;
                    Check(!enemy.CanBeHit && enemy.Reveal == 0, "A hidden penguin cannot be hit.");
                    enemy.Tick(.225f, target);
                    Check(Mathf.Abs(enemy.Reveal - .5f) < .001f &&
                        Vector2.Distance(enemy.Position, hidden) > 0, "Smooth entry reaches its midpoint.");
                    enemy.Tick(.225f, target);
                    Check(Vector2.Distance(enemy.Position, enemy.PeekPosition) < .001f, "Entry reaches the shared mouth position.");
                    Rect pose = PenguinPoseGeometry.PoseRect(enemy.Position, edge);
                    Rect exposed = PenguinPoseGeometry.VisibleBody(enemy);
                    float fraction = exposed.width * exposed.height / (pose.width * pose.height);
                    Check(fraction > .45f && fraction < .6f, "Only approximately half the character may be inside the frame.");
                    Texture2D texture = poses.Get(edge, 8);
                    Check(texture.width == pose.width && texture.height == pose.height,
                        "Rendered quarter-turn pose dimensions must match geometry.");
                    Vector2 renderedMouth = pose.position + PenguinPoseGeometry.RotatePoint(PenguinPoseGeometry.Mouth, edge);
                    Check(Vector2.Distance(renderedMouth, enemy.Position) < .001f,
                        "All four rendered mouth positions must use simulation coordinates without GUI rotation offsets.");
                    enemy.Tick(.99f, target);
                    Check(enemy.Bullet == null, "Wait one second AFTER sliding out.");
                    enemy.Tick(.011f, target);
                    Check(enemy.Bullet != null && Vector2.Distance(enemy.Bullet.PreviousPosition, renderedMouth) < .001f,
                        "Projectile must originate at the visible mouth, including left-side spawns.");
                    enemy.Tick(s.retreatDelay + .225f, target);
                    Check(enemy.Phase == PenguinShooterPhase.Retreating && enemy.Reveal > 0 && enemy.Reveal < 1,
                        "After firing, slide back rather than instantly disappear.");
                    enemy.Tick(.3f, target);
                    Check(enemy.Phase == PenguinShooterPhase.Retired && enemy.ShotsFired == 1,
                        "Retreat completes without additional shots.");
                }
            }
            finally { poses.Dispose(); }

            s.edge = ScreenEdge.Left;
            var manager = new PenguinEnemyManager(42, s);
            var platforms = new PlatformManager(new System.Random(42));
            var player = new Player(platforms.Starter);
            Action<SoundCue> silent = _ => { };
            manager.Tick(0, 100, player, player.Bounds.center, _ => { }, silent);
            PenguinShooter penguin = manager.Active[0];
            Check(float.IsPositiveInfinity(manager.CrateContact(Vector2.zero, new Vector2(720, 720), 10, out _)),
                "Hidden body must not collide with a thrown crate.");
            manager.Tick(.6f, 100, player, player.Bounds.center, _ => { }, silent);
            platforms.Active.Clear();
            var items = new ItemSystem();
            var box = new ThrownCrate {
                Position = new Vector2(150, penguin.Position.y),
                Velocity = new Vector2(-1000, -GameTuning.CrateGravity * .2f), CanInterrupt = true
            };
            items.Projectiles.Add(box);
            items.Tick(.2f, 0, default, player, platforms, new EnemyManager(new System.Random(42)),
                silent, (_, __) => { }, _ => { }, manager);
            Check(penguin.Phase == PenguinShooterPhase.Falling && penguin.ShotsFired == 0 &&
                !box.CanInterrupt && box.Velocity.x > 0, "Actual crate sweep knocks down the penguin and rebounds the crate.");
            Check(!penguin.KnockDown(), "A falling enemy cannot be hit twice.");
            float startY = penguin.Position.y;
            manager.Tick(.8f, 100, player, player.Bounds.center, _ => { }, silent);
            Check(penguin.Position.y > startY && penguin.ShotsFired == 0 && penguin.Bullet == null,
                "A knocked-down penguin falls under gravity and never fires its queued shot.");
            manager.Tick(3, 100, player, player.Bounds.center, _ => { }, silent);
            Check(manager.Active.Count == 0 && penguin.Phase == PenguinShooterPhase.Retired,
                "Remove the defeated penguin after it falls below the screen.");
        }

        static void Check(bool pass, string message) { if (!pass) throw new Exception(message); }
    }
}
