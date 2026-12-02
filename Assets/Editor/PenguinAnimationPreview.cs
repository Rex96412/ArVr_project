using System;
using UnityEditor;
using UnityEngine;

namespace PixelSurvival
{
    public sealed class PenguinAnimationPreview : EditorWindow
    {
        const string AtlasPath = "Assets/Resources/PenguinAtlas.png";
        const string PrefabPath = "Assets/Prefabs/Penguin.prefab";
        Texture2D atlas;
        bool playing = true, loop = true, flip;
        float fps = PenguinAnimation.DefaultFps;
        int frame;
        double elapsed, previousTime;

        [MenuItem("Pixel Survival/Preview penguin animation")]
        public static void Open() => GetWindow<PenguinAnimationPreview>("Penguin animation");

        void OnEnable()
        {
            minSize = new Vector2(380, 560);
            atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            previousTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Tick;
        }
        void OnDisable() => EditorApplication.update -= Tick;

        void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (playing)
            {
                elapsed += now - previousTime;
                frame = PenguinAnimation.FrameAt(elapsed, fps, loop);
                if (!loop && elapsed >= PenguinAnimation.FrameCount / (double)fps) playing = false;
                Repaint();
            }
            previousTime = now;
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("PENGUIN / SHOUT", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("16 frames • row-major 4 × 4 • default 12 FPS");
            if (atlas == null)
            {
                EditorGUILayout.HelpBox("Missing PenguinAtlas.png. Wait for import, then reopen this window.", MessageType.Error);
                return;
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play"))
                {
                    if (!playing && !loop && elapsed >= 16 / (double)fps) elapsed = 0;
                    playing = !playing;
                }
                if (GUILayout.Button("Restart")) { elapsed = 0; frame = 0; playing = true; }
                loop = GUILayout.Toggle(loop, "Loop");
                flip = GUILayout.Toggle(flip, "Flip");
            }
            EditorGUI.BeginChangeCheck();
            fps = EditorGUILayout.Slider("FPS", fps, 1, 30);
            if (EditorGUI.EndChangeCheck()) elapsed = frame / (double)fps;
            EditorGUI.BeginChangeCheck();
            frame = EditorGUILayout.IntSlider("Frame", frame + 1, 1, 16) - 1;
            if (EditorGUI.EndChangeCheck()) { playing = false; elapsed = frame / (double)fps; }

            Rect area = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            GUI.BeginClip(area);
            for (int y = 0; y < area.height; y += 16)
            for (int x = 0; x < area.width; x += 16)
                EditorGUI.DrawRect(new Rect(x, y, 16, 16), (x / 16 + y / 16) % 2 == 0
                    ? new Color(.16f, .16f, .19f) : new Color(.21f, .21f, .24f));
            float cellWidth = atlas.width / 4f, cellHeight = atlas.height / 4f;
            float scale = Mathf.Min((area.width - 24) / cellWidth, (area.height - 24) / cellHeight);
            var rect = new Rect((area.width - cellWidth * scale) / 2, (area.height - cellHeight * scale) / 2,
                cellWidth * scale, cellHeight * scale);
            Rect uv = PenguinAnimation.FrameUV(frame);
            if (flip) { uv.x += uv.width; uv.width = -uv.width; }
            GUI.DrawTextureWithTexCoords(rect, atlas, uv, true);
            float baseline = rect.yMax - rect.height * PenguinAnimation.FeetPivot;
            EditorGUI.DrawRect(new Rect(0, baseline, area.width, 1), new Color(.55f, .9f, .82f));
            GUI.EndClip();
            EditorGUILayout.LabelField("Baseline = feet • 1–5 anticipation / 6–9 shout / 10–16 settle");
            if (GUILayout.Button("Create / select animation prefab")) CreatePrefab();
        }

        [InitializeOnLoadMethod]
        static void QueuePrefab() => EditorApplication.delayCall += () =>
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode &&
                AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null &&
                AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath) != null) CreatePrefab();
        };

        [MenuItem("Pixel Survival/Create penguin animation prefab")]
        public static void CreatePrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null) { Selection.activeObject = existing; return; }
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            var go = new GameObject("Penguin");
            try
            {
                go.AddComponent<SpriteRenderer>();
                go.AddComponent<PenguinAnimation>();
                Selection.activeObject = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
            }
            finally { DestroyImmediate(go); }
        }

        // Batch entry point also verifies row orientation and end-of-clip behavior.
        public static void Verify()
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(AtlasPath);
            if (texture == null || texture.width != 1152 || texture.height != 1760)
                throw new Exception("Penguin atlas must retain its original 1152 x 1760 resolution.");
            if (texture.filterMode != FilterMode.Point || texture.mipmapCount != 1)
                throw new Exception("Penguin atlas must use point filtering without mipmaps.");
            for (int i = 0; i < 16; i++)
            {
                Rect uv = PenguinAnimation.FrameUV(i);
                if (PenguinAnimation.FrameAt((i + .5) / 12, 12, true) != i ||
                    Mathf.Abs(uv.x * 4 - i % 4) > .001f ||
                    Mathf.Abs(uv.y * 4 - (3 - i / 4)) > .001f)
                    throw new Exception("Incorrect penguin frame order: " + i);
            }
            if (PenguinAnimation.FrameAt(16d / 12, 12, true) != 0 ||
                PenguinAnimation.FrameAt(3, 12, false) != 15)
                throw new Exception("Incorrect penguin looping or final hold.");
            CreatePrefab();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null || prefab.GetComponent<PenguinAnimation>() == null ||
                prefab.GetComponent<SpriteRenderer>() == null) throw new Exception("Missing animation prefab.");
            Debug.Log("Penguin animation: atlas, 16-frame order, looping, final hold and prefab verified.");
        }
    }
}
