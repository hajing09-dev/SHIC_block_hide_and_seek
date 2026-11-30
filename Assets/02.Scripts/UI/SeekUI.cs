using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace SHIC.UI
{
    /// <summary>Shared runtime UI primitives for the booth and network test scenes.</summary>
    public static class SeekUI
    {
        private static Font koreanFont;
        public static readonly Color Accent = new Color32(168, 224, 107, 255);
        public static readonly Color Surface = new Color32(30, 35, 43, 245);
        public static readonly Color Background = new Color32(13, 17, 23, 255);
        public static readonly Color Muted = new Color32(152, 162, 179, 255);
        public static readonly Color Ink = new Color32(20, 42, 39, 255);
        public static readonly Color Subtle = new Color32(51, 78, 73, 255);
        public static readonly Color Glass = new Color32(224, 239, 233, 160);
        public static readonly Color Soft = new Color32(232, 245, 235, 120);
        public static readonly Color Lime = new Color32(213, 241, 163, 255);
        public static readonly Color Blue = new Color32(195, 224, 238, 248);
        public static readonly Color Warning = new Color32(255, 220, 176, 255);
        public static readonly Color Shade = new Color32(8, 28, 30, 62);
        public static readonly Vector2 Center = new Vector2(.5f, .5f);
        private static Sprite rounded, circle, roundedRim, circleRim;
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = position; rect.sizeDelta = size;
            return rect;
        }
        public static RectTransform Stretch(Transform parent, string name)
        {
            var rect = Rect(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }
        public static Image Paint(RectTransform rect, Color color, bool raycast = false)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = raycast;
            if (raycast && color.a == 0) image.canvasRenderer.cullTransparentMesh = false;
            return image;
        }
        public static Image Panel(RectTransform rect, Color color, bool raycast = false, bool circular = false)
        {
            var image = Paint(rect, color, raycast);
            if (circular)
                image.sprite = circle != null ? circle : circle = MakeShape(32, false);
            else
            {
                image.sprite = rounded != null ? rounded : rounded = MakeShape(18, true);
                image.type = Image.Type.Sliced;
            }
            return image;
        }

        public static Image GlassPanel(RectTransform rect, Color color, bool raycast = false, bool circular = false)
        {
            var fill = Panel(rect, color, raycast, circular);
            var rim = Paint(Stretch(rect, "GlassRim"), new Color32(247, 255, 252, 154));
            if (circular)
                rim.sprite = circleRim != null ? circleRim : circleRim = MakeShape(32, false, true);
            else
            {
                rim.sprite = roundedRim != null ? roundedRim : roundedRim = MakeShape(18, true, true);
                rim.type = Image.Type.Sliced;
            }
            return fill;
        }

        private static Sprite MakeShape(int radius, bool sliced, bool rimOnly = false)
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = sliced ? "Seek glass panel" : "Seek circular control";
            texture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0, Mathf.Abs(x + .5f - size / 2f) - (size / 2f - radius));
                float dy = Mathf.Max(0, Mathf.Abs(y + .5f - size / 2f) - (size / 2f - radius));
                float edge = radius - Mathf.Sqrt(dx * dx + dy * dy);
                float coverage = Mathf.Clamp01(edge + .5f);
                if (rimOnly) coverage *= Mathf.Clamp01(2.3f - edge);
                byte alpha = (byte)(255 * coverage);
                byte tone = edge < 1.5f ? (byte)255 : (byte)247;
                pixels[y * size + x] = new Color32(tone, tone, tone, alpha);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var border = sliced ? new Vector4(radius + 1, radius + 1, radius + 1, radius + 1) : Vector4.zero;
            return Sprite.Create(texture, new Rect(0, 0, size, size), Center, 100, 0, SpriteMeshType.FullRect, border);
        }

        public static RectTransform Card(Transform parent, string name, Vector2 position, Vector2 size, bool worldLens = false)
        {
            var card = Rect(parent, name, Center, position, size);
            SeekGlassLens.Attach(GlassPanel(card, Glass), worldLens);
            return card;
        }

        public static void CityBackdrop(Transform parent)
        {
            Paint(Stretch(parent, "Background"), Background);
            var texture = Resources.Load<Texture2D>("SeekUI/CityBackdrop");
            if (texture != null)
            {
                var rect = Stretch(parent, "City");
                var photo = rect.gameObject.AddComponent<RawImage>();
                photo.raycastTarget = false;
                photo.texture = texture;
                var fitter = rect.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectRatio = (float)texture.width / texture.height;
                fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            Paint(Stretch(parent, "Tint"), Shade);
        }

        public static Text Title(Transform parent, string value, Vector2 position, Vector2 size,
            int fontSize, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Label(parent, value, Center, position, size, fontSize, alignment);
            text.color = Ink;
            text.fontStyle = FontStyle.Bold;
            return text;
        }

        public static Text Copy(Transform parent, string value, Vector2 position, Vector2 size,
            int fontSize = 18, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Label(parent, value, Center, position, size, fontSize, alignment);
            text.color = Subtle;
            return text;
        }

        public static void Fit(RectTransform content, Vector2 bounds, float maximumScale = 1)
        {
            var area = ((RectTransform)content.parent).rect;
            float scale = Mathf.Min(maximumScale, Mathf.Min(area.width / bounds.x, area.height / bounds.y));
            content.localScale = Vector3.one * (scale > 0 ? scale : 1);
        }
        public static Text Label(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size,
            int fontSize = 20, TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var text = Rect(parent, value, anchor, position, size).gameObject.AddComponent<Text>();
            if (koreanFont == null) koreanFont = Resources.Load<Font>("NanumGothic-Regular");
            text.font = koreanFont != null ? koreanFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = value; text.fontSize = fontSize; text.color = Color.white;
            text.supportRichText = false;
            text.alignment = alignment; text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Truncate;
            return text;
        }
        public static Button Button(Transform parent, string value, Vector2 anchor, Vector2 position, Vector2 size,
            UnityAction action, bool primary = false)
        {
            var rect = Rect(parent, value, anchor, position, size);
            var image = GlassPanel(rect, ButtonTint(primary), true);
            var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image;
            var colors = button.colors; colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(.78f, .88f, .82f); colors.disabledColor = new Color(.88f, .91f, .9f, .63f);
            button.colors = colors;
            var text = Label(rect, value, new Vector2(.5f, .5f), Vector2.zero, size - new Vector2(12, 4), 20, TextAnchor.MiddleCenter);
            text.color = Ink;
            text.fontStyle = FontStyle.Bold;
            button.onClick.AddListener(() => SHIC.Audio.SeekAudioFeedback.Play(SHIC.Audio.SeekCue.Tap));
            button.onClick.AddListener(action);
            return button;
        }
        public static void Emphasize(Button button, bool primary)
        {
            button.GetComponent<Image>().color = ButtonTint(primary);
        }

        private static Color ButtonTint(bool primary) => primary ? new Color32(222, 250, 177, 200) : Soft;

        public static void HighlightInk(Graphic graphic, float distance = .7f)
        {
            var shadow = graphic.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color32(242, 255, 248, 100);
            shadow.effectDistance = new Vector2(0, -distance);
        }
        public static void Caption(Button button, string value) => button.GetComponentInChildren<Text>().text = value;
        public static InputField Input(Transform parent, string title, Vector2 position, string value, int limit)
        {
            Title(parent, title, position + new Vector2(0, 42), new Vector2(400, 26), 17);
            var rect = Rect(parent, title + "Input", new Vector2(.5f, .5f), position, new Vector2(400, 56));
            var image = GlassPanel(rect, new Color32(244, 252, 245, 148), true);
            var input = rect.gameObject.AddComponent<InputField>(); input.targetGraphic = image;
            input.textComponent = Label(rect, "", new Vector2(.5f, .5f), Vector2.zero, new Vector2(372, 50), 24);
            input.textComponent.color = Ink;
            input.customCaretColor = true;
            input.caretColor = Ink;
            input.characterLimit = limit; input.text = value; return input;
        }
    }
}
