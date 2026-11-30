using System;
using UnityEngine;
using UnityEngine.UI;
using Vodovorot.Stage2;

namespace Vodovorot.Turboefir
{
    /// <summary>Fills the text and image slots of the saved export and preview template.</summary>
    public sealed class TurboAchievementArtwork : MonoBehaviour
    {
        [SerializeField] private Image brand;
        [SerializeField] private Sprite russianBrand, englishBrand;
        [SerializeField] private Text subtitle, skin, result, map, mode, rank, link;
        [SerializeField] private RawImage portrait;
        [SerializeField] private Texture2D[] skinPortraits;

        private static TurboAchievementArtwork template;
        public static TurboAchievementArtwork Template
        {
            get
            {
                if (template == null)
                    template = Resources.Load<TurboAchievementArtwork>("Turboefir/AchievementArtwork");
                if (!template)
                    throw new InvalidOperationException("The saved Turboefir achievement artwork is missing.");
                return template;
            }
        }

        public Texture2D PortraitFor(int index) => skinPortraits[Mathf.Clamp(index, 0, skinPortraits.Length - 1)];

        public void Bind(AchievementCard.CardData data, Texture2D image)
        {
            brand.sprite = data.ru ? russianBrand : englishBrand;
            subtitle.text = data.ru ? "МОЁ ДОСТИЖЕНИЕ" : "MY ACHIEVEMENT";
            portrait.texture = image;
            skin.text = (data.skin ?? "").Replace('\n', ' ').Replace('\r', ' ');
            result.text = data.percent;
            map.text = data.map;
            mode.text = data.mode;
            rank.text = data.rank > 0
                ? ((data.ru ? "Место в рейтинге: #" : "Global rank: #") + data.rank)
                : (data.ru ? "Расту с каждой игрой!" : "Growing with every game!");
            link.text = data.url;
        }
    }
}
