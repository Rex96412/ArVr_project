using UnityEngine;

namespace PixelSurvival
{
    // Whole-cell playback preserves head/hair motion, effects and the common foot baseline.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class PenguinAnimation : MonoBehaviour
    {
        public const int Columns = 4, Rows = 4, FrameCount = 16;
        public const float DefaultFps = 12f;
        public const float FeetPivot = 9f / 440f;
        [SerializeField] Texture2D atlas;
        [SerializeField, Range(1, 30)] float framesPerSecond = DefaultFps;
        [SerializeField] bool loop = true;
        [SerializeField] bool playOnEnable = true;
        SpriteRenderer view;
        Sprite[] frames;
        double elapsed;
        public int Frame { get; private set; }
        public bool IsPlaying { get; private set; }

        public static int FrameAt(double seconds, float fps, bool looping)
        {
            double index = System.Math.Floor(System.Math.Max(0, seconds) * System.Math.Max(1, fps));
            return looping ? (int)(index % FrameCount) : (int)System.Math.Min(FrameCount - 1, index);
        }

        public static Rect FrameUV(int frame)
        {
            frame = Mathf.Clamp(frame, 0, FrameCount - 1);
            return new Rect((frame % Columns) / (float)Columns,
                (Rows - 1 - frame / Columns) / (float)Rows, 1f / Columns, 1f / Rows);
        }

        void Awake()
        {
            view = GetComponent<SpriteRenderer>();
            if (atlas == null) atlas = Resources.Load<Texture2D>("PenguinAtlas");
            if (atlas == null || atlas.width % Columns != 0 || atlas.height % Rows != 0)
            {
                Debug.LogError("PenguinAnimation requires a complete 4 x 4 atlas.", this);
                enabled = false;
                return;
            }
            atlas.filterMode = FilterMode.Point;
            frames = new Sprite[FrameCount];
            for (int i = 0; i < frames.Length; i++)
            {
                Rect uv = FrameUV(i);
                frames[i] = Sprite.Create(atlas,
                    new Rect(uv.x * atlas.width, uv.y * atlas.height, atlas.width / Columns, atlas.height / Rows),
                    new Vector2(.5f, FeetPivot), 100, 0, SpriteMeshType.FullRect);
                frames[i].name = "Penguin_" + (i + 1).ToString("00");
            }
            SetFrame(0);
        }

        void OnEnable() { if (playOnEnable) Play(); }
        void OnDisable() => IsPlaying = false;
        public void Play() { elapsed = 0; SetFrame(0); IsPlaying = true; }
        public void Pause() => IsPlaying = false;
        public void Resume() => IsPlaying = true;

        public void SetFrame(int frame)
        {
            Frame = Mathf.Clamp(frame, 0, FrameCount - 1);
            elapsed = Frame / (double)Mathf.Max(1, framesPerSecond);
            if (view != null && frames != null) view.sprite = frames[Frame];
        }

        void Update()
        {
            if (!IsPlaying || frames == null) return;
            elapsed += Time.deltaTime;
            Frame = FrameAt(elapsed, framesPerSecond, loop);
            view.sprite = frames[Frame];
            if (!loop && elapsed >= FrameCount / (double)Mathf.Max(1, framesPerSecond)) IsPlaying = false;
        }

        void OnDestroy()
        {
            if (frames == null) return;
            foreach (Sprite sprite in frames) if (sprite != null) Destroy(sprite);
        }
    }
}
