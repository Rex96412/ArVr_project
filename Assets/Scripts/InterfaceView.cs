using UnityEngine;
using static PixelSurvival.PixelDraw;

namespace PixelSurvival
{
    public enum ScreenState { Menu, Help, Playing, Paused, Over }

    public sealed class InterfaceView
    {
        readonly PixelDraw draw;
        public InterfaceView(PixelDraw draw) => this.draw = draw;

        public void Frame(bool wide, ScreenState state, int best)
        {
            float width = wide ? 1112 : 720;
            draw.Fill(0, 13, 27, 27, Gold);
            draw.Fill(8, 21, 11, 11, Ink);
            draw.Fill(12, 17, 3, 19, Ink);
            draw.Fill(4, 25, 19, 3, Ink);
            Label("PIXEL  /  ARCADE", 40, 9, 245, 36, 16, Pale, true, true);
            Label(state == ScreenState.Playing ? "●  RUN IN PROGRESS" : "●  SURVIVAL MODE", width - 246, 9, 246, 36,
                13, state == ScreenState.Playing ? Mint : Muted, true, false, TextAnchor.MiddleRight);
            draw.Fill(0, 48, width, 1, Edge);
            draw.Fill(0, 790, width, 1, Edge);
            Label("v1.0.0   /   PIXEL PLATFORM SURVIVAL", 0, 795, 472, 25, 12, Soft);
            Label(best > 0 ? $"BEST  {best:000000}" : "ENDLESS ARCADE", width - 240, 795, 240, 25, 12, Soft,
                true, true, TextAnchor.MiddleRight);
            draw.Outline(new Rect(-1, 61, 722, 722), Edge);
            draw.Fill(-1, 61, 18, 2, Gold);
            draw.Fill(-1, 61, 2, 18, Gold);
            draw.Fill(703, 781, 18, 2, Gold);
            draw.Fill(719, 765, 2, 18, Gold);
        }

        public void Sidebar(bool sound, System.Action toggleSound)
        {
            MiniHeading("SURVIVAL GUIDE", 756, 62, Mint);
            Label("Find your", 754, 98, 340, 53, 48, Pale, false, true);
            Label("next foothold.", 754, 149, 356, 56, 48, Pale, false, true);
            Label("Keep moving as the platforms shift.", 757, 223, 351, 20, 18, Muted, false);
            Label($"A mini-boss every {GameTuning.MiniBossInterval} pts after Doro.", 757, 247, 351, 20, 18, Muted, false);

            draw.Fill(756, 294, 356, 229, Panel);
            draw.Outline(new Rect(756, 294, 356, 229), Edge);
            MiniHeading("CONTROLS", 776, 310, Gold);
            Control("A / D   or   ← →", "Move", 776, 344, 312);
            Control("SPACE / W / ↑", "Jump", 776, 372, 312);
            Control("S / ↓", "Drop", 776, 400, 312);
            Control("E", "Pick up crate", 776, 428, 312);
            Control("LEFT CLICK", "Aim & throw", 776, 456, 312);
            Control("ESC", "Pause", 776, 484, 312);

            draw.Fill(756, 544, 356, 146, Panel);
            draw.Outline(new Rect(756, 544, 356, 146), Edge);
            MiniHeading("PLATFORM SIGNALS", 776, 558, Mint);
            Legend(777, 600, Mint, "Safe relay");
            Legend(940, 600, Danger, "Spikes");
            Legend(777, 631, Gold, "Bounce");
            Legend(940, 631, Hex(0xEEA671), "Crumble");
            Label("Blinking relays are about to expire.", 776, 657, 322, 20, 14, Muted, false);

            if (draw.Button(new Rect(756, 710, 170, 43), sound ? "SOUND  ON" : "SOUND  OFF")) toggleSound();
            Label("F3  HITBOXES", 946, 709, 167, 44, 13, Soft, true, false, TextAnchor.MiddleRight);
        }

