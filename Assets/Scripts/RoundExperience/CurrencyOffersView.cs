using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.RoundExperience
{
    public sealed class CurrencyOffersView : MonoBehaviour
    {
        [SerializeField] private StoreCatalog catalog;
        [SerializeField] private MainMenuController menu;
        [SerializeField] private PurchaseYG[] widgets;
        [SerializeField] private Button[] buttons;
        [SerializeField] private Text[] prices;

        private void Awake()
        {
            foreach (PurchaseYG widget in widgets)
                widget.enabled = false;
        }

        private void OnEnable()
        {
            catalog.Changed += Refresh;
            menu.ProgressUpdated += Refresh;
            YG2.onFocusWindowGame += FocusChanged;
            catalog.Refresh();
            Refresh();
        }

        private void OnDisable()
        {
            catalog.Changed -= Refresh;
            menu.ProgressUpdated -= Refresh;
            YG2.onFocusWindowGame -= FocusChanged;
        }

        private void FocusChanged(bool focused)
        {
            if (focused)
                catalog.Refresh();
        }

        private void Refresh()
        {
            for (int i = 0; i < widgets.Length; i++)
            {
                PurchaseYG widget = widgets[i];
                var product = catalog.Available(widget.id);
                buttons[i].interactable = product != null;
                prices[i].text = product != null ? product.price : catalog.UnavailableText(YG2.saves.langRu);
            }
        }
    }
}
