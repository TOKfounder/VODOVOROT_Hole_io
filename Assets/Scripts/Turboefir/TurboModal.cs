using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using YG;

namespace Vodovorot.Turboefir
{
    /// <summary>Keeps keyboard focus on the visible saved dialog and returns it to its caller.</summary>
    [DisallowMultipleComponent]
    public sealed class TurboModal : MonoBehaviour
    {
        [SerializeField] private Selectable firstControl;
        [SerializeField] private Button back;
        [SerializeField] private Selectable returnControl;
        [SerializeField] private CanvasGroup appearance;

        private static readonly List<TurboModal> Open = new List<TurboModal>();
        private static int cancelFrame;
        private readonly List<Selectable> controls = new List<Selectable>();
        private GameObject opener;
        private int enteredFrame, canvasOrder;
        private float enteredTime;

        public static bool HasOpenDialog => Top != null;

        private static TurboModal Top
        {
            get
            {
                TurboModal top = null;
                int highestOrder = int.MinValue;
                foreach (TurboModal item in Open)
                {
                    if (!item || !item.isActiveAndEnabled)
                        continue;
                    int order = item.canvasOrder;
                    if (order >= highestOrder)
                    {
                        top = item;
                        highestOrder = order;
                    }
                }
                return top;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOpen()
        {
            Open.Clear();
            cancelFrame = -1;
        }

        private void OnEnable()
        {
            EventSystem events = EventSystem.current;
            opener = events ? events.currentSelectedGameObject : null;
            enteredFrame = Time.frameCount;
            enteredTime = Time.unscaledTime;
            Canvas canvas = GetComponentInParent<Canvas>();
            canvasOrder = canvas ? canvas.rootCanvas.sortingOrder : 0;
            Open.Add(this);
            controls.Clear();
            GetComponentsInChildren(true, controls);
            if (appearance)
                appearance.alpha = .88f;
        }

        private void OnDisable()
        {
            TurboModal top = Top;
            bool wasTop = top == this || !top || top.canvasOrder < canvasOrder ||
                (top.canvasOrder == canvasOrder && Open.IndexOf(top) < Open.IndexOf(this));
            Open.Remove(this);
            if (appearance)
            {
                appearance.alpha = 1f;
                appearance.interactable = true;
            }
            EventSystem events = EventSystem.current;
            if (!events || (!wasTop && Top != null))
                return;
            if (Usable(opener ? opener.GetComponent<Selectable>() : null))
                events.SetSelectedGameObject(opener);
            else if (Usable(returnControl))
                events.SetSelectedGameObject(returnControl.gameObject);
        }

        private void Update()
        {
            if (appearance && appearance.alpha < 1f)
                appearance.alpha = Mathf.Lerp(.88f, 1f, (Time.unscaledTime - enteredTime) / .12f);

            bool canInteract = Top == this && !YG2.nowAdsShow && !YG2.isPauseGame;
            if (appearance && appearance.interactable != canInteract)
                appearance.interactable = canInteract;
            EventSystem events = EventSystem.current;
            if (!events || !canInteract || Time.frameCount == enteredFrame)
                return;

            GameObject current = events.currentSelectedGameObject;
            Selectable selected = current ? current.GetComponent<Selectable>() : null;
            if (selected is InputField field && field.isFocused)
                return;

            if (back && back.isActiveAndEnabled && back.IsInteractable() && cancelFrame != Time.frameCount && Input.GetKeyDown(KeyCode.Escape))
            {
                cancelFrame = Time.frameCount;
                back.onClick.Invoke();
                return;
            }

            int index = controls.IndexOf(selected);
            bool tab = Input.GetKeyDown(KeyCode.Tab);
            if (index >= 0 && Usable(selected) && !tab)
                return;
            if (!tab && Usable(firstControl))
            {
                if (index >= 0 || Time.frameCount == enteredFrame + 1 || current != null)
                    events.SetSelectedGameObject(firstControl.gameObject);
                return;
            }

            int direction = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1;
            if (index < 0 && direction < 0)
                index = 0;
            for (int step = 0; step < controls.Count; step++)
            {
                index = (index + direction + controls.Count) % controls.Count;
                if (Usable(controls[index]))
                {
                    events.SetSelectedGameObject(controls[index].gameObject);
                    break;
                }
            }
        }

        private static bool Usable(Selectable control) =>
            control && control.isActiveAndEnabled && control.IsInteractable();
    }
}