        public bool Hud(RunWorld world, ScreenState state)
        {
            draw.Fill(23, 0, 674, 77, Fade(Ink, .91f));
            draw.Fill(23, 76, 674, 2, Hex(0x573753));
            draw.Fill(172, 17, 1, 42, Edge);
            draw.Fill(323, 17, 1, 42, Edge);
            draw.Fill(473, 17, 1, 42, Edge);
            Label("HEALTH", 41, 13, 115, 17, 12, Muted, true, true);
            int health = world?.Player.Health ?? GameTuning.MaxHealth;
            for (int i = 0; i < GameTuning.MaxHealth; i++) draw.Heart(41 + i * 26, 39, i < health);
            Label("TIME", 193, 13, 108, 17, 12, Muted, true, true);
            Label(Clock(world?.Time ?? 0), 192, 28, 112, 37, 25, Pale, true, true);
            Label("SCORE", 343, 13, 113, 17, 12, Muted, true, true);
            Label((world?.Score ?? 0).ToString("000000"), 342, 28, 129, 37, 25, Gold, true, true);
            if (world != null && world.ScoreFlash > 0)
                Label($"+{world.LatestPoints}", 434, 33, 36, 28, 13, Fade(Mint, Mathf.Clamp01(world.ScoreFlash * 4)),
                    true, true, TextAnchor.MiddleRight);
            Label("PACE", 489, 13, 93, 17, 12, Muted, true, true);
            int pace = world?.Difficulty.Level ?? 1;
            for (int i = 0; i < 6; i++)
                draw.Fill(490 + i * 13, 48 - i * 2, 8, 8 + i * 2, i < pace ? Mint : Purple);
            if (world?.Player.HasCrate == true)
            {
                draw.Fill(586, 39, 16, 16, Hex(0xBF804E));
                draw.Fill(589, 42, 10, 10, Panel);
                Label("X", 587, 38, 14, 16, 11, Gold, true, true, TextAnchor.MiddleCenter);
            }
            if (state == ScreenState.Playing)
                return draw.Button(new Rect(625, 20, 47, 36), "Ⅱ", false, 20);
            draw.Fill(644, 28, 4, 19, Purple);
            draw.Fill(652, 28, 4, 19, Purple);
            return false;
        }

        public void EventBanner(RunWorld world)
        {
            if (world.Events.Active == EventKind.None) return;
            var box = new Rect(215, 91, 290, 36);
            draw.Fill(box, Fade(Ink, .92f));
            draw.Outline(box, Danger);
            draw.Fill(box.x + 2, box.yMax - 4, (box.width - 4) * Mathf.Clamp01(world.Events.Remaining / 12), 2, Danger);
            Label(world.Events.Title, box.x, box.y - 1, box.width, box.height, 13, Pink, true, true, TextAnchor.MiddleCenter);
        }

        public void Overlay(GameManager game, bool wide, float clock)
        {
            ScreenState state = game.State;
            if (state == ScreenState.Playing) return;
            draw.Fill(23, 78, 674, 610, Fade(Ink, state == ScreenState.Menu ? .17f : .59f));
            switch (state)
            {
                case ScreenState.Menu: Menu(game, wide, clock); break;
                case ScreenState.Help: Help(game); break;
                case ScreenState.Paused: Pause(game); break;
                case ScreenState.Over: Over(game); break;
            }
        }

        void Menu(GameManager game, bool wide, float clock)
        {
            var box = new Rect(128, 157, 464, 444);
            Card(box);
            Center("ENDLESS  /  ARCADE SURVIVAL", 179, 28, 13, Mint, true, true);
            Center("Pixel Platform", 206, 69, 55, Pale, false, true);
            Center("Survival", 260, 69, 59, Gold, false, true);
            draw.Spark(287, 372, 7, Hex(0x68486B));
            draw.Spark(427, 354, 6, Gold);
            draw.Spark(444, 400, 4, Hex(0x8B5D7E));
            draw.Fill(304, 429, 112, 9, Hex(0x120B21));
            draw.Fill(305, 428, 110, 3, Hex(0x589585));
            draw.Dragon((int)(clock * 4) % 6, 0, new Rect(298, 320, 124, 114));
            if (draw.Button(new Rect(174, 463, 372, 54), "START RUN   →", true, 18)) game.StartRun();
            float width = wide ? 372 : 178;
            if (draw.Button(new Rect(174, 532, width, 32), "HOW TO PLAY", false, 13)) game.OpenHelp();
            if (!wide && draw.Button(new Rect(368, 532, 178, 32), game.SoundOn ? "SOUND ON" : "SOUND OFF", false, 13)) game.ToggleSound();
            MusicSlider(game, 174, 571, 372);
            Center("ENTER TO START", 605, 30, 12, Muted, true);
        }

        void Help(GameManager game)
        {
            Card(new Rect(111, 127, 498, 494));
            Center("How to play", 149, 57, 45, Pale, false, true);
            Center("First landings score +5 on normal and +10 on special platforms.", 220, 20, 16, Muted, false);
            Center("Visited platforms dim. Flashing platforms are about to vanish.", 245, 20, 16, Muted, false);
            Center("Break a dashed purple fake platform for +10.", 270, 20, 16, Muted, false);
            Control("A / D  or  ← →", "Move", 151, 313, 418);
            Control("SPACE / W / ↑", "Jump", 151, 349, 418);
            Control("S / ↓", "Drop through platform", 151, 385, 418);
            Control("E", "Pick up crate", 151, 421, 418);
            Control("LEFT CLICK", "Aim & throw", 151, 457, 418);
            Control("ESC / F3", "Pause / hitboxes", 151, 493, 418);
            if (draw.Button(new Rect(151, 553, 418, 43), "BACK", true)) game.MainMenu();
        }

