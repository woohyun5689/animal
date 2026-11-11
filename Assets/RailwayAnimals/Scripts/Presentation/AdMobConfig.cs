using UnityEngine;

namespace RailwayAnimals
{
    [CreateAssetMenu(menuName = "기찻길 동물들/광고 설정")]
    public sealed class AdMobConfig : ScriptableObject
    {
        [Header("모든 화면 하단 배너")]
        public bool bannerEnabled = true;
        [Tooltip("Android 앱 ID는 Assets > Google Mobile Ads > Settings에 별도로 저장됩니다.")]
        public string androidBannerAdUnitId = "ca-app-pub-4920604043815237/4522133622";
        [Header("2~5판 완료 간격의 전면 광고")]
        [Tooltip("처음과 표시 후마다 2~5판 중 무작위 간격을 정합니다. 완료한 판 수는 앱을 다시 실행해도 이어집니다.")]
        public bool interstitialEnabled = true;
        public string androidInterstitialAdUnitId = "ca-app-pub-4920604043815237/5618933730";
        [Header("결과창에서 선택하는 추가 보상 광고")]
        public bool rewardedEnabled = true;
        public string androidRewardedAdUnitId = "ca-app-pub-4920604043815237/9221896155";
        [Header("개발 중 확인")]
        [Tooltip("개인 APK와 비공개 Play 번들은 항상 Google 테스트 광고를 요청합니다. 정식 출시용 번들에서 실제 광고를 사용하려면 이 설정도 꺼야 합니다.")]
        public bool useTestAds = true;
        [Tooltip("에디터에서는 배너·전면·보상형 광고를 미리보기로 표시합니다. 보상형 미리보기를 완료하면 현재 에디터 저장 데이터에 추가 재화를 지급합니다.")]
        public bool previewInEditor = true;

#if RAILWAY_PRODUCTION_ADS
        public bool UseTestAds => useTestAds || Application.isEditor || Debug.isDebugBuild;
#else
        public bool UseTestAds => true;
#endif
    }
}
