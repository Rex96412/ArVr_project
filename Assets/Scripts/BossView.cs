using UnityEngine;
using static PixelSurvival.PixelDraw;

namespace PixelSurvival
{
    public sealed class BossView
    {
        static readonly Color Violet = Hex(0xDA9BFF), Electric = Hex(0xA777FC);
        readonly PixelDraw draw;
        readonly Texture2D shipAtlas, cowAtlas, doroAtlas, doroHoverAtlas, dragonLaughAtlas, shieldAtlas, patrickAtlas, stunStarsAtlas;

        public BossView(PixelDraw draw)
        {
            this.draw = draw;
            shipAtlas = LoadAtlas("BossAtlas");
            cowAtlas = LoadAtlas("CowAtlas");
            doroAtlas = LoadAtlas("DoroAtlas");
            doroHoverAtlas = LoadAtlas("DoroHoverAtlas");
            dragonLaughAtlas = LoadAtlas("DragonLaughAtlas");
            shieldAtlas = LoadAtlas("BossBubbleAtlas");
            patrickAtlas = LoadAtlas("PatrickAtlas");
            stunStarsAtlas = LoadAtlas("StunStarsAtlas");
        }

        static Texture2D LoadAtlas(string resource)
        {
            Texture2D atlas = Resources.Load<Texture2D>(resource);
            if (atlas != null) atlas.filterMode = FilterMode.Point;
            return atlas;
        }

