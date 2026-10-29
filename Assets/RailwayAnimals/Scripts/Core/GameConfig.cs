using System;
using UnityEngine;

namespace RailwayAnimals
{
    public enum AnimalSpecialty { None = 0, Lumberjack = 1, Miner = 2, Engineer = 3 }

    public static class AnimalSpecialties
    {
        public const float GatheringBonus = 0.20f, EngineeringBonus = 0.15f;
        public static string Description(AnimalSpecialty specialty) => specialty == AnimalSpecialty.Lumberjack ?
            "벌목 효율 +20%" : specialty == AnimalSpecialty.Miner ? "광석 채집 효율 +20%" :
            specialty == AnimalSpecialty.Engineer ? "시공·정비 효율 +15%" : "모든 작업 가능";
    }

    [Serializable]
    public sealed class AnimalDefinition
    {
        public string displayName;
        public AnimalSpecialty specialty;
        public Color color;
        public float speed = 3f;
        public float workMultiplier = 1f;
        public int resourceCapacity = 6;
        public int railCapacity = 3;
        public float GatherMultiplier(Item item) => workMultiplier *
            ((specialty == AnimalSpecialty.Lumberjack && item == Item.Wood) ||
             (specialty == AnimalSpecialty.Miner && item == Item.Ore) ? 1f + AnimalSpecialties.GatheringBonus : 1f);
        public float BuildMultiplier => workMultiplier *
            (specialty == AnimalSpecialty.Engineer ? 1f + AnimalSpecialties.EngineeringBonus : 1f);
        public float RepairMultiplier => BuildMultiplier;
        public AnimalDefinition(string name, Color tint, AnimalSpecialty trait = AnimalSpecialty.None)
        { displayName = name; color = tint; specialty = trait; }
    }

    [CreateAssetMenu(menuName = "Railway Animals/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        // Assigned only on the runtime campaign copy; zero retains sandbox maps.
        [System.NonSerialized] public int campaignStage;
        // Applied from the workshop to the fresh runtime copy only.
        [System.NonSerialized] public int railBonusPerCraft;
        public bool IsTutorial => campaignStage == 1;
        [Header("Map")]
        public int width = 48;
        public int height = 24;
        public int initialTrackCells = 8;
        public Vector2Int start = new Vector2Int(4, 12);
        public Vector2Int destination = new Vector2Int(44, 12);
        // Keep the final two segments parallel to the platform, heading right.
        public Vector2Int StationEntry => destination + Vector2Int.left * 2;
        public bool IsStationApproach(Vector2Int cell) =>
            cell.y == destination.y && cell.x >= StationEntry.x && cell.x <= destination.x;
        public int CrewCount => Mathf.Min(4, animals.Length);
        public int PlatformLeft => destination.x - 1;
        public int PlatformRight => destination.x + Mathf.Max(1, CrewCount / 2);
        public Vector2 PlatformCenter => new Vector2((PlatformLeft + PlatformRight) * 0.5f, destination.y + 0.85f);
        public float PlatformWidth => PlatformRight - PlatformLeft + 1.2f;
        public Vector2Int StationAssemblySlot(int index) =>
            destination + new Vector2Int(index - Mathf.Max(0, CrewCount - 1) / 2, 1);
        public bool IsStationPlatform(Vector2Int cell) =>
            cell.y == destination.y + 1 && cell.x >= PlatformLeft && cell.x <= PlatformRight;
        [Header("Random Rocks")]
        [Tooltip("매 지도에서 추첨할 바위 밀도의 하한입니다. 바위 개수 상한은 없습니다.")]
        [Range(0f, 1f)] public float minRockDensity = 0.18f;
        [Tooltip("매 지도에서 추첨할 바위 밀도의 상한입니다. 통로와 자원 접근을 막는 후보는 제외합니다.")]
        [Range(0f, 1f)] public float maxRockDensity = 0.32f;
        [Header("Economy")]
        public int initialWood = 2;
        public int initialOre = 2;
        public int initialRails = 3;
        public int woodPerRail = 1;
        public int orePerRail = 1;
        public int railStockTarget = 6;
        public float woodGatherSeconds = 1.7f;
        public float oreGatherSeconds = 1.9f;
        public float craftSeconds = 2.4f;
        public float buildSeconds = 1.5f;
        public int nodeAmount = 4;
        [Header("Train")]
        public float trainSpeed = 0.46f;
        [Tooltip("목적지까지 시공 완료 후 버튼으로 켜는 기차 배속입니다.")]
        [Min(1f)] public float completedRouteSpeedMultiplier = 5f;
        public float stopAllowance = 14f;
        public float warningSeconds = 15f;
        public float interactionDistance = 1.25f;
        [Min(0.1f)] public float trainCollisionStunSeconds = 5f;
        [Tooltip("기관차 중심에서 앞 범퍼까지의 거리입니다.")]
        [Min(0f)] public float trainCollisionFrontOffset = 0.8f;
        [Tooltip("앞 범퍼 충돌 판정의 좌우 반폭입니다. 뒤와 옆면은 스턴을 주지 않습니다.")]
        [Range(0.1f, 0.75f)] public float trainCollisionRadius = 0.5f;
        [Header("Journey incidents (campaign stage 2+)")]
        public bool journeyIncidentsEnabled = true;
        [Tooltip("첫 제작기 이상 예고가 가능해지는 운행 시간입니다. 낙석은 별도 시작 시간을 사용합니다.")]
        [Min(1f)] public float firstIncidentSeconds = 60f;
        [Tooltip("제작기 이상에만 적용하는 예고 시간입니다. 낙석은 사전 예고 없이 바로 떨어집니다.")]
        [Min(6f)] public float incidentWarningSeconds = 12f;
        [Tooltip("모든 돌발 상황이 끝난 뒤 다음 상황까지 확보하는 최소 휴식 시간입니다.")]
        [Min(10f)] public float incidentIntervalSeconds = 32f;
        [Min(0.5f)] public float incidentWorkSeconds = 5f;
        [Tooltip("제작기 예방 정비 또는 수리 완료 후 다음 제작기 이상 예고까지의 최소 간격입니다.")]
        [Min(30f)] public float craftJamIntervalSeconds = 120f;
        [Header("Rockfalls beside existing rocks (campaign stage 3+)")]
        [Min(0)] public int maxRockfallsPerStage = 2;
        [Min(1f)] public float firstRockfallSeconds = 60f;
        [Tooltip("낙석을 정리하거나 우회한 뒤 다음 낙석 발생까지의 최소 간격입니다.")]
        [Min(30f)] public float rockfallIntervalSeconds = 90f;
        [Header("Input")]
        public float dragThreshold = 12f;
        public float cameraSize = 8.5f;
        [Min(8f)] public float portraitVisibleColumns = 14f;
        [Header("Crew (up to four)")]
        public AnimalDefinition[] animals = {
            new AnimalDefinition("비버", new Color(0.72f, 0.43f, 0.23f), AnimalSpecialty.Lumberjack),
            new AnimalDefinition("곰", new Color(0.87f, 0.66f, 0.37f), AnimalSpecialty.Miner),
            new AnimalDefinition("너구리", new Color(0.57f, 0.66f, 0.72f), AnimalSpecialty.Engineer)
        };
    }
}
