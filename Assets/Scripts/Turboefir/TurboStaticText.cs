using UnityEngine;
using UnityEngine.UI;
using YG;

namespace Vodovorot.Turboefir
{
    [RequireComponent(typeof(Text))]
    public sealed class TurboStaticText : MonoBehaviour
    {
        [SerializeField] private string russian, english;
        private Text label;
        private bool lastRussian;

        private void OnEnable()
        {
            label = GetComponent<Text>();
            Refresh();
        }

        private void LateUpdate()
        {
            if ((YG2.saves == null || YG2.saves.langRu) != lastRussian)
                Refresh();
        }

        private void Refresh()
        {
            lastRussian = YG2.saves == null || YG2.saves.langRu;
            label.text = lastRussian ? russian : english;
        }
    }
}
