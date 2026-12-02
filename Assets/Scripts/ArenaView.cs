using System.Collections.Generic;
using UnityEngine;
using static PixelSurvival.PixelDraw;

namespace PixelSurvival
{
    public sealed class ArenaView
    {
        readonly PixelDraw draw;
        readonly PenguinPoses penguinPoses;
        public BossView Boss { get; }
        public ArenaView(PixelDraw draw)
        {
            this.draw = draw;
            penguinPoses = new PenguinPoses(Resources.Load<Texture2D>("PenguinAtlas"));
            Boss = new BossView(draw);
        }

        public void DrawCrateAim(List<Vector2> dots, Vector2? landing, float clock)
        {
            foreach (var dot in dots)
                draw.Fill(Mathf.Round(dot.x) - 1, Mathf.Round(dot.y) - 1, 3, 3, Fade(Pale, .65f));

            if (!landing.HasValue) return;
            Vector2 center = landing.Value;
            Color red = Hex(0xFF564D);
            draw.Fill(Mathf.Round(center.x) - 2, Mathf.Round(center.y) - 2, 5, 5, Fade(red, .8f));
            float pulse = Mathf.Repeat(clock * 1.6f, 1f);
            DrawCrateRing(center, 8, Fade(red, .7f));
            DrawCrateRing(center, Mathf.Lerp(8, 24, pulse), Fade(red, Mathf.Lerp(.85f, .25f, pulse)));
        }

        void DrawCrateRing(Vector2 center, float radius, Color color)
        {
            for (int i = 0; i < 40; i++)
            {
                float angle = i * (2 * Mathf.PI / 40);
                float x = Mathf.Round(center.x + Mathf.Cos(angle) * radius);
                float y = Mathf.Round(center.y + Mathf.Sin(angle) * radius);
                draw.Fill(x - 1, y - 1, 3, 3, color);
            }
        }

        public void Render(RunWorld world, bool debug, float idle)
        {
            if (!draw.Painting) return;
            GUI.DrawTexture(new Rect(0, 0, 720, 720), draw.Landscape);
            if (world != null) PenguinBodies(world, debug);
            Walls();
            if (world != null)
            {
                foreach (var platform in world.Platforms.Active)
                    if (!platform.Gone) Platform(platform, world.Time, debug);
                if (world.Items.Pickup != null)
                {
                    Vector2 at = world.Items.Pickup.Position;
                    Rect crateClip = PenguinEnemyManager.SpawnBounds;
                    GUI.BeginGroup(crateClip);
                    Vector2 visibleAt = at - crateClip.position;
                    draw.Crate(visibleAt);
                    float near = Vector2.Distance(new Vector2(world.Player.X, world.Player.Feet - 15), at);
                    if (near < 63 && !world.Player.HasCrate)
                    {
                        draw.Fill(visibleAt.x - 12, visibleAt.y - 41, 24, 19, Ink);
                        draw.Outline(new Rect(visibleAt.x - 12, visibleAt.y - 41, 24, 19), Gold);
                        draw.Text("E", new Rect(visibleAt.x - 12, visibleAt.y - 41, 24, 19), 12, Gold, true, true, TextAnchor.MiddleCenter);
                    }
                    GUI.EndGroup();
                }
                foreach (var cube in world.Items.Projectiles)
                {
                    draw.Crate(cube.Position, cube.Angle);
                    if (debug)
                    {
                        float r = ItemSystem.CrateRadius;
                        draw.Outline(new Rect(cube.Position.x - r, cube.Position.y - r, r * 2, r * 2), Gold);
                    }
                }
                Enemy(world.Enemies.Active, debug);
                PenguinBullets(world, debug);
                Boss.Draw(world.Boss, debug);
                if (world.Boss.PlayerLaughing)
                {
                    Boss.DrawPlayerLaugh(world.Player, world.Boss.PlayerLaughProgress);
                    if (world.Player.HasCrate)
                        draw.Crate(ItemSystem.HandPosition(world.Player, world.Player.Facing));
                    if (debug) draw.Outline(world.Player.Bounds, Gold, 2);
                }
                else DrawPlayer(world.Player, debug);
                foreach (var particle in world.Particles)
                {
                    Color c = particle.Palette switch { 1 => Danger, 2 => Mint, 3 => Pink, 4 => Hex(0xDA9BFF), _ => Gold };
                    draw.Fill(Mathf.Round(particle.Position.x), Mathf.Round(particle.Position.y), particle.Size, particle.Size,
                        Fade(c, particle.Life / particle.Maximum));
                }
                if (world.DamageFlash > 0)
                    draw.Outline(new Rect(24, 81, 672, 609), Fade(Danger, world.DamageFlash * 1.65f), 5);
            }
            else
            {
                PreviewPlatform(69 + Mathf.Sin(idle * .45f) * 20, 222, 130, PlatformKind.Normal, 1);
                PreviewPlatform(524 + Mathf.Sin(idle * .50f) * 25, 433, 110, PlatformKind.Normal, -1);
                PreviewPlatform(117 - Mathf.Sin(idle * .37f) * 22, 574, 126, PlatformKind.Normal, 1);
            }
        }

