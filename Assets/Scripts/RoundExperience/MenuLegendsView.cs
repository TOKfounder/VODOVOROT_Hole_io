using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using YG;
using YG.Utils.LB;

namespace Vodovorot.RoundExperience
{
    public sealed class MenuLegendsView : MonoBehaviour
    {
        [SerializeField] private LeaderboardYG board;
        [SerializeField] private Text status, retryLabel;
        [SerializeField] private Button retry;
        private static int nextRequest;
        private int request;
        private float deadline;
        private bool initialized;

        private enum Result { Waiting, Empty, Rows, Unavailable }
        private Result result;

        private void OnEnable()
        {
            YG2.onGetLeaderboard += Received;
            retry.onClick.AddListener(Retry);
            Show(Result.Waiting);
            deadline = Time.unscaledTime + 7f;
            initialized = false;
            RequestIfReady();
        }

        private void OnDisable()
        {
            request = 0;
            YG2.onGetLeaderboard -= Received;
            retry.onClick.RemoveListener(Retry);
        }

        private void Update()
        {
            RequestIfReady();
            if (result == Result.Waiting && Time.unscaledTime >= deadline)
            {
                request = 0;
                initialized = true;
                Show(Result.Unavailable);
            }
        }

        public void RequestIfReady()
        {
            if (!isActiveAndEnabled || initialized || !YG2.isSDKEnabled)
                return;

            initialized = true;
            request = ++nextRequest;
            deadline = Time.unscaledTime + 7f;
            Show(Result.Waiting);
#if UNITY_WEBGL && !UNITY_EDITOR && YandexGamesPlatform_yg
            Vodovorot_RequestLegends(request, board.quantityTop, board.quantityAround,
                YG2.player != null && YG2.player.auth);
#else
            YG2.GetLeaderboard("BestPlayers", board.quantityTop, board.quantityAround);
#endif
        }

        private void Retry()
        {
            if (request != 0 || result != Result.Unavailable)
                return;
            initialized = false;
            deadline = Time.unscaledTime + 7f;
            Show(Result.Waiting);
            RequestIfReady();
        }

        private void Received(LBData data)
        {
            if (request == 0 || data == null || data.technoName != "BestPlayers")
                return;
#if UNITY_WEBGL && !UNITY_EDITOR && YandexGamesPlatform_yg
            if (data.requestId != request)
                return;
#endif
            request = 0;
            if (data.unavailable)
            {
                Show(Result.Unavailable);
                return;
            }
            if (data.players == null || data.players.Length == 0)
            {
                Show(Result.Empty);
                return;
            }
            board.DisplayEntries(data);
            Show(Result.Rows);
        }

        private void Show(Result state)
        {
            result = state;
            bool ru = YG2.saves.langRu;
            board.gameObject.SetActive(state == Result.Rows);
            status.gameObject.SetActive(state != Result.Rows);
            retry.gameObject.SetActive(state == Result.Unavailable);
            retryLabel.text = ru ? "Повторить" : "Retry";
            switch (state)
            {
                case Result.Waiting: status.text = ru ? "Загружаем рейтинг…" : "Loading ranking…"; break;
                case Result.Empty: status.text = ru ? "В рейтинге ещё нет результатов" : "No results yet"; break;
                case Result.Unavailable: status.text = ru ? "Рейтинг временно недоступен" : "Ranking temporarily unavailable"; break;
                default: status.text = string.Empty; break;
            }
        }

#if UNITY_WEBGL && !UNITY_EDITOR && YandexGamesPlatform_yg
        [DllImport("__Internal")] private static extern void Vodovorot_RequestLegends(int requestId, int top, int around, bool auth);
#endif
    }
}
