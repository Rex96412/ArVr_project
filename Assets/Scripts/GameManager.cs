using System;
using System.Collections.Generic;
using UnityEngine;
using static PixelSurvival.PixelDraw;

namespace PixelSurvival
{
    public sealed class GameManager : MonoBehaviour
    {
        const string BestScoreKey = "pixel-survival.platform-best";
        PixelDraw draw;
        ArenaView arena;
        InterfaceView ui;
        ChiptuneAudio audioEngine;
        BackgroundMusic music;
        Action toggleSound;
        float accumulator;
        RunInput pending;
        readonly List<Vector2> crateGuide = new List<Vector2>(48);
        bool debug;
        public ScreenState State { get; private set; }
        public RunWorld World { get; private set; }
        public int BestScore { get; private set; }
        public bool SoundOn => audioEngine.Enabled;
        public float MusicVolume
        {
            get => music.Volume;
            set => music.Volume = value;
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Ink;
            camera.cullingMask = 0;
            camera.orthographic = true;
            if (GetComponent<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            audioEngine = new ChiptuneAudio(gameObject.AddComponent<AudioSource>());
            music = new BackgroundMusic(gameObject);
            toggleSound = ToggleSound;
            BestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
            draw = new PixelDraw();
            arena = new ArenaView(draw);
            ui = new InterfaceView(draw);
        }

        void OnDestroy()
        {
            PlayerPrefs.Save();
            arena?.Dispose();
            draw?.Dispose();
            audioEngine?.Dispose();
        }

        void OnApplicationFocus(bool focus)
        {
            if (!focus && State == ScreenState.Playing) TogglePause();
        }

        public void StartRun()
        {
            World = new RunWorld(Guid.NewGuid().GetHashCode(), audioEngine.Play);
            music.Reset();
            ClearInput();
            State = ScreenState.Playing;
            audioEngine.Play(SoundCue.Select);
        }

        public void MainMenu()
        {
            World = null;
            ClearInput();
            State = ScreenState.Menu;
            audioEngine.Play(SoundCue.Select);
        }

        public void OpenHelp()
        {
            State = ScreenState.Help;
            audioEngine.Play(SoundCue.Select);
        }

        public void ToggleSound() => audioEngine.Toggle();

        public void TogglePause()
        {
            if (State == ScreenState.Playing) State = ScreenState.Paused;
            else if (State == ScreenState.Paused) State = ScreenState.Playing;
            else return;
            ClearInput();
            audioEngine.Play(SoundCue.Select);
        }

        void ClearInput()
        {
            accumulator = 0;
            pending = default;
        }

        void LateUpdate()
        {
            music.Update(State, World?.Boss.ShowShip ?? false, SoundOn, Time.unscaledDeltaTime);
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F3)) debug = !debug;
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (State == ScreenState.Help || State == ScreenState.Over) MainMenu();
                else TogglePause();
                return;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                if (State == ScreenState.Menu || State == ScreenState.Over) StartRun();
                else if (State == ScreenState.Paused) TogglePause();
                return;
            }
            if (State != ScreenState.Playing) return;

            if (Input.GetKeyDown(KeyCode.P)) World.AdvanceTestBoss();
            if (Input.GetKeyDown(KeyCode.V)) World.AddTestScore();

            bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
            bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            pending.Move = (right ? 1 : 0) - (left ? 1 : 0);
            pending.Jump |= Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow);
            pending.Drop |= Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow);
            pending.Interact |= Input.GetKeyDown(KeyCode.E);
            // Mouse clicks are queued by OnGUI so UI clicks never throw a carried crate.
            accumulator += Mathf.Min(Time.unscaledDeltaTime, .1f);
            while (accumulator >= GameTuning.Step)
            {
                World.Tick(GameTuning.Step, pending);
                pending.Jump = pending.Drop = pending.Interact = pending.Throw = false;
                accumulator -= GameTuning.Step;
                if (World.End == EndReason.None) continue;
                State = ScreenState.Over;
                if (World.Score > BestScore)
                {
                    BestScore = World.Score;
                    PlayerPrefs.SetInt(BestScoreKey, BestScore);
                    PlayerPrefs.Save();
                }
                ClearInput();
                break;
            }
        }

        void OnGUI()
        {
            if (draw == null) return;
            GUI.depth = -10;
            Matrix4x4 old = GUI.matrix;
            draw.Fill(0, 0, Screen.width, Screen.height, Ink);
            bool wide = Screen.width >= Screen.height * 1.30f;
            float width = wide ? 1112 : GameTuning.ArenaSize;
            const float height = 821;
            float scale = Mathf.Max(.02f, Mathf.Min((Screen.width - 26f) / width, (Screen.height - 18f) / height));
            Vector2 origin = new Vector2(Mathf.Round((Screen.width - width * scale) / 2),
                Mathf.Round((Screen.height - height * scale) / 2));
            GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1));
            ui.Frame(wide, State, BestScore);

            GUI.BeginGroup(new Rect(0, 62, GameTuning.ArenaSize, GameTuning.ArenaSize));
            arena.Render(World, debug, Time.unscaledTime);
            bool wasPlaying = State == ScreenState.Playing;
            if (ui.Hud(World, State)) TogglePause();
            if (State == ScreenState.Playing && World != null)
            {
                if (World.Boss.ShowBanner) arena.Boss.Banner(World.Boss);
                else ui.EventBanner(World);
                if (debug)
                    draw.Text($"TICK 120 HZ  |  PLATFORMS {World.Platforms.Active.Count}  |  PACE {World.Difficulty.Pace:0.00}",
                        new Rect(34, 83, 480, 22), 11, Mint);
                Vector2 pointer = Event.current.mousePosition;
                if (Event.current.type == EventType.MouseDown && Event.current.button == 2 &&
                    PenguinEnemyManager.SpawnBounds.Contains(pointer))
                {
                    World.AddTestPlatform(pointer);
                    Event.current.Use();
                }
                var aimArea = new Rect(23, 78, 674, 611);
                if (World.Player.HasCrate && !World.Boss.FreezesWorld && aimArea.Contains(pointer))
                {
                    if (draw.Painting)
                    {
                        var landing = World.Items.Preview(World.Player, pointer, World.Platforms.Active,
                            World.Enemies, crateGuide, World.Boss);
                        arena.DrawCrateAim(crateGuide, landing, Time.unscaledTime);
                    }
                    if (draw.Click(aimArea))
                    {
                        pending.Throw = true;
                        pending.Aim = pointer;
                    }
                }
            }
            if (!wasPlaying) ui.Overlay(this, wide, Time.unscaledTime);
            GUI.EndGroup();
            if (wide) ui.Sidebar(SoundOn, toggleSound);
            GUI.matrix = old;
        }
    }
}