        void Walls()
        {
            draw.Fill(0, 0, GameTuning.FrameLeft, 720, Hex(0x181021));
            draw.Fill(GameTuning.FrameRight, 0, 720 - GameTuning.FrameRight, 720, Hex(0x181021));
            draw.Fill(GameTuning.FrameLeft - 2, 0, 2, 711, Hex(0x583855));
            draw.Fill(GameTuning.FrameRight, 0, 2, 711, Hex(0x583855));
            for (int y = 94; y <= 655; y += 32)
            {
                int shift = y / 32 % 2 * 6;
                draw.Fill(4, y, 14, 2, Hex(0x32223B));
                draw.Fill(5 + shift, y + 2, 2, 8, Hex(0x2D1F35));
                draw.Fill(702, y, 14, 2, Hex(0x32223B));
                draw.Fill(713 - shift, y + 2, 2, 8, Hex(0x2D1F35));
            }
            draw.Fill(0, 689, 720, 31, Fade(Ink, .70f));
            draw.Fill(0, 688, 720, 2, Hex(0x59304A));
            for (int x = 29; x < 692; x += 24)
                draw.Fill(x, 695, 11, 2, Hex(0x442641));
            draw.Text("▼  VOID", new Rect(0, 696, 720, 21), 11, Hex(0xB57188), true, true, TextAnchor.MiddleCenter);
        }

        void PreviewPlatform(float x, float y, float width, PlatformKind kind, int direction) =>
            Platform(new Platform { X = x, Y = y, Width = width, Kind = kind, Direction = direction, Life = 10 }, 0, false);

        void Platform(Platform p, float clock, bool debug)
        {
            Color top = p.Kind switch {
                PlatformKind.Relay => Mint, PlatformKind.Spikes => Danger, PlatformKind.Swift => Hex(0x7BD0FF),
                PlatformKind.Shrink => Hex(0xF6A4F3), PlatformKind.Grow => Hex(0xA8EB83), PlatformKind.Crumble => Hex(0xEEA671),
                PlatformKind.Bounce => Gold, PlatformKind.Fake => Hex(0xEBA2FF), _ => Hex(0x81CBB7)
            };
            float y = Mathf.Round(p.Y);
            float shake = p.Crumbling && Mathf.Floor(clock * 36) % 2 == 0 ? 2 : 0;
            float left = Mathf.Round(Mathf.Max(23, p.Left)), right = Mathf.Round(Mathf.Min(697, p.Right));
            float w = right - left;
            if (w <= 0) return;
            bool warning = p.IsAboutToDisappear;
            bool brightWarning = warning && Mathf.FloorToInt(clock * 12) % 2 == 0;
            if (p.Visited) top = Color.Lerp(top, Panel, .53f);
            if (brightWarning) top = Hex(0xFFB761);
            Color bodyTint = p.SpellTint switch {
                1 => Hex(0xD78BFF), 2 => Hex(0xFFAE77), 3 => Hex(0x84B2FF), _ => top
            };
            if (p.SpellTint != 0 && p.Visited) bodyTint = Color.Lerp(bodyTint, Panel, .55f);
            if (brightWarning) bodyTint = top;
            bool fake = p.Kind == PlatformKind.Fake;
            draw.Fill(left, y + 3, w, 15 + shake, fake ? Fade(Hex(0x28162F), .55f) : Hex(0x130C20));
            if (fake) DrawFakePlatform(left, right, y, top);
            else
            {
                draw.Fill(left + 2, y + 3 + shake, w - 4, 10,
                    Color.Lerp(Panel, bodyTint, brightWarning ? .78f : p.SpellTint == 0 ? .25f : .63f));
                draw.Fill(left + 1, y, w - 2, brightWarning ? 4 : 3, top);
                for (float x = left + 8; x < right - 5; x += 15)
                {
                    draw.Fill(x, y + 6, 6, 2, Fade(top, .53f));
                    draw.Fill(x + 4, y + 8, 2, 2, Fade(top, .36f));
                }
            }

            if (p.Kind == PlatformKind.Spikes)
            {
                for (float x = left + 4; x < right - 8; x += 12)
                {
                    draw.Fill(x, y - 3, 9, 3, Danger);
                    draw.Fill(x + 2, y - 6, 5, 3, Danger);
                    draw.Fill(x + 4, y - 9, 2, 3, Pink);
                }
            }
            if (p.Kind == PlatformKind.Bounce)
            {
                for (float x = left + 15; x < right - 9; x += 21)
                {
                    draw.Fill(x, y - 3, 8, 3, Gold);
                    draw.Fill(x + 2, y - 6, 4, 3, Gold);
                }
            }
            if (p.Kind == PlatformKind.Crumble)
                for (float x = left + 11; x < right - 5; x += p.Crumbling ? 14 : 28)
                {
                    draw.Fill(x, y, 2, 6, Ink); draw.Fill(x - 2, y + 5 + shake, 2, 4, Ink);
                }
            if (p.Kind == PlatformKind.Swift && w > 36)
                draw.Text(p.Direction > 0 ? ">>>" : "<<<", new Rect(left, y - 16, w, 17), 12, top, true, true, TextAnchor.MiddleCenter);
            if (p.Kind == PlatformKind.Relay && w > 38)
            {
                draw.Fill(left + 3, y + 3, 4, 8, top);
                draw.Fill(right - 7, y + 3, 4, 8, top);
                if (p.SpellTint != 0) draw.Fill(left + 11, y + 11, w - 22, 2, bodyTint);
                float life = Mathf.Clamp01(p.Remaining / GameTuning.RelayLifetime);
                if (warning) draw.Fill(left + 7, y + 14, Mathf.Max(0, (w - 14) * life * 3), 2, top);
            }
            if (debug)
            {
                draw.Outline(new Rect(left, p.Y, w, 14), Pale);
                string origin = p.Origin == PlatformOrigin.PlayerNearby ? " NEAR" : "";
                draw.Text($"{p.Kind}{origin} {p.Direction * p.Speed:0}", new Rect(left, y - 17, 180, 15), 11, Pale);
            }
        }

