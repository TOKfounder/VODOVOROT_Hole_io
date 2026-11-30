using System;
using System.Runtime.InteropServices;
using UnityEngine;
using YG;
using YG.Utils.Pay;

namespace Vodovorot.RoundExperience
{
    /// <summary>One catalog request for the open shop, with a bounded wait and real SKU prices.</summary>
    public sealed class StoreCatalog : MonoBehaviour
    {
        public event Action Changed;
        private float requestedAt = -100f;
        private bool pending;

        public bool Pending => pending;

        private void OnEnable() => YG2.onGetPayments += Received;
        private void OnDisable() => YG2.onGetPayments -= Received;

        public void Refresh()
        {
            if (pending || Time.unscaledTime - requestedAt < 1f)
                return;

            requestedAt = Time.unscaledTime;
#if UNITY_WEBGL && !UNITY_EDITOR && YandexGamesPlatform_yg
            pending = true;
            Changed?.Invoke();
            Vodovorot_RefreshPayments();
#else
            Received();
#endif
        }

        public Purchase Available(string id)
        {
            if (pending)
                return null;
            Purchase product = YG2.PurchaseByID(id);
            return product != null && !string.IsNullOrWhiteSpace(product.price) ? product : null;
        }

        public string UnavailableText(bool russian) => pending
            ? (russian ? "Загружаем цену…" : "Loading price…")
            : (russian ? "Покупка недоступна" : "Purchase unavailable");

        private void Received()
        {
            pending = false;
            Changed?.Invoke();
        }

        private void Update()
        {
            if (!pending || Time.unscaledTime - requestedAt < 6f)
                return;

            YG2.purchases = Array.Empty<Purchase>();
            Received();
        }

#if UNITY_WEBGL && !UNITY_EDITOR && YandexGamesPlatform_yg
        [DllImport("__Internal")] private static extern void Vodovorot_RefreshPayments();
#endif
    }
}
