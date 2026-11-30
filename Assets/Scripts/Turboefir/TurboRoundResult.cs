using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.Turboefir
{
    /// <summary>Displays the committed capture before the existing reward values.</summary>
    public sealed class TurboRoundResult : MonoBehaviour
    {
        [SerializeField] private GamingManager round;
        [SerializeField] private Text caption, percent, context, status;

        private void OnEnable()
        {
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
        }
    }
}
