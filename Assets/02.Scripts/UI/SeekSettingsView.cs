using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static SHIC.UI.SeekUI;

namespace SHIC.UI
{
    internal static class SeekPreferences
    {
        internal static float Volume { get; private set; }
        internal static bool Effects { get; private set; }
        internal static float Look { get; private set; }
        internal static bool InvertY { get; private set; }
        internal static int Buttons { get; private set; }
        internal static int Hud { get; private set; }
        internal static int Quality { get; private set; }
        internal static float Opacity { get; private set; }
        internal static bool Mobile => Application.isMobilePlatform ||
            (Application.platform == RuntimePlatform.WebGLPlayer && Touchscreen.current != null);
        internal static float DragMultiplier => Mathf.Lerp(.30f, 1.70f, Look);
        internal static float VerticalSign => InvertY ? -1 : 1;
        internal static float Size(int option) => option == 0 ? .86f : option == 2 ? 1.12f : 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Load()
        {
            Volume = Mathf.Clamp01(PlayerPrefs.GetFloat("BoothMasterVolume", 1));
            Effects = PlayerPrefs.GetInt("SeekEffects", 1) != 0;
            Look = Mathf.Clamp01(PlayerPrefs.GetFloat("SeekLook", .5f));
            InvertY = PlayerPrefs.GetInt("SeekInvertY", 0) != 0;
            Buttons = Mathf.Clamp(PlayerPrefs.GetInt("SeekButtons", 1), 0, 2);
            Hud = Mathf.Clamp(PlayerPrefs.GetInt("SeekHud", 1), 0, 2);
            Quality = Mathf.Clamp(PlayerPrefs.GetInt("SeekQuality", 1), 0, 2);
            Opacity = Mathf.Clamp01(PlayerPrefs.GetFloat("SeekHudOpacity", .45f));
        }

        internal static void ApplyAudio() => AudioListener.volume = Volume;
        internal static void SetVolume(float value) { Volume = value; ApplyAudio(); PlayerPrefs.SetFloat("BoothMasterVolume", value); }
        internal static void SetEffects(bool value) { Effects = value; PlayerPrefs.SetInt("SeekEffects", value ? 1 : 0); }
        internal static void SetLook(float value) { Look = value; PlayerPrefs.SetFloat("SeekLook", value); }
        internal static void SetInvert(bool value) { InvertY = value; PlayerPrefs.SetInt("SeekInvertY", value ? 1 : 0); }
        internal static void SetButtons(int value) { Buttons = value; PlayerPrefs.SetInt("SeekButtons", value); }
        internal static void SetHud(int value) { Hud = value; PlayerPrefs.SetInt("SeekHud", value); }
        internal static void SetQuality(int value) { Quality = value; PlayerPrefs.SetInt("SeekQuality", value); }
        internal static void SetOpacity(float value) { Opacity = value; PlayerPrefs.SetFloat("SeekHudOpacity", value); }
    }

    internal sealed class SeekSettingsView
    {
        private readonly GameObject root;
        private readonly RectTransform card;
        private readonly GameObject[] pages = new GameObject[3];
        private readonly Button[] tabs = new Button[3];
        private readonly GameObject guide;
        private readonly Func<bool> touchMode;
        private readonly Button invert, buttons;
        private readonly List<Action> refresh = new List<Action>();
        private GameObject picker;

