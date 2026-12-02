using UnityEngine;
using static PixelSurvival.PixelDraw;

namespace PixelSurvival
{
    public sealed class BossView
    {
        static readonly Color Violet = Hex(0xDA9BFF), Electric = Hex(0xA777FC);
        readonly PixelDraw draw;
        readonly Texture2D shipAtlas, cowAtlas, doroAtlas, dragonLaughAtlas;

        public BossView(PixelDraw draw)
        {
            this.draw = draw;
            shipAtlas = LoadAtlas("BossAtlas");
            cowAtlas = LoadAtlas("CowAtlas");
            doroAtlas = LoadAtlas("DoroAtlas");
            dragonLaughAtlas = LoadAtlas("DragonLaughAtlas");
        }

        static Texture2D LoadAtlas(string resource)
        {
            Texture2D atlas = Resources.Load<Texture2D>(resource);
            if (atlas != null) atlas.filterMode = FilterMode.Point;
            return atlas;
        }

        public void Draw(BossEncounter boss, bool debug)
        {
            if (boss.Stage == BossStage.PlatformSpell)
            {
                draw.Fill(23, 78, 674, 610, Fade(Hex(0x36215E), .21f));
                draw.Outline(new Rect(24, 80, 672, 608), Fade(Electric, .43f), 3);
                if (boss.SpellProgress > 0) Spell(boss);
            }

            if (boss.ShowShip)
            {
                Vector2 p = boss.ShipPosition;
                draw.Frame(shipAtlas, boss.ShipFrame, boss.ShipRow, 5,
                    new Rect(Mathf.Round(p.x) - 84, p.y - 92, 168, 168));
                if (boss.SnapFlash > 0)
                {
                    float spread = 15 + (1 - boss.SnapFlash) * 29;
                    Color spark = Fade(Gold, boss.SnapFlash);
                    draw.Spark(p.x - 33 - spread, p.y - 40 - spread * .37f, 5, spark);
                    draw.Spark(p.x - 10 + spread * .36f, p.y - 47 - spread * .55f, 4, spark);
                }
                if (boss.PoundShake > 0)
                    draw.Spark(p.x - 31, p.y + 18, 6 + (int)(boss.PoundShake * 6), Fade(Gold, boss.PoundShake));
            }

            if (boss.Cow.Visible) DrawPursuer(boss.Cow, false, debug);
            if (boss.Doro.Visible) DrawPursuer(boss.Doro, true, debug);
        }

        public void DrawPlayerLaugh(Player player, float progress)
        {
            float x = Mathf.Round(player.X);
            float y = Mathf.Round(player.Feet);
            var pose = new Rect(x - 31, y - 60, 62, 62);
            if (dragonLaughAtlas == null) draw.Dragon(0, 0, pose, player.Facing < 0);
            else draw.Frame(dragonLaughAtlas, Frame(progress, 6), 0, 1, pose, player.Facing < 0);
        }

        public void Banner(BossEncounter boss)
        {
            string title = boss.Stage switch {
                BossStage.PlatformSpell => boss.SpellLanded ? "SPECIAL PLATFORMS UNLOCKED" : "TIME STOP  /  PLATFORM SPELL",
                BossStage.Summoning => "UFO BOSS  /  SUMMONING",
                BossStage.Retaliation => boss.BeamsUnlocked ? "LASER ROBOTS ACTIVATED" : "UFO BOSS  /  RETALIATION",
                BossStage.Pursuit => boss.Cow.FallingIntoVoid ? "NIU LAI  /  MISSED THE LANDING" : "NIU LAI  /  DODGE THE POUNCE",
                BossStage.DoroPursuit => boss.Doro.FallingIntoVoid ? "DORO  /  MISSED THE LANDING" : "DORO  /  DODGE THE POUNCE",
                _ => null
            };
            if (title == null) return;
            var box = new Rect(166, 91, 388, 37);
            draw.Fill(box, Fade(Ink, .95f));
            draw.Outline(box, Violet);
            draw.Fill(box.x + 1, box.y + 1, 3, box.height - 2, Electric);
            draw.Fill(box.xMax - 4, box.y + 1, 3, box.height - 2, Electric);
            draw.Text(title, box, 14, Violet, true, true, TextAnchor.MiddleCenter);
        }

