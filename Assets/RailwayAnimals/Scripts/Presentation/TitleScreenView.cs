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
        const float TapFeedbackLeadIn = 0.18f;
        GameBootstrap host;
        RectTransform safe;
        RawImage background, logo;
        TitleAtmosphereView atmosphere, logoGlints;
        Text prompt, fallbackTitle;
        float presentationTime, continueNotBefore;
        const float Tau = Mathf.PI * 2;
        UnityAction continueAction;
        bool inputArmed, applicationFocused = true, applicationPaused;
        int pressedPointer = NoPointer, readyAfterFrame, continueAfterFrame = -1;
        public float PresentationTime => presentationTime;

        public void Initialize(GameBootstrap owner, Font font, UnityAction onContinue)
        {
            host = owner;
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

            atmosphere = TitleAtmosphereView.Create(transform);
            atmosphere.enabled = background.texture != null;
            safe = MakeRect("Title safe area", transform);
            logo = MakeRect("Wooden title logo", safe).gameObject.AddComponent<RawImage>();
            logo.texture = Resources.Load<Texture2D>("Art/Title-Wooden-Logo-v1");
            logo.enabled = logo.texture != null;
            logo.raycastTarget = false;
            logoGlints = TitleAtmosphereView.Create(logo.transform, true);
            logoGlints.enabled = logo.texture != null;
            if (logo.texture == null)
            {
                fallbackTitle = MakeRect("Title fallback", safe).gameObject.AddComponent<Text>();
                NightHudTheme.StyleText(fallbackTitle, font, 54, TextAnchor.MiddleCenter, true);
                fallbackTitle.text = "기찻길\n동물들";
            }

            prompt = MakeRect("Touch to enter", safe).gameObject.AddComponent<Text>();
            NightHudTheme.StyleText(prompt, font, 30, TextAnchor.MiddleCenter, true);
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
            presentationTime = 0;
            ResetInput();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            Layout();
            AnimateTitle();
        }

        public void Hide()
        {
            ResetInput();
            gameObject.SetActive(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!inputArmed || applicationPaused || !applicationFocused || host.AdvertisingOverlayOpen || continueAfterFrame >= 0 ||
                eventData.button != PointerEventData.InputButton.Left || pressedPointer != NoPointer) return;
            pressedPointer = eventData.pointerId;
            continueNotBefore = presentationTime + TapFeedbackLeadIn;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!inputArmed || applicationPaused || !applicationFocused || host.AdvertisingOverlayOpen || continueAfterFrame >= 0 ||
                eventData.button != PointerEventData.InputButton.Left || eventData.pointerId != pressedPointer) return;
            inputArmed = false;
            pressedPointer = NoPointer;
            continueAfterFrame = Time.frameCount;
        }

        void LateUpdate()
        {
            if (!applicationPaused && applicationFocused && !host.AdvertisingOverlayOpen)
                presentationTime += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            Layout();
            AnimateTitle();
            if (applicationPaused || !applicationFocused || host.AdvertisingOverlayOpen) return;
            bool released = Input.touchCount == 0 && !Input.GetMouseButton(0);
            if (continueAfterFrame >= 0)
            {
                // Let the existing menu ripple expand briefly on the title, and
                // wait for release plus a later frame before showing the workshop.
                if (released && Time.frameCount > continueAfterFrame && presentationTime >= continueNotBefore)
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
            Rect area = host.ContentSafeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;

            // Fill the viewport without stretching the painting. Only the backdrop
            // crops on unusual aspect ratios; the logo and hint remain in the safe area.
            if (background.texture != null)
            {
                float viewAspect = (float)Screen.width / Screen.height;
                float artAspect = (float)background.texture.width / background.texture.height;
                background.uvRect = CalculateBackgroundUv(presentationTime, viewAspect, artAspect);
            }
            float logoAspect = logo.texture != null ? (float)logo.texture.width / logo.texture.height : 1.5f;
            float width = Mathf.Min(safe.rect.width * 0.86f, safe.rect.height * 0.30f * logoAspect);
            PlaceLogo(logo.rectTransform, width, width / logoAspect);
            if (fallbackTitle != null) PlaceLogo(fallbackTitle.rectTransform, width, width / logoAspect);
            prompt.rectTransform.anchoredPosition = new Vector2(0, safe.rect.height * 0.10f);
            prompt.rectTransform.sizeDelta = new Vector2(safe.rect.width * 0.84f, 48);
        }

        // Shared with the loading overlay so the same painting and its ambient
        // lights keep their position and animation phase across the first fade.
        public static Rect CalculateBackgroundUv(float time, float viewAspect, float artAspect)
        {
            float zoom = 1.025f + 0.015f * Mathf.Sin(time * Tau / 14f);
            float width = Mathf.Min(1, viewAspect / artAspect) / zoom;
            float height = Mathf.Min(1, artAspect / viewAspect) / zoom;
            float x = Mathf.Clamp((1 - width) * 0.5f + Mathf.Sin(time * Tau / 18f) * 0.006f, 0, 1 - width);
            float y = Mathf.Clamp((1 - height) * 0.5f + Mathf.Sin(time * Tau / 21f) * 0.003f, 0, 1 - height);
            return new Rect(x, y, width, height);
        }

        void PlaceLogo(RectTransform rect, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = Vector2.one * 0.5f;
            rect.anchoredPosition = new Vector2(0, -safe.rect.height * 0.04f - height * 0.5f);
            rect.sizeDelta = new Vector2(width, height);
        }

        void AnimateTitle()
        {
            if (safe == null || logo == null || prompt == null) return;
            // Local presentation time stops while hidden or unfocused and never
            // advances the simulation, changes Time.timeScale, or consumes input.
            float breath = 0.5f - 0.5f * Mathf.Cos(presentationTime * Tau / 4.2f);
            float scale = Mathf.Lerp(0.94f, 1.08f, breath);
            float angle = Mathf.Sin(presentationTime * Tau / 6.8f) * 1.3f;
            Vector2 drift = new Vector2(
                Mathf.Sin(presentationTime * Tau / 8f) * safe.rect.width / 180f,
                Mathf.Sin(presentationTime * Tau / 5.6f) * Mathf.Min(10f, safe.rect.height / 128f));
            AnimateLogo(logo.rectTransform, scale, angle, drift);
            if (fallbackTitle != null) AnimateLogo(fallbackTitle.rectTransform, scale, angle, drift);
            Color hint = NightHudTheme.Cream;
            hint.a = PromptVisibility(presentationTime);
            prompt.color = hint;
            atmosphere.Render(presentationTime, background.uvRect);
            logoGlints.Render(presentationTime, new Rect(0, 0, 1, 1));
        }

        static float PromptVisibility(float time)
        {
            // Hold, fade out, briefly disappear, then fade back in: a clear
            // invitation to tap, without a rapid flash or an input dead period.
            float phase = Mathf.Repeat(time, 1.4f);
            if (phase < 0.62f) return 1f;
            if (phase < 0.82f) return 1 - Mathf.SmoothStep(0, 1, (phase - 0.62f) / 0.20f);
            if (phase < 1.07f) return 0f;
            return Mathf.SmoothStep(0, 1, (phase - 1.07f) / 0.33f);
        }

        void AnimateLogo(RectTransform rect, float scale, float angle, Vector2 drift)
        {
            Vector2 size = rect.sizeDelta;
            if (size.x <= 0 || size.y <= 0) return;
            float radians = angle * Mathf.Deg2Rad;
            float cosine = Mathf.Abs(Mathf.Cos(radians)), sine = Mathf.Abs(Mathf.Sin(radians));
            float halfWidth = (size.x * cosine + size.y * sine) * scale * 0.5f;
            float halfHeight = (size.y * cosine + size.x * sine) * scale * 0.5f;
            float inset = Mathf.Min(safe.rect.width, safe.rect.height) * 0.02f;
            // Clamp the rotated, enlarged bounds, not just the unscaled center.
            float x = Mathf.Clamp(drift.x, -safe.rect.width * 0.5f + halfWidth + inset,
                safe.rect.width * 0.5f - halfWidth - inset);
            float y = Mathf.Clamp(-safe.rect.height * 0.04f - size.y * 0.5f + drift.y,
                -safe.rect.height + halfHeight + inset, -halfHeight - inset);
            rect.anchoredPosition = new Vector2(x, y);
            rect.localScale = Vector3.one * scale;
            rect.localRotation = Quaternion.Euler(0, 0, angle);
        }

        void ResetInput()
        {
            inputArmed = false;
            pressedPointer = NoPointer;
            continueAfterFrame = -1;
            continueNotBefore = 0;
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

