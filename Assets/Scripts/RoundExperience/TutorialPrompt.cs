using System;
using UnityEngine;
using UnityEngine.UI;

namespace Vodovorot.RoundExperience
{
    [Serializable]
    public sealed class TutorialPrompt
    {
        [SerializeField] private bool mobile;
        [SerializeField] private GameObject root, practiceBacking;
        [SerializeField] private Text label;
        [SerializeField] private Button skip;
        [SerializeField] private Text skipLabel;
        [SerializeField] private RectTransform boostCue, boostButton;
        [SerializeField] private RectTransform arrow;
        [SerializeField] private Text boostText;
        public bool Mobile => mobile;
        public Button Skip => skip;

        public void Show(bool visible, bool practice, bool ru)
        {
            root.SetActive(visible);
            if (!visible)
                return;

            practiceBacking.SetActive(practice);
            label.gameObject.SetActive(practice);
            skip.gameObject.SetActive(practice);
            boostCue.gameObject.SetActive(!practice);
            if (practice)
            {
                label.text = mobile
                    ? (ru ? "Тяни слева к отмеченному предмету" : "Drag on the left toward the marked object")
                    : (ru ? "Дойди до предмета — WASD или стрелки" : "Reach the marked object with WASD or arrows");
                skipLabel.text = ru ? "Пропустить" : "Skip";
                return;
            }

            boostText.text = mobile
                ? (ru ? "Удерживай буст" : "Hold Boost")
                : (ru ? "Удерживай Shift" : "Hold Shift");
            Vector2 direction = boostButton.position - arrow.position;
            arrow.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }
}
