using System;
using UnityEngine;

namespace RailwayAnimals
{
    public static class CampaignSave
    {
        const string Key = "RailwayAnimals.Campaign.v2.Completion";
        const string LegacyKey = "RailwayAnimals.Campaign.v1.Cleared";

        public static CampaignProgress Load()
        {
            if (PlayerPrefs.HasKey(Key))
            {
                try
                {
                    var saved = JsonUtility.FromJson<CampaignProgress>(PlayerPrefs.GetString(Key));
                    if (saved != null && saved.cleared != null)
                    {
                        saved.Normalize();
                        return saved;
                    }
                }
                catch (ArgumentException) { }
                Debug.LogWarning("단계별 완료 기록을 읽지 못해 이전 완료 기록을 불러옵니다.");
            }
            var progress = CampaignProgress.FromLegacy(PlayerPrefs.GetInt(LegacyKey, 0));
            if (PlayerPrefs.HasKey(LegacyKey)) Save(progress);
            return progress;
        }

        public static void Save(CampaignProgress progress)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
        }
    }
}
