using UnityEngine;
using UnityEngine.UI;
using YG;
using Vodovorot.RoundExperience;
using Vodovorot.Stage2;

namespace Vodovorot.Turboefir
{
    /// <summary>Displays the committed capture before the existing reward values.</summary>
    public sealed class TurboRoundResult : MonoBehaviour
    {
        [SerializeField] private GamingManager round;
        [SerializeField] private Text caption, percent, context, status;
        [SerializeField] private Text routeText, rankText;
        [SerializeField] private LateRoundGoals route;

        private void OnEnable()
        {
            LeaderboardRoundService.Changed += RefreshRank;
            RefreshRank(null);
            bool ru = YG2.saves == null || YG2.saves.langRu;
            caption.text = ru ? "ПОГЛОЩЕНО" : "CAPTURED";
            percent.text = Vodovorot.RoundExperience.ProgressReadout.Capture(round.GetCapturePercent(), ru);
            string[] maps = ru
                ? new[] { "Городской Вайб", "Садовый Парк", "Средневековый Вайб" }
                : new[] { "City Vibe", "Garden Park", "Medieval Vibe" };
            context.text = maps[Mathf.Clamp(round.Stage2Map, 0, maps.Length - 1)];
            status.text = round.Stage2NaturalCompletion
                ? (ru ? "РАУНД ЗАВЕРШЁН" : "ROUND COMPLETE")
                : (ru ? "ДОСРОЧНОЕ ЗАВЕРШЕНИЕ" : "ENDED EARLY");
            if (routeText != null && route != null)
            {
                routeText.text = route.ResultSummary(ru);
                routeText.gameObject.SetActive(routeText.text.Length > 0);
            }
        }

        private void OnDisable() => LeaderboardRoundService.Changed -= RefreshRank;

        private void RefreshRank(LeaderboardRoundSnapshot _)
        {
            if (rankText == null)
                return;

            LeaderboardRoundSnapshot snapshot = LeaderboardRoundService.Current;
            bool improvement = snapshot != null && snapshot.roundId == round.Stage2RoundId && snapshot.improved &&
                snapshot.status == LeaderboardRoundStatus.Confirmed;
            rankText.gameObject.SetActive(improvement);
            if (improvement)
                rankText.text = YG2.saves.langRu
                    ? $"Рейтинг {snapshot.previousRank} → {snapshot.rank}"
                    : $"Rank {snapshot.previousRank} → {snapshot.rank}";
        }
    }
}