        internal SeekSettingsView(Transform parent, Func<bool> touchMode, Action back, bool inGame, Action openDeveloper = null)
        {
            this.touchMode = touchMode;
            root = Stretch(parent, "Settings").gameObject;
            Paint((RectTransform)root.transform, inGame ? Color.clear : Shade, true);
            card = Card(root.transform, "SettingsCard", Vector2.zero, new Vector2(570, 416), worldLens: inGame);
            Title(card, "설정", new Vector2(0, 163), new Vector2(510, 48), 34);
            Copy(card, inGame ? "설정 중에도 라운드는 계속 진행돼요." : "소리, 조작, 화면을 설정하세요.",
                new Vector2(0, 127), new Vector2(510, 28));
            string[] names = { "사운드", "조작", "화면" };
            for (int i = 0; i < pages.Length; i++)
            {
                int index = i;
                pages[i] = Stretch(card, names[i] + "Page").gameObject;
                tabs[i] = Button(card, names[i], Center, new Vector2(-195 + 118 * i, 86), new Vector2(112, 42), () => ShowTab(index));
            }
            SliderRow(pages[0].transform, 32, "전체 음량", "게임 소리의 전체 크기", () => SeekPreferences.Volume, SeekPreferences.SetVolume);
            Switch(pages[0].transform, -34, "효과음", "변신과 전기충격 같은 효과음",
                () => SeekPreferences.Effects, SeekPreferences.SetEffects);
            SliderRow(pages[1].transform, 32, "시점 감도", "시점을 돌리는 속도", () => SeekPreferences.Look, SeekPreferences.SetLook);
            invert = Switch(pages[1].transform, -34, "시점 상하 반전", "위아래 시점 방향을 뒤집어요.",
                () => SeekPreferences.InvertY, SeekPreferences.SetInvert);
            string[] sizes = { "작게", "보통", "크게" };
            buttons = Pick(pages[1].transform, -34, "조작 버튼 크기", "화면에 표시되는 터치 버튼의 크기",
                sizes, () => SeekPreferences.Buttons, SeekPreferences.SetButtons);
            Choice(pages[1].transform, -100, "조작 안내", "이동과 역할별 조작을 확인하세요.", () => "보기", () =>
            {
                card.gameObject.SetActive(false);
                guide.SetActive(true);
            });
            Pick(pages[2].transform, 32, "그래픽 품질", "렌더링 해상도를 조절해요.",
                new[] { "낮음", "보통", "높음" }, () => SeekPreferences.Quality, SeekPreferences.SetQuality);
            Pick(pages[2].transform, -34, "HUD 크기", "라운드 상태 표시의 크기",
                sizes, () => SeekPreferences.Hud, SeekPreferences.SetHud);
            SliderRow(pages[2].transform, -100, "HUD 배경 불투명도", "값이 높을수록 배경이 짙어져요.",
                () => SeekPreferences.Opacity, SeekPreferences.SetOpacity);
            if (openDeveloper != null)
                Button(card, "개발 도구", Center, new Vector2(-175, -170), new Vector2(156, 44), () =>
                {
                    Close();
                    openDeveloper();
                });
            Button(card, inGame ? "← 게임 메뉴로" : "← 돌아가기", Center, new Vector2(156, -170), new Vector2(190, 48), () =>
            {
                Close();
                back();
            }, true);
            guide = BuildGuide(root.transform, () => { guide.SetActive(false); card.gameObject.SetActive(true); }, worldLens: inGame);
            Close();
        }

        internal void Open()
        {
            root.SetActive(true);
            card.gameObject.SetActive(true);
            guide.SetActive(false);
            foreach (var update in refresh) update();
            ShowTab(0);
        }

        internal void Close()
        {
            if (!root.activeSelf) return;
            if (picker != null) picker.SetActive(false);
            root.SetActive(false);
            PlayerPrefs.Save();
        }

        internal void Resize()
        {
            if (!root.activeInHierarchy) return;
            float scale = touchMode() ? 1.18f : 1;
            Fit(card, new Vector2(610, 456), scale);
            Fit((RectTransform)guide.transform, new Vector2(1000, 490), scale);
        }

