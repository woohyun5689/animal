using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RailwayAnimals
{
    public sealed class SoundSettingsView : MonoBehaviour
    {
        GameBootstrap host;
        Font font;
        NightHudTheme theme;
        RectTransform safe, card;
        Text muteLabel;
        Button privacyOptions;
        readonly Text[] values = new Text[3];
        readonly Button[] lower = new Button[3], raise = new Button[3];
        public void Initialize(GameBootstrap owner, Font koreanFont, NightHudTheme sharedTheme)
        {
            host = owner; font = koreanFont; theme = sharedTheme;
            var root = (RectTransform)transform;
            root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one; root.offsetMin = root.offsetMax = Vector2.zero;
            var blocker = gameObject.AddComponent<Image>(); blocker.color = NightHudTheme.Veil; blocker.raycastTarget = true;
            safe = MakeRect("Audio safe area", transform);
            card = MakeRect("Sound controls", safe);
            card.anchorMin = card.anchorMax = card.pivot = Vector2.one * 0.5f;
            card.sizeDelta = new Vector2(640, 740);
            var face = card.gameObject.AddComponent<Image>(); theme.PaintSurface(face, HudSurface.Panel); face.raycastTarget = false;
            MenuRevealView.Attach(card.gameObject);
            Label(card, "소리 설정", new Rect(28, 24, 450, 56), 32);
            Action("닫기", new Rect(524, 12, 88, 88), Hide);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                values[i] = Label(card, "", new Rect(28, 124 + i * 120, 344, 88), 26);
                lower[i] = Action("−", new Rect(400, 124 + i * 120, 88, 88), () => Adjust(index, -0.1f));
                raise[i] = Action("+", new Rect(504, 124 + i * 120, 88, 88), () => Adjust(index, 0.1f));
            }
            var mute = Action("", new Rect(28, 492, 584, 88), () => { host.ToggleAudioMute(); Refresh(); });
            muteLabel = mute.GetComponentInChildren<Text>();
            Label(card, "즉시 적용되고 다음 실행에도 유지됩니다", new Rect(28, 592, 584, 30), 19);
            Action("개인정보처리방침", new Rect(28, 632, 584, 80),
                () => Application.OpenURL("https://gichatgil-friends-privacy.woohyun5689.chatgpt.site/"));
            privacyOptions = Action("광고 개인정보 설정", new Rect(28, 728, 584, 80),
                () => host.Ads?.ShowPrivacyOptions());
            privacyOptions.gameObject.SetActive(false);
            Hide();
        }
        void Adjust(int index, float step)
        {
            var channel = (SoundChannel)index;
            host.SetAudioLevel(channel, Mathf.Round((host.AudioSettings.Level(channel) + step) * 100) / 100);
            Refresh();
        }
        void Refresh()
        {
            string[] names = { "배경음악", "효과음", "환경·기차 소리" };
            for (int i = 0; i < 3; i++)
            {
                float level = host.AudioSettings.Level((SoundChannel)i);
                values[i].text = names[i] + "\n" + Mathf.RoundToInt(level * 100) + "%";
                lower[i].interactable = level > 0; raise[i].interactable = level < 1;
            }
            muteLabel.text = host.AudioSettings.Muted ? "전체 음소거 중 · 소리 켜기" : "전체 음소거";
        }
        public void Show()
        {
            gameObject.SetActive(true); transform.SetAsLastSibling(); Refresh(); Layout();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        public void Hide()
        {
            gameObject.SetActive(false);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        void LateUpdate() { Layout(); }
        void Layout()
        {
            if (Screen.width <= 0 || Screen.height <= 0) return;
            bool privacyRequired = host.Ads != null && host.Ads.PrivacyOptionsRequired;
            privacyOptions.gameObject.SetActive(privacyRequired);
            privacyOptions.interactable = privacyRequired && !host.Ads.ExternalUiOpen;
            float cardHeight = privacyRequired ? 836 : 740;
            card.sizeDelta = new Vector2(640, cardHeight);
            Rect area = host.ContentSafeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            card.localScale = Vector3.one * Mathf.Max(0.01f, Mathf.Min(1, Mathf.Min((safe.rect.width - 32) / 640, (safe.rect.height - 32) / cardHeight)));
        }
        static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); return rect;
        }
        static void At(RectTransform rect, Rect area)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(area.x, -area.y); rect.sizeDelta = area.size;
        }
        Text Label(Transform parent, string value, Rect area, int size)
        {
            var text = MakeRect(value, parent).gameObject.AddComponent<Text>(); At(text.rectTransform, area);
            NightHudTheme.StyleText(text, font, size, TextAnchor.MiddleCenter, size >= 28); text.text = value; return text;
        }
        Button Action(string title, Rect area, UnityAction callback)
        {
            var image = MakeRect(title, card).gameObject.AddComponent<Image>(); At(image.rectTransform, area);
            theme.PaintSurface(image, HudSurface.Card); image.raycastTarget = true;
            var button = image.gameObject.AddComponent<Button>(); button.targetGraphic = image; NightHudTheme.StyleButton(button);
            button.onClick.AddListener(() => { callback(); host.PlayUiClick(); });
            Label(image.transform, title, new Rect(8, 8, area.width - 16, area.height - 16), 25);
            return button;
        }
    }
}
