using UnityEngine;
using UnityEngine.UI;

namespace RailwayAnimals
{
    public static class JourneyProgressText
    {
        public static string Best(StageRecord record, bool tutorial) => record == null ?
            "완주하면 첫 기록이 저장돼요" : tutorial ?
            $"연습 기록 · 레일 {record.fewestRails}칸 · 충돌 {record.fewestCollisions}회" :
            $"최고 여유 {record.mostStopRemaining:0.0}초 · 최단 {record.fewestRails}칸 · 도전 {record.ChallengeCount}/3";

        public static string Challenge(int index) => index == 0 ? "무사 운행 · 충돌 없이 완주" :
            index == 1 ? "여유 도착 · 정차 여유 절반 이상 남기기" : "나만의 지름길 · 이전 최단 레일 수 이하로 재완주";

        public static string Result(GameBootstrap host)
        {
            var change = host.LastRecordUpdate;
            string caption = change.First ? "첫 완주 기록 저장" :
                change.MoreSpareTime || change.ShorterRoute || change.FewerCollisions ? "개인 최고 기록 갱신!" : "완주 기록 저장";
            string earned = "";
            for (int i = 0; i < 3; i++)
                if ((change.NewChallenges & (1 << i)) != 0)
                    earned += (earned.Length == 0 ? "새 도전 달성 · " : " / ") +
                        (i == 0 ? "무사 운행" : i == 1 ? "여유 도착" : "나만의 지름길");
            return caption + "\n" + Best(host.StageRecord(host.StageNumber), host.StageNumber == 1) +
                "\n" + (earned.Length > 0 ? earned : host.StageNumber == 1 ? "선택 도전은 2단계부터 열려요" : "단계 지도에서 기록·도전을 확인하세요");
        }
    }

    // Chapter identity uses existing art and small native decorations.
    public static class JourneyChapterArt
    {
        static readonly Color[] Colors = {
            new Color32(112, 225, 182, 255), new Color32(247, 193, 105, 255),
            new Color32(131, 195, 237, 255), new Color32(191, 160, 237, 255),
            new Color32(243, 155, 121, 255), new Color32(247, 220, 146, 255)
        };
        public static Color Accent(int stage) => Colors[Mathf.Clamp((stage - 1) / 10, 0, Colors.Length - 1)];
    }

    // A short station arrival inside the result card; never moves simulation objects.
    public sealed class JourneyArrivalView : MonoBehaviour
    {
        RectTransform train;
        readonly RectTransform[] crew = new RectTransform[3];
        float elapsed;
        bool focused = true, paused;
        public void Initialize(Color accent)
        {
            var rail = new GameObject("Arrival rail", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            rail.transform.SetParent(transform, false); rail.color = accent; rail.raycastTarget = false;
            rail.rectTransform.anchorMin = new Vector2(0.05f, 0.14f); rail.rectTransform.anchorMax = new Vector2(0.95f, 0.14f);
            rail.rectTransform.sizeDelta = new Vector2(0, 3); rail.rectTransform.anchoredPosition = Vector2.zero;
            AddArt("Station", GameArt.Get(GameSprite.Station), new Vector2(0.82f, 0.55f), new Vector2(104, 88));
            train = AddArt("Arriving train", GameArt.Get(GameSprite.Locomotive), new Vector2(0.28f, 0.48f), new Vector2(120, 72));
            for (int i = 0; i < crew.Length; i++)
                crew[i] = AddArt("Celebrating friend", GameArt.Animal(i), new Vector2(0.48f + i * 0.10f, 0.44f), new Vector2(48, 64));
        }
        RectTransform AddArt(string name, Sprite sprite, Vector2 anchor, Vector2 size)
        {
            var art = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            art.transform.SetParent(transform, false); art.sprite = sprite; art.preserveAspect = true; art.raycastTarget = false;
            art.rectTransform.anchorMin = art.rectTransform.anchorMax = anchor;
            art.rectTransform.sizeDelta = size; art.rectTransform.anchoredPosition = Vector2.zero;
            return art.rectTransform;
        }
        void OnEnable() { elapsed = 0; Pose(); }
        void Update()
        {
            if (!focused || paused) return;
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f); Pose();
        }
        void Pose()
        {
            if (train == null) return;
            train.anchoredPosition = new Vector2(Mathf.Lerp(-120, 0, Mathf.SmoothStep(0, 1, elapsed / 1.8f)), 0);
            for (int i = 0; i < crew.Length; i++)
                crew[i].anchoredPosition = new Vector2(0, elapsed < 4f ? Mathf.Max(0, Mathf.Sin((elapsed - i * 0.14f) * 6)) * 8 : 0);
        }
        void OnApplicationFocus(bool value) { focused = value; }
        void OnApplicationPause(bool value) { paused = value; }
    }
}
