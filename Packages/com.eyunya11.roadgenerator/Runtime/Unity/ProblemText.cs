using System;
using RoadGenerator.Core;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路網の問題を、人が読む文にする。</summary>
    public static class ProblemText
    {
        public static string For(NetworkProblem problem)
        {
            string where = problem.RoadId != 0 ? $"道路 {problem.RoadId}: "
                : problem.NodeId != 0 ? $"点 {problem.NodeId}: "
                : problem.CrossingId != 0 ? $"交わり {problem.CrossingId}: "
                : problem.CrosswalkId != 0 ? $"横断歩道 {problem.CrosswalkId}: " : "";
            return where + problem.Kind switch
            {
                NetworkProblemKind.NewerVersion =>
                    "新しい版のRoad Generatorで保存されています。このツールを更新するまで、表示も編集もできません",
                NetworkProblemKind.MissingNode => $"端の点 {problem.NodeId} がありません。表示できません",
                NetworkProblemKind.MissingType =>
                    "種類が見つからないか、種類の設定がおかしいため、代わりの種類で表示しています",
                NetworkProblemKind.InvalidNumber => "数値でない値があります",
                NetworkProblemKind.DuplicateId when problem.RoadId != 0 && problem.NodeId != 0 =>
                    "点と道路が同じ番号を使っています",
                NetworkProblemKind.DuplicateId => "同じ番号が2つ以上あります。先にあるものだけを使います",
                NetworkProblemKind.MissingHostRoad => "付いている道路がありません",
                NetworkProblemKind.MissingCrossingRoad => "交わる道路がないため、使っていません",
                NetworkProblemKind.CrossingOffRoad => "場所が道路の外にあるため、使っていません",
                NetworkProblemKind.MissingCrosswalkRoad => "道路がないため、使っていません",
                NetworkProblemKind.CrosswalkOffRoad => "場所が道路の外にあるため、使っていません",
                NetworkProblemKind.MissingJunctionPlace =>
                    "設備を手で変えた交差点が見つからないため、その変更を使っていません",
                _ => throw new ArgumentOutOfRangeException(nameof(problem), problem.Kind, null),
            };
        }
    }
}