        private void ShowTab(int index)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].SetActive(i == index);
                Emphasize(tabs[i], i == index);
            }
            invert.transform.parent.gameObject.SetActive(!touchMode());
            buttons.transform.parent.gameObject.SetActive(touchMode());
        }

        private static RectTransform Row(Transform parent, float y, string label, string description)
        {
            var row = Rect(parent, label, Center, new Vector2(0, y), new Vector2(510, 62));
            Title(row, label, new Vector2(-132, 10), new Vector2(245, 27), 18);
            Copy(row, description, new Vector2(-122, -15), new Vector2(265, 24), 15);
            Paint(Rect(row, "Divider", Center, new Vector2(0, -31), new Vector2(510, 1)), new Color(0, .16f, .14f, .18f));
            return row;
        }

        private Button Choice(Transform parent, float y, string label, string description, Func<string> read, Action change)
        {
            var row = Row(parent, y, label, description);
            Button button = null;
            button = Button(row, read(), Center, new Vector2(186, 0), new Vector2(126, 44), () =>
            {
                change();
                Caption(button, read());
            });
            refresh.Add(() => Caption(button, read()));
            return button;
        }

        private Button Switch(Transform parent, float y, string label, string description, Func<bool> read, Action<bool> change)
        {
            Button button = Choice(parent, y, label, description, () => read() ? "켜짐" : "꺼짐", () => change(!read()));
            var caption = button.GetComponentInChildren<Text>();
            caption.alignment = TextAnchor.MiddleRight;
            caption.rectTransform.sizeDelta = new Vector2(106, 42);
            var track = Panel(Rect(button.transform, "SwitchTrack", Center, new Vector2(-34, 0), new Vector2(42, 23)), Soft);
            var knob = Rect(track.transform, "SwitchKnob", Center, Vector2.zero, new Vector2(17, 17));
            Panel(knob, Color.white, circular: true);
            void UpdateSwitch()
            {
                bool enabled = read();
                track.color = enabled ? new Color32(60, 123, 81, 255) : new Color32(133, 157, 151, 255);
                knob.anchoredPosition = new Vector2(enabled ? 9 : -9, 0);
            }
            button.onClick.AddListener(UpdateSwitch);
            refresh.Add(UpdateSwitch);
            return button;
        }

        private Button Pick(Transform parent, float y, string label, string description, string[] options, Func<int> read, Action<int> change)
        {
            var row = Row(parent, y, label, description);
            var button = Button(row, "", Center, new Vector2(186, 0), new Vector2(126, 44),
                () => OpenPicker(y, options, read(), change));
            refresh.Add(() => Caption(button, options[read()] + "  ▾"));
            return button;
        }

        private void OpenPicker(float rowY, string[] options, int current, Action<int> change)
        {
            if (picker != null) UnityEngine.Object.Destroy(picker);
            var shield = Stretch(card, "OptionPicker");
            picker = shield.gameObject;
            var hit = Paint(shield, Color.clear, true);
            var dismiss = shield.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = hit;
            dismiss.onClick.AddListener(() => shield.gameObject.SetActive(false));
            var items = Rect(shield, "Options", Center, new Vector2(186, rowY - 68), new Vector2(132, 127));
            Panel(items, new Color32(225, 241, 229, 255), true);
            for (int i = 0; i < options.Length; i++)
            {
                int option = i;
                Button(items, options[i], Center, new Vector2(0, 40 - i * 40), new Vector2(120, 36), () =>
                {
                    change(option);
                    shield.gameObject.SetActive(false);
                    foreach (var update in refresh) update();
                }, i == current);
            }
        }

        private void SliderRow(Transform parent, float y, string label, string description, Func<float> read, Action<float> change)
        {
            var row = Row(parent, y, label, description);
            var rect = Rect(row, "Slider", Center, new Vector2(123, 0), new Vector2(148, 48));
            var hitArea = Paint(rect, Color.clear, true);
            var track = Rect(rect, "Track", Center, Vector2.zero, new Vector2(138, 8));
            Paint(track, new Color32(147, 177, 160, 255));
            var fill = Stretch(track, "Fill");
            Paint(fill, new Color32(62, 126, 84, 255));
            var handleArea = Rect(rect, "HandleArea", Center, Vector2.zero, new Vector2(138, 20));
            // Slider stretches its handle on the cross axis. Keep that axis at the knob's diameter.
            var handle = Rect(handleArea, "Handle", Center, Vector2.zero, new Vector2(20, 0));
            Panel(handle, Lime, circular: true);
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = hitArea;
            slider.fillRect = fill;
            slider.handleRect = handle;
            var display = Title(row, "", new Vector2(226, 0), new Vector2(54, 40), 16, TextAnchor.MiddleRight);
            refresh.Add(() =>
            {
                slider.SetValueWithoutNotify(read());
                display.text = $"{slider.value:P0}";
            });
            slider.onValueChanged.AddListener(value =>
            {
                change(value);
                display.text = $"{value:P0}";
            });
        }

        internal static GameObject BuildGuide(Transform parent, Action back, bool worldLens = false)
        {
            var guide = Card(parent, "GuideCard", Vector2.zero, new Vector2(948, 442), worldLens);
            Title(guide, "게임 방법", new Vector2(0, 166), new Vector2(878, 55), 36);
            Copy(guide, "참가 코드를 공유하고 모두 준비하세요. 술래는 배터리가 다 닳기 전에 도망자를 찾으세요.",
                new Vector2(0, 119), new Vector2(878, 34));
            GuideColumn(guide, -296, "기본 조작", "이동  ·  WASD / 왼쪽 스틱\n시점  ·  우클릭·드래그 / 오른쪽 드래그\n점프  ·  SPACE / 점프 버튼");
            GuideColumn(guide, 0, "도망자", "무작위 변신  ·  R\n정밀 복제  ·  E\n고정 / 해제  ·  Q");
            GuideColumn(guide, 296, "술래", "전기충격  ·  좌클릭\n확대  ·  Z 누르기\n터치 기기에서는 화면 버튼을 사용하세요.");
            Button(guide, "← 돌아가기", Center, new Vector2(326, -163), new Vector2(210, 52), () => back(), true);
            return guide.gameObject;
        }

        private static void GuideColumn(Transform parent, float x, string title, string description)
        {
            var column = Rect(parent, title, Center, new Vector2(x, -7), new Vector2(282, 198));
            Panel(column, Soft);
            Title(column, title, new Vector2(0, 61), new Vector2(246, 40), 26);
            Copy(column, description, new Vector2(0, -26), new Vector2(246, 116), 17);
        }
    }
}
