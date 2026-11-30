using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using YG;
using Vodovorot.RoundExperience;

public class GamingManager : MonoBehaviour
{
    private const string TotalCleaningTimerName = "TimerText";

    public struct MatchRewardData
    {
        public int exp;
        public int coins;
        public int diamonds;
        public int resultSpriteIndex;
    }

    [Header("Core")]
    public GameObject MobpanelOfEnd;
    public GameObject DeskpanelOfEnd;

    [Header("Progress UI")]
    public Image Mflazhok;
    public Image Dflazhok;
    public Text Mpercent;
    public Text Dpercent;
    public Text totalCleaningTimerText;

    [Header("Mobile UI")]
    public Text BoostText;
    public Text[] MobilePanelOfSettings;
    public Text[] PanelOfEnd;

    [Header("Desktop UI")]
    public Text DBoostText;
    public Text[] DesktopPanelOfSettings;
    public Text[] DPanelOfEnd;

    [Header("World Bounds")]
    public GameObject[] walls;
    public float minX, maxX, minZ, maxZ;

    [Header("Total Cleaning Mode")]
    public float totalCleaningDuration = 180f;
    [SerializeField] private RoundExperienceSettings experienceSettings;
    private RoundExperienceValues experienceValues;
    private readonly FallSelectionQueue fallSelection = new FallSelectionQueue();
    private bool coinBonusPending;
    public bool HasClaimedCoinBonus { get; private set; }
    public bool IsCoinBonusPending => coinBonusPending;
    public event System.Action ProgressUpdated;
    public event System.Action RewardUpdated;
    public event System.Action<FallingObject> PlayerObjectAbsorbed;
    public event System.Action<FallingObject, int> DirectPlayerAbsorbed;
    public event System.Action PracticeCompleted;
    public bool PracticeActive { get; private set; }
    public bool IsRoundSuspended => Time.timeScale <= 0f || YG2.isPauseGame || YG2.nowAdsShow;

    // Публичные данные
    public float perc = 0f;
    public float timer;
    public int AllValues;

    private bool isTotalCleaningMode = false;
    private bool timerGo = true;
    private bool once = true;
    private bool rewardApplied = false;
    private bool endSequenceStarted = false;
    private MatchRewardData settledReward;

    public string Stage2RoundId { get; private set; }
    public bool Stage2NaturalCompletion { get; private set; }
    public int Stage2PlayerAbsorbedValue { get; private set; }
    public int Stage2EquippedSkin { get; private set; }
    public string Stage2EquippedSkinId { get; private set; }
    public int Stage2Map { get; private set; }
    public int Stage2Mode { get; private set; }
    public bool IsStage2RankRewardEligible => Stage2NaturalCompletion && Stage2PlayerAbsorbedValue > 0;
    public MatchRewardData SettledReward => settledReward;

    public bool IsTotalCleaningMode => isTotalCleaningMode;
    public bool HasRewardBeenApplied => rewardApplied;
    public bool HasRoundEnded => endSequenceStarted;
    public float RemainingTime => Mathf.Max(0f, totalCleaningDuration - timer);

    private void Awake()
    {
        PracticeActive = YG2.saves != null && !YG2.saves.tutorialDone;
        if (experienceSettings != null)
            experienceValues = experienceSettings.CreateRuntimeValues();
        if (VodovorotGameManager.Instance != null)
            VodovorotGameManager.Instance.GamingManager = this;
        Vodovorot.Stage3.RoundResultsVisualStyle.ApplySettings(this);

        // Расчёт границ карты
        if (walls.Length >= 4)
        {
            maxX = walls[0].GetComponent<Collider>().bounds.min.x;
            minX = walls[1].GetComponent<Collider>().bounds.max.x;
            minZ = walls[2].GetComponent<Collider>().bounds.max.z;
            maxZ = walls[3].GetComponent<Collider>().bounds.min.z;
        }
    }

