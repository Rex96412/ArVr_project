using UnityEngine;

namespace PixelSurvival
{
    // Axis-aligned quarter-turn poses avoid GUI matrix / nested clip offsets.
    public static class PenguinPoseGeometry
    {
        public const int Width = 56, Height = 86;
        public static Vector2 Mouth => new Vector2(Width * .5f, Height * .46f);
        public static Vector2 RotatePoint(Vector2 point, ScreenEdge edge) => edge switch {
            ScreenEdge.Left => new Vector2(Height - point.y, point.x),
            ScreenEdge.Right => new Vector2(point.y, Width - point.x),
            ScreenEdge.Top => new Vector2(Width - point.x, Height - point.y),
            _ => point
        };
        public static Rect PoseRect(Vector2 mouth, ScreenEdge edge)
        {
            bool sideways = edge == ScreenEdge.Left || edge == ScreenEdge.Right;
            return new Rect(mouth - RotatePoint(Mouth, edge),
                new Vector2(sideways ? Height : Width, sideways ? Width : Height));
        }
        public static Rect VisibleBody(PenguinShooter enemy)
        {
            Rect pose = PoseRect(enemy.Position, enemy.Edge), clip = PenguinEnemyManager.SpawnBounds;
            return Rect.MinMaxRect(Mathf.Max(pose.xMin, clip.xMin), Mathf.Max(pose.yMin, clip.yMin),
                Mathf.Min(pose.xMax, clip.xMax), Mathf.Min(pose.yMax, clip.yMax));
        }
    }

    public sealed class PenguinPoses
    {
        readonly Texture2D[,] poses = new Texture2D[4, PenguinAnimation.FrameCount];
        public PenguinPoses(Texture2D atlas)
        {
            if (atlas == null) return;
            Color32[] source = atlas.GetPixels32();
            int cellWidth = atlas.width / 4, cellHeight = atlas.height / 4;
            const int w = PenguinPoseGeometry.Width, h = PenguinPoseGeometry.Height;
            for (int frame = 0; frame < 16; frame++)
            for (int side = 0; side < 4; side++)
            {
                ScreenEdge edge = (ScreenEdge)side;
                bool sideways = edge == ScreenEdge.Left || edge == ScreenEdge.Right;
                int rw = sideways ? h : w, rh = sideways ? w : h;
                var pixels = new Color32[rw * rh];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = frame % 4 * cellWidth + Mathf.Min(cellWidth - 1, (int)((x + .5f) * cellWidth / w));
                    int sy = (3 - frame / 4) * cellHeight + cellHeight - 1 -
                        Mathf.Min(cellHeight - 1, (int)((y + .5f) * cellHeight / h));
                    int dx = x, dy = y;
                    if (edge == ScreenEdge.Left) { dx = h - 1 - y; dy = x; }
                    else if (edge == ScreenEdge.Right) { dx = y; dy = w - 1 - x; }
                    else if (edge == ScreenEdge.Top) { dx = w - 1 - x; dy = h - 1 - y; }
                    pixels[(rh - 1 - dy) * rw + dx] = source[sy * atlas.width + sx];
                }
                var texture = new Texture2D(rw, rh, TextureFormat.RGBA32, false) {
                    filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                    name = "Penguin_" + edge + "_" + frame
                };
                texture.SetPixels32(pixels);
                texture.Apply(false, true);
                poses[side, frame] = texture;
            }
        }
        public Texture2D Get(ScreenEdge edge, int frame) => poses[(int)edge, Mathf.Clamp(frame, 0, 15)];
        public void Dispose()
        {
            foreach (Texture2D pose in poses)
            {
                if (pose == null) continue;
                if (Application.isPlaying) Object.Destroy(pose);
                else Object.DestroyImmediate(pose);
            }
        }
    }
}