        void DrawFakePlatform(float left, float right, float y, Color color)
        {
            for (float x = left + 1; x < right; x += 12)
                draw.Fill(x, y, Mathf.Min(7, right - x), 3, color);
            for (float x = left + 6; x < right - 7; x += 20)
            {
                draw.Fill(x, y + 5, 2, 7, Fade(color, .66f));
                draw.Fill(x + 2, y + 7, 2, 3, Fade(color, .76f));
                draw.Fill(x + 4, y + 5, 2, 7, Fade(color, .66f));
            }
            if (right - left < 42) return;
            float mid = Mathf.Round((left + right) * .5f);
            draw.Fill(mid - 7, y + 4, 14, 12, Ink);
            for (int i = -3; i <= 3; i++)
            {
                draw.Fill(mid + i, y + 9 + i, 2, 2, color);
                draw.Fill(mid - i, y + 9 + i, 2, 2, color);
            }
        }

        void DrawPlayer(Player p, bool debug)
        {
            bool blink = p.Invulnerability > 0 && Mathf.FloorToInt(p.Invulnerability * 15) % 2 == 0;
            if (!blink)
            {
                int col, row;
                if (p.HasCrate && p.PickupClock > 0)
                {
                    row = 3;
                    col = Mathf.Clamp(2 + Mathf.FloorToInt((.30f - p.PickupClock) * 14), 2, 5);
                }
                else if (p.HasCrate)
                {
                    row = 4;
                    col = p.Ground == null || Mathf.Abs(p.Vx) < 22 ? 0 : (int)(p.AnimationClock * 12) % 6;
                }
                else if (p.Ground == null)
                {
                    row = 2;
                    col = p.Vy < -310 ? 1 : p.Vy < -100 ? 2 : p.Vy < 155 ? 3 : 4;
                }
                else
                {
                    row = Mathf.Abs(p.Vx) > 22 ? 1 : 0;
                    col = (int)(p.AnimationClock * (row == 1 ? 13 : 5)) % 6;
                }
                float x = Mathf.Round(p.X), foot = Mathf.Round(p.Feet);
                draw.Dragon(col, row, new Rect(x - 31, foot - 59, 62, 62), p.Facing < 0);
            }
            if (debug) draw.Outline(p.Bounds, Gold, 2);
        }

        public void Dispose() => penguinPoses.Dispose();

