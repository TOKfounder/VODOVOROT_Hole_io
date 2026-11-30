using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.RoundExperience
{
    public sealed class RoundHudView : MonoBehaviour
    {
        [SerializeField] private HoleParent player;
        [SerializeField] private GamingManager game;
        [SerializeField] private Text growthText;

        [SerializeField] private Image growthBacking;
        private float flashUntil;
        private Color normalText, normalBacking;
        private int firstAbsorptions;

        private void Awake()
        {
            if (growthText != null)
                normalText = growthText.color;
            if (growthBacking != null)
                normalBacking = growthBacking.color;
        }

        private void OnEnable()
        {
            if (player != null) player.GrowthProgressChanged += RefreshGrowth;
            if (game != null)
            {
                game.ProgressUpdated += Refresh;
                game.DirectPlayerAbsorbed += FlashGrowth;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (player != null) player.GrowthProgressChanged -= RefreshGrowth;
            if (game != null)
            {
                game.ProgressUpdated -= Refresh;
                game.DirectPlayerAbsorbed -= FlashGrowth;
            }
        }

        private void FlashGrowth(FallingObject item, int amount)
        {
            if (firstAbsorptions < 3 && amount > 0)
            {
                firstAbsorptions++;
                flashUntil = Time.time + .42f;
            }
        }

        private void LateUpdate()
        {
            if (growthText == null)
                return;
            float flash = Mathf.Clamp01((flashUntil - Time.time) / .2f);
            growthText.color = Color.Lerp(normalText, new Color32(122, 255, 215, 255), flash);
            if (growthBacking != null)
                growthBacking.color = Color.Lerp(normalBacking, new Color32(132, 143, 255, 255), flash * .7f);
        }

        private void RefreshGrowth(HoleParent changedPlayer) => Refresh();

        private void Refresh()
        {
            if (player == null || growthText == null || YG2.saves == null) return;
            growthText.enabled = game == null || !game.HasRoundEnded;
            growthText.text = ProgressReadout.Growth(player.currentLevel, player.PointsToNextSize, YG2.saves.langRu);
        }
    }
}
