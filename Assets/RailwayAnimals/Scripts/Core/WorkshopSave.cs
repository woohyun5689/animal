using System;
using UnityEngine;

namespace RailwayAnimals
{
    public static class WorkshopSave
    {
        // Keep the original storage key so existing players retain their progress.
        const string Key = "RailwayAnimals.Workshop.v1";

        public static WorkshopProgress Load()
        {
            WorkshopProgress result = null;
            if (PlayerPrefs.HasKey(Key))
            {
                try { result = JsonUtility.FromJson<WorkshopProgress>(PlayerPrefs.GetString(Key)); }
                catch (ArgumentException) { Debug.LogWarning("정비소 저장 정보를 읽지 못해 기본 상태로 시작합니다."); }
            }
            bool migrate = result != null && result.version < WorkshopProgress.CurrentVersion;
            if (result == null) result = new WorkshopProgress();
            result.Normalize();
            if (migrate) Save(result);
            return result;
        }

        public static void Save(WorkshopProgress progress)
        {
            // A single record keeps payment, upgrade, equipment and reward stamps together.
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(progress));
            PlayerPrefs.Save();
        }
    }
}