        void Spell(BossEncounter boss)
        {
            float progress = boss.SpellProgress;
            float after = boss.SpellBurstProgress;
            for (int i = 0; i < boss.Marked.Count; i++)
            {
                Platform p = boss.Marked[i];
                float flick = .63f + .27f * Mathf.Sin(boss.VisitTime * 28 + i);
                float x = Mathf.Max(25, p.Left);
                float right = Mathf.Min(695, p.Right);
                draw.Outline(new Rect(x - 3, p.Y - 4, right - x + 6, 22), Fade(Violet, flick * (1 - after * .8f)), 2);

                Vector2 origin = boss.ShipPosition + new Vector2(49, -12);
                var target = new Vector2(p.X, p.Y);
                for (int j = 0; j < 10; j++)
                {
                    float t = progress - j * .048f;
                    if (t <= 0) break;
                    Vector2 dot = Vector2.Lerp(origin, target, t);
                    dot.x += Mathf.Sin(t * 22 + i) * 18 * (1 - t);
                    int size = j == 0 ? 6 : 3;
                    draw.Fill(Mathf.Round(dot.x), Mathf.Round(dot.y), size, size,
                        Fade(j == 0 ? Pale : Electric, (1 - j / 12f) * (1 - after)));
                }

                if (!boss.SpellLanded) continue;
                float spread = 12 + after * 59;
                for (int j = 0; j < 9; j++)
                {
                    float angle = j * 6.283185f / 9;
                    float fx = Mathf.Round(p.X + Mathf.Cos(angle) * spread);
                    float fy = Mathf.Round(p.Y + Mathf.Sin(angle) * spread * .55f);
                    draw.Spark(fx, fy, 3, Fade(j % 3 == 0 ? Pale : Violet, 1 - after));
                }
            }
        }

        void DrawPursuer(PlatformPursuit pursuer, bool isDoro, bool debug)
        {
            if (pursuer.Motion == PursuitMotion.Warning)
            {
                Vector2 mark = pursuer.Marker;
                float opacity = .55f + Mathf.Sin(pursuer.Age * 27) * .26f;
                var warning = new Rect(Mathf.Clamp(mark.x - 32, 27, 629), mark.y - 4, 64, 5);
                draw.Fill(warning, Fade(pursuer.WarningLocked ? Danger : Violet, opacity));
                draw.Fill(warning.x + 25, warning.y - 6, 14, 4, Gold);
                draw.Text("!", new Rect(warning.x + 18, warning.y - 31, 28, 22), 20, Gold, true, true, TextAnchor.MiddleCenter);
                Vector2 feet = pursuer.Feet;
                for (int i = 1; i < 8; i++)
                {
                    float t = i / 8f;
                    Vector2 dot = Vector2.Lerp(feet, mark, t);
                    dot.y -= 4 * GameTuning.CowAttackArc * t * (1 - t) + 19;
                    draw.Fill(Mathf.Round(dot.x), Mathf.Round(dot.y), 4, 4, Fade(pursuer.WarningLocked ? Danger : Violet, .47f));
                }
            }

            var animation = isDoro ? DoroFrame(pursuer) : pursuer.Motion switch {
                PursuitMotion.Arriving => (0, Frame(pursuer.Progress, 6)),
                PursuitMotion.Ready => (1, (int)(pursuer.Age * 13) % 6),
                PursuitMotion.Following => (3, Frame(pursuer.Progress, 6)),
                PursuitMotion.Warning => (2, Mathf.Min(2, (int)(pursuer.Age * 4))),
                PursuitMotion.Attacking => (3, Frame(pursuer.Progress, 6)),
                PursuitMotion.Miss => (4, Mathf.Min(1, (int)(pursuer.Progress * 2))),
                PursuitMotion.Falling when !pursuer.FallingIntoVoid => (3, 4),
                PursuitMotion.Falling => (4, pursuer.Progress < .24f ? 1 : 2),
                PursuitMotion.Defeat => (4, 3 + Frame(pursuer.Progress, 3)),
                _ => (1, 0)
            };
            float x = Mathf.Round(pursuer.Feet.x);
            float y = Mathf.Round(pursuer.Feet.y);
            float size = isDoro ? 79 : 92;
            if (isDoro && pursuer.Motion == PursuitMotion.Arriving)
                y -= Mathf.Round(Mathf.Max(0, Mathf.Sin(pursuer.Progress * Mathf.PI * 2)) * 15);
            draw.Frame(isDoro ? doroAtlas : cowAtlas, animation.Item2, animation.Item1, isDoro ? 4 : 5,
                new Rect(x - size / 2, y - size + 4, size, size), pursuer.Facing < 0);
            if (debug)
                draw.Outline(pursuer.Body, pursuer.Motion == PursuitMotion.Attacking ? Danger : Violet, 2);
        }

        static (int, int) DoroFrame(PlatformPursuit pursuer) => pursuer.Motion switch {
            PursuitMotion.Arriving => (0, Frame(pursuer.Progress, 6)),
            PursuitMotion.Ready => (0, 5),
            PursuitMotion.Warning when !pursuer.WarningLocked => (1, (int)(pursuer.Age * 18) % 6),
            PursuitMotion.Warning => (2, 0),
            PursuitMotion.Following or PursuitMotion.Attacking => (2, Frame(pursuer.Progress, 6)),
            PursuitMotion.Miss => (3, Mathf.Min(1, (int)(pursuer.Progress * 2))),
            PursuitMotion.Falling when !pursuer.FallingIntoVoid => (2, 4),
            PursuitMotion.Falling => (3, pursuer.Progress < .24f ? 1 : 2),
            PursuitMotion.Defeat => (3, 3 + Frame(pursuer.Progress, 3)),
            _ => (0, 5)
        };

        static int Frame(float progress, int count) => Mathf.Min(count - 1, (int)(progress * count));
    }
}
