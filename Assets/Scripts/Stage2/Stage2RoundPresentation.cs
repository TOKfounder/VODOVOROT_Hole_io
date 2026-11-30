using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using Vodovorot.Stage3;

namespace Vodovorot.Stage2
{
    /// <summary>Additional actions on the existing results, without replacing its rewards or ad buttons.</summary>
    public sealed class Stage2RoundPresentation : MonoBehaviour
    {
        private GamingManager match;
        private EndGameController results;
        private bool initialized;
        [SerializeField] private RectTransform actionBar;
        [SerializeField] private Button rankingButton;
        [SerializeField] private Button shareButton;
        [SerializeField] private Button menuButton;
        public bool HasAuthoredActions => actionBar != null && rankingButton != null && shareButton != null;

        public static void Install(EndGameController results, GamingManager gamingManager)
        {
            RoundResultsVisualStyle.Apply(results, gamingManager);
            var presentation = results.GetComponent<Stage2RoundPresentation>();
            if (presentation == null) presentation = results.gameObject.AddComponent<Stage2RoundPresentation>();
            presentation.match = gamingManager;
            presentation.results = results;
            if (!presentation.initialized) presentation.StartCoroutine(presentation.Present());
        }

        private IEnumerator Present()
        {
            initialized = true;
            yield return null; // The original results have finished settling their base reward.
            var parent = transform as RectTransform;
            if (parent == null || match == null) yield break;

            if (!HasAuthoredActions)
            {
                Debug.LogError("Round results require their saved action bar and buttons.");
                yield break;
            }
            rankingButton.onClick.AddListener(OpenRanking);
            shareButton.onClick.AddListener(Share);

            LeaderboardRoundPanel.ShareRequested += Share;
            if (menuButton != null)
                menuButton.onClick.AddListener(ReturnToMenu);
            LayoutActions();
        }

        private void LateUpdate() => LayoutActions();

        private void LayoutActions()
        {
            if (actionBar == null) return;
            bool ru = YG.YG2.saves == null || YG.YG2.saves.langRu;
            rankingButton.GetComponentInChildren<Text>(true).text = ru ? "Рейтинг" : "Ranking";
            shareButton.GetComponentInChildren<Text>(true).text = ru ? "Поделиться" : "Share";
            if (menuButton != null)
                menuButton.GetComponentInChildren<Text>(true).text = ru ? "В меню" : "To menu";
            // Native saved layout groups own all geometry. They wrap columns in
            // Canvas units; no per-element screen/DPR conversion runs here.
        }

        private void OpenRanking()
        {
            if (match != null)
                LeaderboardRoundPanel.Show(match.Stage2RoundId, match.IsStage2RankRewardEligible);
        }

        private void ReturnToMenu() => VodovorotGameManager.Instance?.ReturnToMenu();

        private void Share() { if (match != null) AchievementCard.Show(match); }

        private void OnDestroy()
        {
            LeaderboardRoundPanel.ShareRequested -= Share;
            if (rankingButton != null) rankingButton.onClick.RemoveListener(OpenRanking);
            if (shareButton != null) shareButton.onClick.RemoveListener(Share);
            if (menuButton != null) menuButton.onClick.RemoveListener(ReturnToMenu);
        }
    }
}
