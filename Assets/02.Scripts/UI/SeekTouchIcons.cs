using UnityEngine;
using UnityEngine.UI;

namespace SHIC.UI
{
    internal enum SeekTouchIcon { Move, Lock, Unlock, Jump, Copy, Shuffle, Zoom, Shock, Menu }

    internal static class SeekTouchIcons
    {
        // The shared texture is a 3 × 3 atlas ordered left to right, top to bottom.
        private const int CellSize = 64;
        private const int Columns = 3;
        private static readonly Sprite[] sprites = new Sprite[9];
        private static Texture2D atlas;

        internal static Image Add(Transform parent, SeekTouchIcon icon, Vector2 position, float size)
        {
            var rect = SeekUI.Rect(parent, "Icon", SeekUI.Center, position, Vector2.one * size);
            var image = SeekUI.Paint(rect, SeekUI.Ink);
            Set(image, icon);
            return image;
        }

        internal static void Set(Image image, SeekTouchIcon icon)
        {
            int index = (int)icon;
            if (sprites[index] == null)
            {
                if (atlas == null) atlas = Resources.Load<Texture2D>("SeekUI/TouchIcons");
                if (atlas == null)
                {
                    image.enabled = false;
                    return;
                }
                var cell = new Rect((index % Columns) * CellSize,
                    atlas.height - (index / Columns + 1) * CellSize, CellSize, CellSize);
                sprites[index] = Sprite.Create(atlas, cell, SeekUI.Center, 100, 0, SpriteMeshType.FullRect);
            }
            image.sprite = sprites[index];
        }
    }
}