        void PenguinBodies(RunWorld world, bool debug)
        {
            Rect clip = PenguinEnemyManager.SpawnBounds;
            // Crop in unrotated arena coordinates. Poses are already quarter-turned in memory.
            GUI.BeginGroup(new Rect(0, clip.y, GameTuning.ArenaSize, clip.height));
            foreach (PenguinShooter enemy in world.Penguins.Active)
            {
                if (enemy.Phase == PenguinShooterPhase.Retired) continue;
                ScreenEdge edge = enemy.Edge;
                if (enemy.Phase == PenguinShooterPhase.Falling)
                    edge = (ScreenEdge)(((int)edge + (int)(enemy.FallTime * 8)) % 4);
                Vector2 mouth = enemy.Position - new Vector2(0, clip.y);
                Rect pose = PenguinPoseGeometry.PoseRect(mouth, edge);
                Texture2D texture = penguinPoses.Get(edge, enemy.AnimationFrame);
                if (texture != null) GUI.DrawTexture(pose, texture);
                if (debug)
                {
                    draw.Outline(pose, Mint);
                    draw.Fill(mouth.x - 2, mouth.y - 2, 4, 4, Gold);
                }
                if (!enemy.Aiming) continue;
                Vector2 warning = mouth + enemy.Inward * 32;
                draw.Fill(warning.x - 19, warning.y + 7, 38, 4, Ink);
                draw.Fill(warning.x - 18, warning.y + 8, 36 * enemy.WarningProgress, 2, Danger);
                draw.Text("!", new Rect(warning.x - 10, warning.y - 12, 20, 18),
                    15, Danger, true, true, TextAnchor.MiddleCenter);
            }
            GUI.EndGroup();
        }

        void PenguinBullets(RunWorld world, bool debug)
        {
            foreach (PenguinShooter enemy in world.Penguins.Active)
            {
                PenguinBullet bullet = enemy.Bullet;
                if (bullet == null || !bullet.Active) continue;
                Vector2 at = bullet.Position;
                float radius = bullet.Radius;
                Vector2 trail = at - bullet.Velocity.normalized * (radius + 6);
                draw.Fill(Mathf.Round(trail.x) - 2, Mathf.Round(trail.y) - 2, 4, 4, Fade(Danger, .55f));
                var body = new Rect(Mathf.Round(at.x) - radius, Mathf.Round(at.y) - radius, radius * 2, radius * 2);
                draw.Fill(body, Danger);
                draw.Fill(body.x + 2, body.y + 2, Mathf.Max(1, body.width - 4), Mathf.Max(1, body.height - 4), Gold);
                if (debug) draw.Outline(body, Pale);
            }
        }

        void Enemy(BeamEnemy enemy, bool debug)
        {
            if (enemy == null) return;
            float y = Mathf.Round(enemy.DisplayY), x = Mathf.Round(enemy.Position);
            if (enemy.Phase == BeamPhase.Charge)
            {
                float progress = 1 - enemy.Timer / enemy.ChargeTime;
                draw.Fill(enemy.Laser, Fade(Danger, .08f + progress * .20f));
                for (int line = 29; line < 690; line += 17)
                {
                    draw.Fill(line, y - 8, 8, 2, Fade(Danger, .62f + progress * .3f));
                    draw.Fill(line, y + 6, 8, 2, Fade(Danger, .62f + progress * .3f));
                }
                draw.Text("!", new Rect(339, y - 45, 42, 32), 25, Danger, true, true, TextAnchor.MiddleCenter);
            }
            if (enemy.Phase == BeamPhase.Fire)
            {
                draw.Fill(23, y - 17, 674, 34, Fade(Danger, .22f));
                draw.Fill(enemy.Laser, Danger);
                draw.Fill(26, y - 4, 668, 8, Hex(0xFFE1D6));
                draw.Fill(26, y - 1, 668, 2, Pale);
            }
            draw.Fill(x - 21, y - 13, 42, 26, Ink);
            draw.Fill(x - 15, y - 20, 30, 40, Ink);
            draw.Fill(x - 18, y - 11, 36, 22, Hex(0x6F3A64));
            draw.Fill(x - 13, y - 17, 26, 34, Hex(0x9E5582));
            draw.Fill(x - 10, y - 10, 20, 20, Hex(0x382344));
            Color core = enemy.Phase switch {
                BeamPhase.Fire => Pale,
                BeamPhase.Recovery => Gold,
                _ => Danger
            };
            draw.Fill(x - 6, y - 6, 12, 12, core);
            draw.Fill(x - 3, y - 3, 6, 6, Pale);
            if (debug) draw.Outline(enemy.Body, Danger);
        }
    }
}