        void Pause(GameManager game)
        {
            Card(new Rect(137, 206, 446, 348));
            Center("RUN PAUSED", 228, 24, 13, Mint, true, true);
            Center("Take a breath.", 261, 61, 50, Pale, false, true);
            if (draw.Button(new Rect(179, 350, 362, 51), "RESUME", true)) game.TogglePause();
            if (draw.Button(new Rect(179, 419, 173, 40), "MAIN MENU", false, 13)) game.MainMenu();
            if (draw.Button(new Rect(368, 419, 173, 40), game.SoundOn ? "SOUND ON" : "SOUND OFF", false, 13)) game.ToggleSound();
            MusicSlider(game, 179, 473, 362);
            Center("ESC TO RESUME", 510, 26, 12, Muted, true);
        }

        void MusicSlider(GameManager game, int x, int y, int width)
        {
            Label("BGM VOLUME", x, y, 112, 22, 13, Pale, true, true);
            game.MusicVolume = GUI.HorizontalSlider(new Rect(x + 116, y + 4, width - 178, 18),
                game.MusicVolume, 0, 1);
            Label($"{Mathf.RoundToInt(game.MusicVolume * 100)}%", x + width - 54, y,
                54, 22, 13, Mint, true, true, TextAnchor.MiddleRight);
        }

        void Over(GameManager game)
        {
            Card(new Rect(129, 173, 462, 410));
            Center(game.World.End == EndReason.Void ? "LOST TO THE VOID" : "OUT OF HEALTH", 199, 29, 13, Danger, true, true);
            Center("Game Over", 235, 65, 56, Pale, false, true);
            Result("SURVIVED", Clock(game.World.Time), 171);
            Result("SCORE", game.World.Score.ToString("000000"), 367);
            Center($"BEST   {game.BestScore:000000}", 412, 29, 13, Muted, true, true);
            if (draw.Button(new Rect(171, 453, 378, 52), "PLAY AGAIN   →", true)) game.StartRun();
            if (draw.Button(new Rect(171, 520, 378, 34), "MAIN MENU", false, 13)) game.MainMenu();
        }

        void Result(string label, string value, int x)
        {
            draw.Fill(x, 328, 182, 76, Ink);
            draw.Outline(new Rect(x, 328, 182, 76), Edge);
            Label(label, x, 334, 182, 23, 11, Muted, true, true, TextAnchor.MiddleCenter);
            Label(value, x, 356, 182, 38, 29, Gold, true, true, TextAnchor.MiddleCenter);
        }

        void Card(Rect rect)
        {
            draw.Fill(rect.x + 8, rect.y + 9, rect.width, rect.height, Fade(Ink, .64f));
            draw.Fill(rect, Hex(0x1C132C));
            draw.Outline(rect, Hex(0x76577F));
            draw.Outline(new Rect(rect.x + 7, rect.y + 7, rect.width - 14, rect.height - 14), Purple);
            draw.Fill(rect.x, rect.y, 20, 3, Gold);
            draw.Fill(rect.x, rect.y, 3, 20, Gold);
            draw.Fill(rect.xMax - 20, rect.yMax - 3, 20, 3, Gold);
            draw.Fill(rect.xMax - 3, rect.yMax - 20, 3, 20, Gold);
        }

        void MiniHeading(string title, int x, int y, Color color)
        {
            draw.Fill(x, y + 9, 14, 2, color);
            Label(title, x + 24, y, 275, 21, 13, color, true, true);
        }

        void Control(string keys, string action, int x, int y, int width)
        {
            int keyWidth = Mathf.Min(154, 24 + 8 * keys.Length);
            draw.Fill(x, y + 3, keyWidth, 24, Hex(0x30213F));
            draw.Outline(new Rect(x, y + 3, keyWidth, 24), Edge);
            Label(keys, x, y + 3, keyWidth, 24, 12, Pale, true, true, TextAnchor.MiddleCenter);
            Label(action, x + 165, y, width - 165, 30, 17, Muted, false, false, TextAnchor.MiddleRight);
        }

        void Legend(int x, int y, Color color, string value)
        {
            draw.Fill(x, y + 7, 22, 3, color);
            draw.Fill(x + 2, y + 10, 18, 5, Color.Lerp(Panel, color, .37f));
            Label(value, x + 32, y, 120, 23, 15, Pale, false);
        }

        void Center(string s, float y, float h, int size, Color color, bool coding, bool bold = false) =>
            Label(s, 112, y, 496, h, size, color, coding, bold, TextAnchor.MiddleCenter);

        void Label(string s, float x, float y, float w, float h, int size, Color color,
            bool coding = true, bool bold = false, TextAnchor alignment = TextAnchor.MiddleLeft) =>
            draw.Text(s, new Rect(x, y, w, h), size, color, coding, bold, alignment);

        public static string Clock(float time)
        {
            int seconds = Mathf.FloorToInt(time);
            return $"{seconds / 60:00}:{seconds % 60:00}";
        }
    }
}