    void Start()
    {
        // Отключаем тени на всех мешах (оптимизация)
        foreach (var renderer in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
        {
            renderer.receiveShadows = false;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        once = true;
        rewardApplied = false;
        HasClaimedCoinBonus = false;
        coinBonusPending = false;
        endSequenceStarted = false;
        Stage2RoundId = System.Guid.NewGuid().ToString("N");
        Stage2NaturalCompletion = false;
        Stage2PlayerAbsorbedValue = 0;
        Stage2EquippedSkin = YG2.saves.equipedMaterial;
        Stage2EquippedSkinId = Vodovorot.Stage3.SkinVisualCatalog.IdForLegacyIndex(Mathf.Clamp(Stage2EquippedSkin, 0, 4));
        Stage2Map = Vodovorot.RoundExperience.RoundMaps.SceneId(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Stage2Mode = YG2.saves.chosenMode;
        settledReward = default;
        YG2.saves.isGaming = true;
        Time.timeScale = 1f;
        timer = 0f;
        timerGo = !PracticeActive;
        if (experienceValues.RoundSeconds > 0f)
            totalCleaningDuration = experienceValues.RoundSeconds;

        isTotalCleaningMode = VodovorotGameManager.Instance?.ModeManager != null &&
            VodovorotGameManager.Instance.ModeManager.currentMode == ModeManager.Mode.TotalCleaning;
        if (!isTotalCleaningMode)
            isTotalCleaningMode = YG2.saves.chosenMode == (int)ModeManager.Mode.TotalCleaning;

        if (totalCleaningTimerText != null)
        {
            totalCleaningTimerText.gameObject.SetActive(isTotalCleaningMode);
            if (isTotalCleaningMode)
                totalCleaningTimerText.text = FormatTime(RemainingTime);
        }

        VodovorotGameManager.Instance.SaveProgress();

        StartCoroutine(UpdateProgressRoutine());
        UpdateUI();
        UpdateProgressUI();
    }

    // Корутина вместо Update — обновляем прогресс реже (каждые 0.2 сек)
    private IEnumerator UpdateProgressRoutine()
    {
        while (true)
        {
            YG2.saves.score = HoleParent.totalScore;
            perc = GetCapturePercent();

            // Обновляем UI прогресса
            UpdateProgressUI();

            // Проверка победы
            if (once && !PracticeActive)
            {
                if (isTotalCleaningMode && (perc >= 1f || timer >= totalCleaningDuration - 0.01f))
                {
                    Stage2NaturalCompletion = true;
                    once = false;
                    EndOfGame();
                }
                else if (!isTotalCleaningMode && perc >= 1f)
                {
                    Stage2NaturalCompletion = true;
                    once = false;
                    EndOfGame();
                }
            }

            yield return new WaitForSeconds(0.2f);   // достаточно 5 раз в секунду
        }
    }

    private void UpdateProgressUI()
    {
        float fill = Mathf.Clamp01(perc);
        string percentText = ProgressReadout.Capture(fill, YG2.saves.langRu);

        if (isTotalCleaningMode)
        {
            ResolveTotalCleaningTimerText();
            UpdateTotalCleaningTimerUI();
        }

        if (YG2.envir.isMobile)
        {
            if (Mflazhok != null) Mflazhok.fillAmount = fill;
            if (Mpercent != null)
            {
                Mpercent.text = percentText;
            }
        }
        else
        {
            if (Dflazhok != null) Dflazhok.fillAmount = fill;
            if (Dpercent != null)
            {
                Dpercent.text = percentText;
            }
        }
        ProgressUpdated?.Invoke();
    }

    private void UpdateTotalCleaningTimerUI()
    {
        if (totalCleaningTimerText == null)
            return;

        totalCleaningTimerText.text = FormatTime(RemainingTime);
    }

    private void ResolveTotalCleaningTimerText()
    {
        Canvas currentCanvas = VodovorotGameManager.Instance?.GameController != null
            ? VodovorotGameManager.Instance.GameController.currentCanvas
            : FindAnyObjectByType<Canvas>();

        if (currentCanvas == null)
            return;

        if (totalCleaningTimerText != null && totalCleaningTimerText.transform.IsChildOf(currentCanvas.transform))
        {
            totalCleaningTimerText.gameObject.SetActive(isTotalCleaningMode);
            return;
        }

        Text[] texts = currentCanvas.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            Text text = texts[i];
            if (text == null || text.name != TotalCleaningTimerName)
                continue;

            totalCleaningTimerText = text;
            totalCleaningTimerText.gameObject.SetActive(isTotalCleaningMode);
            if (isTotalCleaningMode)
                totalCleaningTimerText.text = FormatTime(RemainingTime);
            break;
        }
    }

    void FixedUpdate()
    {
        fallSelection.Advance();
        if (timerGo)
            timer += Time.fixedDeltaTime;

        if (isTotalCleaningMode && once && timer >= totalCleaningDuration - 0.01f)
        {
            Stage2NaturalCompletion = true;
            once = false;
            EndOfGame();
        }
    }

    internal void ScheduleFallSelection(FallingObject item) => fallSelection.Add(item);

    public void HandleTimer(bool running) => timerGo = running && !PracticeActive;

    public void CompletePractice()
    {
        if (!PracticeActive || endSequenceStarted)
            return;

        PracticeActive = false;
        if (!YG2.saves.tutorialDone)
        {
            YG2.saves.tutorialDone = true;
            VodovorotGameManager.Instance?.SaveProgress();
        }
        HandleTimer(!IsRoundSuspended);
        PracticeCompleted?.Invoke();
    }

    public void SetRoundRunning(bool running)
    {
        if (endSequenceStarted || YG2.isPauseGame || YG2.nowAdsShow)
            return;
        HandleTimer(running);
        Time.timeScale = running ? 1f : 0f;
    }

    public void FinishFromPause()
    {
        if (!YG2.isPauseGame && !YG2.nowAdsShow)
            EndOfGame();
    }

    public void EndOfGame()
    {
        if (endSequenceStarted)
            return;

        endSequenceStarted = true;
        timerGo = false;
        once = false;
        Time.timeScale = 0;
        if (Stage2NaturalCompletion && timer >= totalCleaningDuration - 0.01f)
            timer = totalCleaningDuration;
        UpdateProgressUI();

        if (YG2.envir.isMobile)
            MobpanelOfEnd?.SetActive(true);
        else
            DeskpanelOfEnd?.SetActive(true);
    }

    public float GetCapturePercent()
    {
        if (isTotalCleaningMode)
        {
            if (AllValues <= 0)
                return 0f;

            return Mathf.Clamp01((float)HoleParent.totalScore / AllValues);
        }

        return AllValues > 15 ? (float)YG2.saves.score / (AllValues - 15) : 0f;
    }

    public MatchRewardData GetTotalCleaningReward(float progress)
    {
        progress = Mathf.Clamp01(progress);

        if (progress < 0.5f)
        {
            int coins = Mathf.RoundToInt(15f * (progress / 0.5f));
            int exp = Mathf.RoundToInt(25f * (progress / 0.5f));
            int diamonds = coins / 5;

            return new MatchRewardData
            {
                exp = exp,
                coins = coins,
                diamonds = diamonds,
                resultSpriteIndex = 2
            };
        }

        if (progress < 0.6f)
        {
            return new MatchRewardData
            {
                exp = 25,
                coins = 15,
                diamonds = 3,
                resultSpriteIndex = 2
            };
        }

        if (progress < 0.7f)
        {
            return new MatchRewardData
            {
                exp = 35,
                coins = 20,
                diamonds = 4,
                resultSpriteIndex = 1
            };
        }

        return new MatchRewardData
        {
            exp = 50,
            coins = 25,
            diamonds = 5,
            resultSpriteIndex = 0
        };
    }

    public MatchRewardData GetCurrentTotalCleaningReward()
    {
        MatchRewardData reward = GetTotalCleaningReward(GetCapturePercent());
        // A completed useful attempt advances the account even when map-wide coverage is tiny.
        // Interrupted and empty attempts keep their existing proportional reward.
        if (Stage2NaturalCompletion && Stage2PlayerAbsorbedValue > 0)
        {
            reward.exp = Mathf.Max(reward.exp, experienceValues.MinimumCompletedExperience);
            reward.coins = Mathf.Max(reward.coins, experienceValues.MinimumCompletedCoins);
        }
        return reward;
    }

    public void ApplyMatchReward(MatchRewardData reward)
    {
        if (rewardApplied) return;
        rewardApplied = true;
        settledReward = reward;
        YG2.saves.score = HoleParent.totalScore;
        YG2.saves.exp += reward.exp;
        YG2.saves.goldCoins += reward.coins;
        YG2.saves.diamonds += reward.diamonds;

        VodovorotGameManager.Instance?.SaveProgress();
        RewardUpdated?.Invoke();
        Vodovorot.Stage2.LeaderboardRoundService.BeginRound(Stage2RoundId, IsStage2RankRewardEligible);
    }

    public bool TryBeginCoinBonus()
    {
        if (!rewardApplied || settledReward.coins <= 0 || HasClaimedCoinBonus || coinBonusPending)
            return false;
        coinBonusPending = true;
        return true;
    }

    public void CancelCoinBonus() => coinBonusPending = false;

    public bool TryApplyCoinBonus()
    {
        if (!coinBonusPending || HasClaimedCoinBonus || !rewardApplied)
            return false;
        coinBonusPending = false;
        HasClaimedCoinBonus = true;
        YG2.saves.goldCoins += settledReward.coins * 2;
        VodovorotGameManager.Instance?.SaveProgress();
        RewardUpdated?.Invoke();
        return true;
    }

#if UNITY_EDITOR
    public void ConfigureExperienceForTesting(RoundExperienceValues values)
    {
        if (!Vodovorot.Stage3.RankSimulationContext.Active)
            throw new System.InvalidOperationException("Use an isolated test profile.");
        experienceValues = values;
        totalCleaningDuration = Mathf.Max(1f, values.RoundSeconds);
    }
#endif

    public void RegisterPlayerAbsorption(HoleParent owner, int amount, FallingObject source = null)
    {
        if (endSequenceStarted || owner == null || amount <= 0) return;
        if (owner.holeType == HoleParent.TypeOfHole.player || owner.holeType == HoleParent.TypeOfHole.playerHelper)
        {
            Stage2PlayerAbsorbedValue += amount;
            if (source != null)
            {
                PlayerObjectAbsorbed?.Invoke(source);
                if (owner.holeType == HoleParent.TypeOfHole.player)
                    DirectPlayerAbsorbed?.Invoke(source, amount);
            }
        }
    }

    public void ApplyCurrentTotalCleaningRewardIfNeeded()
    {
        if (!isTotalCleaningMode || rewardApplied)
            return;

        ApplyMatchReward(GetCurrentTotalCleaningReward());
    }

    public void FinalizeInterruptedMatchIfNeeded()
    {
        ApplyCurrentTotalCleaningRewardIfNeeded();
    }

    private string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        int minutes = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return $"{minutes:00}:{secs:00}";
    }

    // ====================== ЛОКАЛИЗАЦИЯ ======================
    public void UpdateUI()
    {
        bool ru = YG2.saves.langRu;

        // Boost
        BoostText.text = ru ? "Буст" : "Boost";
        DBoostText.text = ru ? "Буст скорости" : "Speed Boost";

        // Settings in game
        SetPair(MobilePanelOfSettings[0], DesktopPanelOfSettings[0], ru, "Настройки", "Settings");
        SetPair(MobilePanelOfSettings[1], DesktopPanelOfSettings[1], ru, "Язык", "Language");
        SetPair(MobilePanelOfSettings[2], DesktopPanelOfSettings[2], ru, "Звуки", "Sounds");
        SetPair(MobilePanelOfSettings[3], DesktopPanelOfSettings[3], ru, "Музыка", "Music");
        SetPair(MobilePanelOfSettings[4], DesktopPanelOfSettings[4], ru, "Завершить игру", "End the game");

        // End panel
        // The authored mobile array stores Caption before Expir; desktop stores Expir before Caption.
        SetPair(PanelOfEnd[1], DPanelOfEnd[0], ru, "Опыт:", "Experience:");
        SetPair(PanelOfEnd[0], DPanelOfEnd[1], ru, "Итог", "Result");
        SetPair(PanelOfEnd[2], DPanelOfEnd[2], ru, "Монеты:", "Coins:");
        SetPair(PanelOfEnd[3], DPanelOfEnd[3], ru, "Бриллианты:", "Brilliants:");
        SetPair(PanelOfEnd[4], DPanelOfEnd[4], ru, "Сыграть ещё", "Play again");
        SetPair(PanelOfEnd[5], DPanelOfEnd[5], ru, "×3 монеты за рекламу", "Triple coins with an ad");
    }

    private void SetPair(Text mobile, Text desktop, bool ru, string russian, string english)
    {
        if (mobile != null) mobile.text = ru ? russian : english;
        if (desktop != null) desktop.text = ru ? russian : english;
    }

    // ====================== Вспомогательные методы ======================
    public void StartGameplay()
    {
        // Можно добавить сюда дополнительную логику запуска уровня
        Debug.Log("[GamingManager] Gameplay started");
    }

    public void ResetForNewGame()
    {
        perc = 0f;
        timer = 0f;
        timerGo = true;
        once = true;
        AllValues = 0;
        HoleParent.totalScore = 0;
        EnemyController.count = 0;
        rewardApplied = false;
        endSequenceStarted = false;
        HasClaimedCoinBonus = false;
        coinBonusPending = false;
        isTotalCleaningMode = false;
    }
}
