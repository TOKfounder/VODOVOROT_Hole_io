using UnityEngine;
using UnityEngine.UI;
using Vodovorot.Stage3;
using YG;

namespace Vodovorot.Turboefir
{
    /// <summary>Updates the labels and artwork attached to one saved menu layout.</summary>
    public sealed class TurboMenuView : MonoBehaviour
    {
        [SerializeField] private Image brand;
        [SerializeField] private Sprite russianBrand, englishBrand;
        [SerializeField] private Text map, mode, diamonds, equippedName;
        [SerializeField] private Text[] mapNames, modeNames;
        [SerializeField] private Image[] mapCards, mapChecks;
        [SerializeField] private Sprite mapCard, selectedMapCard;
        [SerializeField] private HorizontalLayout3D shop;
        [SerializeField] private Image shopPortrait;
        [SerializeField] private Text shopName;
        [SerializeField] private Sprite[] skins;

        private int lastMap = -1, lastMode = -1, lastDiamonds = -1, lastEquipped = -1, lastShop = -1;
        private bool lastRussian;

        private void OnEnable()
        {
            lastMap = lastMode = lastDiamonds = lastEquipped = lastShop = -1;
            Refresh();
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            var profile = YG2.saves;
            if (profile == null)
                return;

            bool languageChanged = lastRussian != profile.langRu;
            lastRussian = profile.langRu;
            Sprite logo = lastRussian ? russianBrand : englishBrand;
            if (brand.sprite != logo)
                brand.sprite = logo;

            int mapIndex = Mathf.Clamp(profile.selectedMapID, 0, mapNames.Length - 1);
            if (lastMap != mapIndex || languageChanged || map.text != mapNames[mapIndex].text)
            {
                lastMap = mapIndex;
                map.text = mapNames[mapIndex].text;
                for (int index = 0; index < mapCards.Length; index++)
                {
                    bool selected = index == mapIndex;
                    mapCards[index].sprite = selected ? selectedMapCard : mapCard;
                    mapChecks[index].enabled = selected;
                }
            }

            int modeIndex = Mathf.Clamp(profile.chosenMode, 0, modeNames.Length - 1);
            if (lastMode != modeIndex || languageChanged || mode.text != modeNames[modeIndex].text)
            {
                lastMode = modeIndex;
                mode.text = modeNames[modeIndex].text;
            }

            if (lastDiamonds != profile.diamonds)
            {
                lastDiamonds = profile.diamonds;
                diamonds.text = Tool.ConvertText(lastDiamonds);
            }

            int equipped = Mathf.Clamp(profile.equipedMaterial, 0, skins.Length - 1);
            if (equipped != lastEquipped || languageChanged)
            {
                lastEquipped = equipped;
                equippedName.text = SkinName(equipped);
            }

            int selectedSkin = Mathf.Clamp(shop.ChosenLegacyIndex, 0, skins.Length - 1);
            if (selectedSkin != lastShop || languageChanged)
            {
                lastShop = selectedSkin;
                shopPortrait.sprite = skins[selectedSkin];
                shopName.text = SkinName(selectedSkin);
            }
        }

        private string SkinName(int index)
        {
            SkinVisualCatalog.Entry entry = SkinVisualCatalog.Load().GetByLegacyIndex(index);
            return (lastRussian ? entry.nameRu : entry.nameEn).Replace('\n', ' ');
        }
    }
}
