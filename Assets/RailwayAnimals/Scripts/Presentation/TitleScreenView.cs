using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RailwayAnimals
{
    // Presentation-only entry screen. The whole illustration accepts a fresh tap;
    // there is no visible button or gameplay state change until the callback.
    public sealed class TitleScreenView : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
    {
        const int NoPointer = int.MinValue;
        RectTransform safe;
        RawImage background, logo;
        Text prompt, fallbackTitle;
        UnityAction continueAction;
        bool inputArmed, applicationFocused = true, applicationPaused;
        int pressedPointer = NoPointer, readyAfterFrame, continueAfterFrame = -1;

        public void Initialize(Font font, UnityAction onContinue)
        {
            continueAction = onContinue;
            Stretch((RectTransform)transform);
            var blocker = gameObject.AddComponent<Image>();
            blocker.color = NightHudTheme.Backdrop;
            blocker.raycastTarget = true;

            background = MakeRect("Starlight bridge background", transform).gameObject.AddComponent<RawImage>();
            Stretch(background.rectTransform);
            background.texture = Resources.Load<Texture2D>("Art/Title-Starlight-Background-v1");
            background.enabled = background.texture != null;
            background.raycastTarget = false;

            safe = MakeRect("Title safe area", transform);
            logo = MakeRect("Wooden title logo", safe).gameObject.AddComponent<RawImage>();
            logo.texture = Resources.Load<Texture2D>("Art/Title-Wooden-Logo-v1");
            logo.enabled = logo.texture != null;
            logo.raycastTarget = false;
            if (logo.texture == null)
            {
                fallbackTitle = MakeRect("Title fallback", safe).gameObject.AddComponent<Text>();
                NightHudTheme.StyleText(fallbackTitle, font, 54, TextAnchor.MiddleCenter, true);
                fallbackTitle.text = "기찻길\n동물들";
            }

            prompt = MakeRect("Touch to enter", safe).gameObject.AddComponent<Text>();
            NightHudTheme.StyleText(prompt, font, 28);
            prompt.text = "화면을 터치하세요";
            prompt.horizontalOverflow = HorizontalWrapMode.Overflow;
            prompt.verticalOverflow = VerticalWrapMode.Overflow;
            prompt.resizeTextMinSize = 20;
            prompt.rectTransform.anchorMin = prompt.rectTransform.anchorMax = new Vector2(0.5f, 0);
            prompt.rectTransform.pivot = new Vector2(0.5f, 0);
            Show();
        }

        public void Show()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            ResetInput();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Layout();
        }

        public void Hide()
        {
            ResetInput();
            gameObject.SetActive(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!inputArmed || applicationPaused || !applicationFocused || continueAfterFrame >= 0 ||
                eventData.button != PointerEventData.InputButton.Left || pressedPointer != NoPointer) return;
            pressedPointer = eventData.pointerId;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!inputArmed || applicationPaused || !applicationFocused || continueAfterFrame >= 0 ||
                eventData.button != PointerEventData.InputButton.Left || eventData.pointerId != pressedPointer) return;
            inputArmed = false;
            pressedPointer = NoPointer;
            continueAfterFrame = Time.frameCount;
        }

        void LateUpdate()
        {
            Layout();
            if (applicationPaused || !applicationFocused) return;
            bool released = Input.touchCount == 0 && !Input.GetMouseButton(0);
            if (continueAfterFrame >= 0)
            {
                // Wait until every finger is lifted and the EventSystem has finished
                // a later frame. The title tap cannot activate a newly shown menu.
                if (released && Time.frameCount > continueAfterFrame)
                {
                    continueAfterFrame = -1;
                    continueAction?.Invoke();
                }
                return;
            }
            if (released && Time.frameCount > readyAfterFrame)
            {
                pressedPointer = NoPointer;
                inputArmed = true;
            }
        }

        void Layout()
        {
            if (safe == null || Screen.width <= 0 || Screen.height <= 0) return;
            Rect area = Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            // Fill the viewport without stretching the painting. Only the backdrop
            // crops on unusual aspect ratios; the logo and hint remain in the safe area.
            if (background.texture != null)
            {
                float viewAspect = (float)Screen.width / Screen.height;
                float artAspect = (float)background.texture.width / background.texture.height;
                float uvWidth = Mathf.Min(1, viewAspect / artAspect);
                float uvHeight = Mathf.Min(1, artAspect / viewAspect);
                background.uvRect = new Rect((1 - uvWidth) * 0.5f, (1 - uvHeight) * 0.5f, uvWidth, uvHeight);
            }
            float logoAspect = logo.texture != null ? (float)logo.texture.width / logo.texture.height : 1.5f;
            float width = Mathf.Min(safe.rect.width * 0.88f, safe.rect.height * 0.30f * logoAspect);
            PlaceLogo(logo.rectTransform, width, width / logoAspect);
            if (fallbackTitle != null) PlaceLogo(fallbackTitle.rectTransform, width, width / logoAspect);
            prompt.rectTransform.anchoredPosition = new Vector2(0, safe.rect.height * 0.10f);
            prompt.rectTransform.sizeDelta = new Vector2(safe.rect.width * 0.84f, 48);
        }

        void PlaceLogo(RectTransform rect, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1);
            rect.anchoredPosition = new Vector2(0, -safe.rect.height * 0.04f);
            rect.sizeDelta = new Vector2(width, height);
        }

        void ResetInput()
        {
            inputArmed = false;
            pressedPointer = NoPointer;
            continueAfterFrame = -1;
            readyAfterFrame = Time.frameCount + 1;
        }

        void OnApplicationFocus(bool focused)
        {
            applicationFocused = focused;
            ResetInput();
        }

        void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
            ResetInput();
        }

        static RectTransform MakeRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}