        public void Draw(BossEncounter boss, bool debug)
        {
            if (boss.Stage == BossStage.PlatformSpell && boss.FreezesWorld)
            {
                draw.Fill(23, 78, 674, 610, Fade(Hex(0x36215E), .21f));
                draw.Outline(new Rect(24, 80, 672, 608), Fade(Electric, .43f), 3);
            }
            if (boss.ShowingSpell) Spell(boss);

            if (boss.ShowShip)
            {
                Vector2 p = boss.ShipPosition;
                draw.Frame(shipAtlas, boss.ShipFrame, boss.ShipRow, 5,
                    new Rect(Mathf.Round(p.x) - 84, p.y - 92, 168, 168));
                DrawShield(boss, debug);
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

            if (boss.Cow.Visible)
            {
                DrawCow(boss.Cow, debug);
                DrawStunStars(boss.Cow.Feet - new Vector2(0, 59), boss.Cow.StunRemaining);
            }
            if (boss.Doro.Visible)
            {
                DrawDoro(boss.Doro, debug);
                DrawStunStars(new Vector2(boss.Doro.Feet.x, boss.Doro.Body.yMin - 12), boss.Doro.StunRemaining);
            }
            if (boss.Patrick.Visible)
            {
                DrawPatrick(boss.Patrick, debug);
                DrawStunStars(boss.Patrick.Center - new Vector2(0, 54), boss.Patrick.StunRemaining);
            }
        }

        void DrawStunStars(Vector2 center, float remaining)
        {
            if (remaining <= 0) return;
            int frame = (int)((GameTuning.MiniBossStunSeconds - remaining) * 10) % 4;
            const float width = 57, height = width * 66 / 108;
            var bounds = new Rect(Mathf.Round(center.x) - width / 2, Mathf.Round(center.y) - height / 2, width, height);
            draw.Frame(stunStarsAtlas, frame, 0, 1, bounds, columns: 4);
        }

        void DrawShield(BossEncounter boss, bool debug)
        {
            Vector2 center = boss.ShieldCenter;
            // The six steady frames have a 60-pixel radius inside each 140-pixel cell.
            const float visualHalf = BossEncounter.ShieldRadius * (70f / 60f);
            var bounds = new Rect(Mathf.Round(center.x) - visualHalf, Mathf.Round(center.y) - visualHalf,
                2 * visualHalf, 2 * visualHalf);
            Color old = GUI.color;
            bool opening = boss.VisitTime < .3f;
            float flash = Mathf.Clamp01(boss.ShieldFlash / .24f);
            GUI.color = Fade(Color.white, opening ? .42f : Mathf.Lerp(.77f, 1, flash));
            draw.Frame(shieldAtlas, (int)(boss.VisitTime * 7) % 6, 1, 2, bounds);
            if (opening)
            {
                GUI.color = Fade(Color.white, 1);
                draw.Frame(shieldAtlas, Mathf.Min(5, (int)(boss.VisitTime * 20)), 0, 2, bounds);
            }
            GUI.color = old;
            if (debug)
            {
                for (int i = 0; i < 40; i++)
                {
                    float t = i * 2 * Mathf.PI / 40;
                    Vector2 p = center + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * BossEncounter.ShieldRadius;
                    draw.Fill(Mathf.Round(p.x), Mathf.Round(p.y), 2, 2, Mint);
                }
            }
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
            if (boss.Patrick.Visible)
            {
                DrawPatrickHealth(boss.Patrick);
                return;
            }
            string title = boss.Stage switch {
                BossStage.PlatformSpell when boss.ShipRow == 2 => "UFO BOSS  /  DEPARTING",
                BossStage.PlatformSpell when boss.ShowingSpell => $"PLATFORM SPELL  {Mathf.Clamp(boss.SpellsCompleted + (boss.SpellLanded ? 0 : 1), 1, boss.SpellCount)}/{boss.SpellCount}",
                BossStage.PlatformSpell => "UFO BOSS  /  PLATFORM SPELLS",
                BossStage.Summoning or BossStage.PatrickSummoning or BossStage.PatrickFight => "UFO BOSS  /  SUMMONING",
                BossStage.Retaliation => boss.BeamsUnlocked ? "LASER ROBOTS ACTIVATED" : "UFO BOSS  /  RETALIATION",
                BossStage.Pursuit => boss.Cow.FallingIntoVoid ? "NIU LAI  /  MISSED THE LANDING" : "NIU LAI  /  DODGE THE POUNCE",
                BossStage.DoroPursuit => boss.Doro.Motion is DoroMotion.Docking or DoroMotion.Cracking or DoroMotion.Falling or DoroMotion.Defeat
                    ? "DORO  /  PLATFORM FAILING" : "DORO  /  DODGE THE DASH",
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

        void DrawPatrickHealth(PatrickBoss patrick)
        {
            var panel = new Rect(235, 91, 250, 39);
            draw.Fill(panel, Fade(Ink, .95f));
            draw.Outline(panel, Pink);
            draw.Text("PATRICK", new Rect(245, 92, 91, 36), 14, Pale, true, true, TextAnchor.MiddleCenter);
            for (int i = 0; i < PatrickBoss.MaxHealth; i++)
            {
                var bar = new Rect(342 + 45 * i, 103, 39, 15);
                bool full = i < patrick.Health;
                draw.Fill(bar, full ? Pink : Hex(0x362539));
                draw.Outline(bar, full ? Pale : Hex(0x734D68));
                if (full) draw.Fill(bar.x + 3, bar.y + 3, bar.width - 6, 2, Fade(Pale, .72f));
            }
        }

        void DrawPatrick(PatrickBoss patrick, bool debug)
        {
            bool hurt = patrick.Hurt > 0;
            var pose = patrick.Motion switch {
                PatrickMotion.Stunned => (3, hurt ? 1 : 2),
                PatrickMotion.Walking => (1, (int)(patrick.Age * 11) % 4),
                PatrickMotion.Jumping => (0, 0),
                PatrickMotion.Spinning => (2, (int)(patrick.Age * 17) % 4),
                _ => (5, Frame(patrick.Age / PatrickBoss.DefeatSeconds, 4))
            };
            const float size = 112;
            Vector2 center = patrick.Center;
            if (patrick.Motion is PatrickMotion.Walking or PatrickMotion.Jumping or PatrickMotion.Stunned)
                center.y += PatrickBoss.StandHeight - size * (103f / 116 - .5f);
            draw.Frame(patrickAtlas, pose.Item2, pose.Item1, 6,
                new Rect(Mathf.Round(center.x) - size / 2, Mathf.Round(center.y) - size / 2, size, size),
                patrick.Motion != PatrickMotion.Spinning && patrick.Facing < 0, columns: 4);
            if (debug && patrick.Health > 0)
            {
                float radius = PatrickBoss.Radius;
                draw.Outline(new Rect(patrick.Center.x - radius, patrick.Center.y - radius, 2 * radius, 2 * radius), Pink);
            }
        }

        void Spell(BossEncounter boss)
        {
            float progress = boss.SpellProgress;
            float after = boss.SpellBurstProgress;
            for (int i = 0; i < boss.Marked.Count; i++)
            {
                Platform p = boss.Marked[i];
                if (p.Gone) continue;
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

        void DrawCow(PlatformPursuit pursuer, bool debug)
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

            var animation = pursuer.Motion switch {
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
            const float size = 92;
            draw.Frame(cowAtlas, animation.Item2, animation.Item1, 5,
                new Rect(x - size / 2, y - size + 4, size, size), pursuer.Facing < 0);
            if (debug)
                draw.Outline(pursuer.Body, pursuer.Motion == PursuitMotion.Attacking ? Danger : Violet, 2);
        }

        void DrawDoro(DoroDash doro, bool debug)
        {
            if (doro.Motion == DoroMotion.Warning && doro.StunRemaining <= 0) DrawDashWarning(doro);
            else if (doro.Motion == DoroMotion.Dashing && doro.StunRemaining <= 0)
            {
                Vector2 center = doro.Feet - Vector2.up * DoroDash.RideHeight;
                Vector2 back = Vector2.Lerp(doro.RouteStart, doro.RouteEnd, Mathf.Max(0, doro.Progress - .16f));
                for (int i = 1; i <= 5; i++)
                {
                    Vector2 p = Vector2.Lerp(back, center, i / 6f);
                    int size = 3 + i;
                    draw.Fill(Mathf.Round(p.x) - size / 2, Mathf.Round(p.y) - size / 2, size, size, Fade(Pink, i * .09f));
                }
            }

            bool broken = doro.Motion is DoroMotion.Falling or DoroMotion.Defeat;
            bool cracking = doro.Motion == DoroMotion.Cracking;
            Vector2 basePoint = doro.PlatformPosition;
            if (!broken || doro.ExplosionProgress < 1)
            {
                int frame = broken ? 3 + Frame(doro.ExplosionProgress, 3)
                    : cracking ? Frame(doro.Progress, 3) : (int)(doro.Age * 9) % 6;
                draw.Frame(doroHoverAtlas, frame, broken || cracking ? 1 : 0, 2,
                    new Rect(Mathf.Round(basePoint.x) - 60, Mathf.Round(basePoint.y) - 43, 120, 120));
            }

            var pose = doro.Motion switch {
                DoroMotion.Arriving => (0, Frame(doro.Progress, 6)),
                DoroMotion.Repositioning or DoroMotion.Docking => (1, (int)(doro.Age * 12) % 6),
                DoroMotion.Warning => (2, 0),
                DoroMotion.Dashing => (2, 2 + Frame(doro.Progress, 3)),
                DoroMotion.Stunned or DoroMotion.Cracking => (3, 0),
                DoroMotion.Falling => (3, doro.Age < .13f ? 1 : 2),
                DoroMotion.Defeat => (3, 3 + Frame(doro.Progress, 3)),
                _ => (0, 5)
            };
            Vector2 foot = doro.Feet;
            const float sizeDoro = 79;
            draw.Frame(doroAtlas, pose.Item2, pose.Item1, 4,
                new Rect(Mathf.Round(foot.x) - sizeDoro / 2, Mathf.Round(foot.y) - sizeDoro + 3, sizeDoro, sizeDoro),
                doro.Facing < 0);
            if (debug && doro.Motion == DoroMotion.Dashing)
            {
                float r = DoroDash.AttackRadius;
                draw.Outline(new Rect(foot.x - r, foot.y - DoroDash.RideHeight - r, 2 * r, 2 * r), Danger);
            }
        }

        void DrawDashWarning(DoroDash doro)
        {
            Vector2 start = doro.RouteStart, end = doro.RouteEnd;
            Vector2 delta = end - start;
            int count = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 15));
            Vector2 flank = new Vector2(-delta.y, delta.x).normalized * DoroDash.AttackRadius;
            Color bright = doro.Progress >= .72f ? Danger : Pink;
            for (int i = 0; i <= count; i++)
            {
                Vector2 p = Vector2.Lerp(start, end, i / (float)count);
                float x = Mathf.Round(p.x), y = Mathf.Round(p.y);
                draw.Fill(x - 4, y - 4, 8, 8, Fade(Ink, .77f));
                draw.Fill(x - 2, y - 2, 4, 4, bright);
                draw.Fill(Mathf.Round(p.x + flank.x) - 1, Mathf.Round(p.y + flank.y) - 1, 3, 3, Fade(bright, .63f));
                draw.Fill(Mathf.Round(p.x - flank.x) - 1, Mathf.Round(p.y - flank.y) - 1, 3, 3, Fade(bright, .63f));
            }
            draw.Outline(new Rect(end.x - 9, end.y - 9, 18, 18), bright, 2);
            draw.Fill(start.x - 21, start.y - 36, 42, 5, Ink);
            draw.Fill(start.x - 20, start.y - 35, 40 * doro.Progress, 3, bright);
        }

        static int Frame(float progress, int count) => Mathf.Min(count - 1, (int)(progress * count));
    }
}
