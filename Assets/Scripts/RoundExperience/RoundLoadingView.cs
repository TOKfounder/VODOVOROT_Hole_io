using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using YG;

namespace Vodovorot.RoundExperience
{
    public sealed class RoundLoadingView : MonoBehaviour
    {
        [SerializeField] private Text message, counter;
        [SerializeField] private Image fill;
        [SerializeField] private Button retry, back;
        [SerializeField] private Text retryText, backText;

        public void SetProgress(float progress)
        {
            bool ru = YG2.saves == null || YG2.saves.langRu;
            message.text = ru ? "Загружаем карту" : "Loading map";
            counter.text = Mathf.RoundToInt(progress * 100f) + "%";
            counter.gameObject.SetActive(true);
            fill.fillAmount = progress;
            fill.transform.parent.gameObject.SetActive(true);
            retry.gameObject.SetActive(false);
            back.gameObject.SetActive(false);
        }

        public void SetFailed(UnityAction tryAgain, UnityAction dismiss)
        {
            bool ru = YG2.saves == null || YG2.saves.langRu;
            message.text = ru ? "Карта не загрузилась" : "The map couldn't load";
            counter.gameObject.SetActive(false);
            fill.transform.parent.gameObject.SetActive(false);
            retryText.text = ru ? "Повторить" : "Retry";
            backText.text = ru ? "Назад" : "Back";
            retry.onClick.RemoveAllListeners();
            back.onClick.RemoveAllListeners();
            retry.onClick.AddListener(tryAgain);
            back.onClick.AddListener(dismiss);
            retry.gameObject.SetActive(true);
            back.gameObject.SetActive(true);
        }
    }
}
