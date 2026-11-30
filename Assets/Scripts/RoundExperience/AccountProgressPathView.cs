using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.RoundExperience
{
    public sealed class AccountProgressPathView : MonoBehaviour
    {
        [Serializable]
        private sealed class Step
        {
            public RectTransform marker;
            public Image fill;
            public Text state;
            public Image emblem;
            public int level;
            public int skin = -1;
        }

        [SerializeField] private MainMenuController menu;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private Step[] steps;
        [SerializeField] private bool portrait;
        [SerializeField] private Sprite check, locked;
        private static readonly Color Current = new Color32(255, 221, 60, 255);
        private static readonly Color Acquired = new Color32(98, 236, 214, 255);
        private static readonly Color Future = new Color32(101, 83, 159, 255);
        private static readonly Color Past = new Color32(143, 118, 204, 255);

        private void OnEnable()
        {
            menu.ProgressUpdated += Refresh;
            Refresh();
            if (portrait && menu.TryCenterProgress())
                StartCoroutine(CenterGoal());
        }

        private void OnDisable() => menu.ProgressUpdated -= Refresh;

        private void Refresh()
        {
            var save = YG2.saves;
            bool ru = save.langRu;
            foreach (Step step in steps)
            {
                bool current = save.levelOfProgress == step.level;
                bool owned = step.skin >= 0 && SkinAcquisition.Owned(save, step.skin);
                bool equipped = owned && save.equipedMaterial == step.skin;
                step.fill.color = current ? Current : owned ? Acquired : step.level > save.levelOfProgress ? Future : Past;
                if (step.emblem != null)
                {
                    step.emblem.enabled = owned || step.level > save.levelOfProgress;
                    step.emblem.sprite = owned ? check : locked;
                    step.emblem.color = owned ? Acquired : Color.white;
                }
                if (owned)
                    step.state.text = equipped ? (ru ? "Надето" : "Equipped") : (ru ? "Получен" : "Owned");
                else if (step.skin >= 0)
                    step.state.text = step.level <= save.levelOfProgress
                        ? (ru ? "Можно забрать" : "Ready to claim")
                        : (ru ? $"С ур. {step.level}" : $"At Lv. {step.level}");
                else
                    step.state.text = current ? (ru ? "Ты здесь" : "You are here") : string.Empty;
            }
        }

        private IEnumerator CenterGoal()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (!isActiveAndEnabled)
                yield break;

            int targetSkin = SkinAcquisition.Next(YG2.saves);
            RectTransform target = null;
            foreach (Step step in steps)
            {
                if (targetSkin >= 0 ? step.skin == targetSkin : step.level == YG2.saves.levelOfProgress)
                {
                    target = step.marker;
                    break;
                }
            }

            float contentLength = scroll.content.rect.width * Mathf.Abs(scroll.content.localScale.x);
            float viewportLength = ((RectTransform)scroll.transform).rect.width;
            if (target == null || contentLength <= viewportLength)
                yield break;

            float center = scroll.content.InverseTransformPoint(target.TransformPoint(target.rect.center)).x;
            float offset = (center - scroll.content.rect.xMin) * Mathf.Abs(scroll.content.localScale.x) - viewportLength * .5f;
            scroll.horizontalNormalizedPosition = Mathf.Clamp01(offset / (contentLength - viewportLength));
        }
    }
}
