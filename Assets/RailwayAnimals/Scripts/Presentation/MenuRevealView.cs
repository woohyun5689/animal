using UnityEngine;

namespace RailwayAnimals
{
    // Fade only the page/card, never its opaque input blocker. Hit areas and
    // layout do not move, and no input or simulation state is changed.
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class MenuRevealView : MonoBehaviour
    {
        const float Duration = 0.26f;
        CanvasGroup group;
        float elapsed;
        bool applicationPaused, applicationFocused;

        public static void Attach(GameObject target)
        {
            if (target.GetComponent<MenuRevealView>() == null) target.AddComponent<MenuRevealView>();
        }

        void OnEnable()
        {
            group = GetComponent<CanvasGroup>();
            applicationFocused = Application.isFocused;
            elapsed = 0;
            group.alpha = 0.35f;
        }

        void Update()
        {
            if (elapsed >= Duration || applicationPaused || !applicationFocused) return;
            elapsed = Mathf.Min(Duration, elapsed + Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            float progress = elapsed / Duration;
            group.alpha = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Pow(1f - progress, 3));
        }

        void OnDisable() { if (group != null) group.alpha = 1f; }
        void OnApplicationPause(bool paused) { applicationPaused = paused; }
        void OnApplicationFocus(bool focused) { applicationFocused = focused; }
    }
}
