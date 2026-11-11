using UnityEngine;

namespace RailwayAnimals
{
    public enum TutorialStep { Wood, Ore, Plan, Builder, Depart, Supply, Craft, Build, Arrival }

    // Read-only guidance: observe real orders and transactions. Cancelling or
    // replacing an order brings back the relevant instruction instead of
    // leaving a latched checklist that the player can no longer complete.
    public static class TutorialGuide
    {
        public static TutorialStep Step(RailwaySimulation game)
        {
            if (game.RouteComplete) return TutorialStep.Arrival;
            if (game.DeliveredWood == 0 && !Gathering(game, Item.Wood)) return TutorialStep.Wood;
            if (game.DeliveredOre == 0 && !Gathering(game, Item.Ore)) return TutorialStep.Ore;
            if (game.Rails[game.Rails.Count - 1].cell != game.Config.destination) return TutorialStep.Plan;
            bool building = false;
            foreach (var animal in game.Animals) if (animal.Order == OrderKind.Build) building = true;
            if (!building) return TutorialStep.Builder;
            if (game.Phase == GamePhase.Ready) return TutorialStep.Depart;
            if (game.DeliveredWood == 0 || game.DeliveredOre == 0) return TutorialStep.Supply;
            if (game.CraftedRailCount == 0) return TutorialStep.Craft;
            return TutorialStep.Build;
        }

        static bool Gathering(RailwaySimulation game, Item kind)
        {
            foreach (var animal in game.Animals)
                if (animal.Order == OrderKind.Gather)
                    foreach (var node in game.Map.Nodes)
                        if (node.region == animal.Region && node.kind == kind &&
                            (node.amount > 0 || animal.CargoCount > 0)) return true;
            return false;
        }

        public static Vector2 Target(RailwaySimulation game)
        {
            var step = Step(game);
            if (step == TutorialStep.Wood || step == TutorialStep.Ore)
            {
                var kind = step == TutorialStep.Wood ? Item.Wood : Item.Ore;
                foreach (var node in game.Map.Nodes)
                    if (node.kind == kind && node.amount > 0) return node.cell;
            }
            if (step == TutorialStep.Plan) return game.Rails[game.Rails.Count - 1].cell + Vector2Int.right;
            if ((step == TutorialStep.Builder || step == TutorialStep.Build) && game.Frontier != null) return game.Frontier.cell;
            if (step == TutorialStep.Arrival) return game.Config.destination;
            return game.TrainPosition;
        }

        public static string Instruction(RailwaySimulation game, bool planning)
        {
            var step = Step(game);
            string heading = $"튜토리얼 {(int)step + 1}/9 · 정차 시간 제한 없음\n";
            if (game.Phase == GamePhase.Paused) return heading + "일시정지 중입니다.\n오른쪽 위 아이콘 → ‘계속하기’를 누르세요.";
            switch (step)
            {
                case TutorialStep.Wood:
                    return heading + (planning ? "‘계획 완료’를 눌러 주세요.\n" : "") + "비버 카드 → 나무를 눌러요. 비버는 벌목 효율 +20%!";
                case TutorialStep.Ore:
                    return heading + (planning ? "‘계획 완료’를 눌러 주세요.\n" : "") + "곰 카드 → 푸른 광석을 눌러요. 곰은 채광 효율 +20%!";
                case TutorialStep.Plan:
                    int planned = game.NewRailsBuilt + game.PendingCount;
                    return heading + (planning
                        ? $"선로 계획 {planned}/{game.Map.SuggestedNewRails}칸 · 금색 끝점 바로 오른쪽을 눌러요.\n다음 칸이 안 보이면 ‘목표 보기’를 누르세요."
                        : "‘레일 계획’을 누르면 다음 칸이 보여요.\n금색 끝점부터 역까지 오른쪽으로 이어요.");
                case TutorialStep.Builder:
                    return heading + (planning ? "‘계획 완료’를 누른 다음\n" : "") + "너구리 카드 → 청사진을 눌러요. 시공·정비 효율 +15%!";
                case TutorialStep.Depart:
                    return heading + "준비 끝! 오른쪽 위 아이콘 → 메뉴의 ‘출발’.\n채집·제작·시공이 함께 시작됩니다.";
                case TutorialStep.Supply:
                    return heading + "가방이 차면 기차에 자동 반납해요.\n목재와 광석이 모두 반납될 때까지 기다려요.";
                case TutorialStep.Craft:
                    return heading + $"목재 {game.Config.woodPerRail} + 광석 {game.Config.orePerRail} → 레일 1개!\n재료가 모이면 기차에서 자동으로 제작해요.";
                case TutorialStep.Build:
                    return heading + $"레일 시공 {game.NewRailsBuilt}/{game.Map.SuggestedNewRails}칸 · 수령과 시공은 자동이에요.\n재료가 부족하면 새 자원에 채집을 맡겨요.";
                default:
                    return heading + (game.TrainArrived ? "동물들이 승강장에 모두 모이면 성공이에요!" : "선로 완성! 아래 기차 배속 버튼을 써 보세요.\n기차와 친구들이 역에 도착하면 성공이에요!");
            }
        }
    }
}
