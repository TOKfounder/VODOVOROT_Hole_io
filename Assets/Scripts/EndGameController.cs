using UnityEngine;
using UnityEngine.UI;
using YG;

public class EndGameController : MonoBehaviour
{
    [Header("Result Image")]
    public Image resultImage;

    [Header("Mobile UI")]
    public Text MexpText;
    public Text McoinText;
    public Text MbrillText;

    [Header("Desktop UI")]
    public Text expText;
    public Text coinText;
    public Text brillText;

    [Header("Result Sprites")]
    public Sprite[] spritesOfResult;

    // Данные для награды (используется для рекламы x3)
    private int currentCoinIncome;
    private int brillCount;
    [SerializeField] private Button coinBonusButton;
    [SerializeField] private Text accountGoalText;
    [SerializeField] private Text coinBonusStatus, coinBonusSummary;
    public Text AccountGoalText => accountGoalText;
    private enum AdResult { None, Cancelled, Failed }
    private AdResult adResult;
    private bool adOpened;
    private float adDeadline;

    private void Awake()
    {
        // Если в будущем понадобится доступ из VodovorotGameManager — раскомментируй
        // if (VodovorotGameManager.Instance != null)
        //     VodovorotGameManager.Instance.EndGameController = this;
    }

    public void Replay() => VodovorotGameManager.Instance?.ReplayRound();

    public void ShowRewardedAdv(string rewardID)
    {
        GamingManager game = VodovorotGameManager.Instance?.GamingManager;
        if (rewardID != "1" || YG2.nowAdsShow || YG2.isPauseGame || game == null || !game.TryBeginCoinBonus())
            return;
        adResult = AdResult.None;
        adOpened = false;
        adDeadline = Time.unscaledTime + 8f;
        RefreshCoinBonus();
        YG2.RewardedAdvShow(rewardID);
    }

    private void Start()
    {
        GamingManager gamingManager = VodovorotGameManager.Instance != null
            ? VodovorotGameManager.Instance.GamingManager
            : null;

        if (gamingManager == null)
            return;

        gamingManager.EndOfGame();

        if (gamingManager.IsTotalCleaningMode)
        {
            HandleTotalCleaningGame(gamingManager);
            Vodovorot.Stage2.Stage2RoundPresentation.Install(this, gamingManager);
            RefreshCoinBonus();
            return;
        }

        int score = YG2.saves.score;
        int allValues = gamingManager.AllValues;
        float progress = allValues > 20 ? (float)score / (allValues - 20) : 0f;

        if ((int)(progress * 100) < 100)
        {
            HandleIncompleteGame(progress);
        }
        else
        {
            HandleCompleteGame();
        }
        Vodovorot.Stage2.Stage2RoundPresentation.Install(this, gamingManager);
        RefreshCoinBonus();
    }

    private void HandleIncompleteGame(float progress)
    {
        resultImage.sprite = null;
        resultImage.color = new Color(1, 1, 1, 0);

        int exp = (int)(50 * progress);
        currentCoinIncome = (int)(13 * progress);
        brillCount = (int)(4 * progress);

        SetResultTexts(exp, currentCoinIncome, brillCount);

        VodovorotGameManager.Instance.GamingManager.ApplyMatchReward(new GamingManager.MatchRewardData
        {
            exp = exp, coins = currentCoinIncome, diamonds = brillCount, resultSpriteIndex = 2
        });
        VodovorotGameManager.Instance.GamingManager.UpdateUI();
    }

    private void HandleCompleteGame()
    {
        float timer = VodovorotGameManager.Instance.GamingManager.timer;

        if (timer <= 360f)
        {
            resultImage.sprite = spritesOfResult[0];
            currentCoinIncome = 30;
            brillCount = 5;
        }
        else if (timer <= 600f)
        {
            resultImage.sprite = spritesOfResult[1];
            currentCoinIncome = 20;
            brillCount = 4;
        }
        else
        {
            resultImage.sprite = spritesOfResult[2];
            currentCoinIncome = 15;
            brillCount = 3;
        }

        SetResultTexts(50, currentCoinIncome, brillCount);
        VodovorotGameManager.Instance.GamingManager.ApplyMatchReward(new GamingManager.MatchRewardData
        {
            exp = 50, coins = currentCoinIncome, diamonds = brillCount, resultSpriteIndex = 0
        });
        VodovorotGameManager.Instance.GamingManager.UpdateUI();
    }

    private void HandleTotalCleaningGame(GamingManager gamingManager)
    {
        GamingManager.MatchRewardData reward = gamingManager.GetCurrentTotalCleaningReward();

        SetTotalCleaningResultSprite(reward.resultSpriteIndex);
        SetResultTexts(reward.exp, reward.coins, reward.diamonds);

        currentCoinIncome = reward.coins;
        brillCount = reward.diamonds;

        if (!gamingManager.HasRewardBeenApplied)
            gamingManager.ApplyMatchReward(reward);

        gamingManager.UpdateUI();
    }

    private void SetTotalCleaningResultSprite(int spriteIndex)
    {
        if (spritesOfResult == null || spritesOfResult.Length == 0 || resultImage == null)
            return;

        int safeIndex = Mathf.Clamp(spriteIndex, 0, spritesOfResult.Length - 1);
        resultImage.sprite = spritesOfResult[safeIndex];
        resultImage.color = Color.white;
    }

    private void SetResultTexts(int exp, int coins, int diamonds)
    {
        string expStr = $"+{exp}";
        string coinStr = $"+{coins}";
        string diaStr = $"+{diamonds}";

        MexpText.text = expText.text = expStr;
        McoinText.text = coinText.text = coinStr;
        MbrillText.text = brillText.text = diaStr;
    }

    private void OnEnable()
    {
        YG2.onRewardAdv += X3ToCoinsForRewarded;
        YG2.onOpenRewardedAdv += OpenCoinBonusRequest;
        YG2.onCloseRewardedAdv += CancelCoinBonusRequest;
        YG2.onErrorRewardedAdv += FailCoinBonusRequest;
        RefreshCoinBonus();
    }

    private void OnDisable()
    {
        YG2.onRewardAdv -= X3ToCoinsForRewarded;
        YG2.onOpenRewardedAdv -= OpenCoinBonusRequest;
        YG2.onCloseRewardedAdv -= CancelCoinBonusRequest;
        YG2.onErrorRewardedAdv -= FailCoinBonusRequest;
    }

    public void X3ToCoinsForRewarded(string id)
    {
        if (id != "1") return;
        GamingManager game = VodovorotGameManager.Instance?.GamingManager;
        if (game == null || !game.TryApplyCoinBonus()) return;
        RefreshCoinBonus();
    }

    private void Update()
    {
        var game = VodovorotGameManager.Instance?.GamingManager;
        if (game != null && game.IsCoinBonusPending && !adOpened && Time.unscaledTime >= adDeadline)
            FailCoinBonusRequest();
    }

    private void OpenCoinBonusRequest() => adOpened = true;
    private void CancelCoinBonusRequest() => CompleteCoinBonusRequest(AdResult.Cancelled);
    private void FailCoinBonusRequest() => CompleteCoinBonusRequest(AdResult.Failed);

    private void CompleteCoinBonusRequest(AdResult result)
    {
        var game = VodovorotGameManager.Instance?.GamingManager;
        if (game != null && game.IsCoinBonusPending)
        {
            game.CancelCoinBonus();
            adResult = result;
        }
        RefreshCoinBonus();
    }

    private void RefreshCoinBonus()
    {
        GamingManager game = VodovorotGameManager.Instance?.GamingManager;
        if (game == null) return;
        if (coinBonusButton != null)
        {
            bool offer = game.HasRewardBeenApplied && game.SettledReward.coins > 0 && !game.HasClaimedCoinBonus;
            coinBonusButton.gameObject.SetActive(offer);
            coinBonusButton.interactable = offer && !game.IsCoinBonusPending;
        }
        ShowCoinBonusStatus(game);
        if (game.HasRewardBeenApplied)
        {
            string coins = "+" + game.SettledReward.coins * (game.HasClaimedCoinBonus ? 3 : 1);
            McoinText.text = coinText.text = coins;
        }
    }
    private void ShowCoinBonusStatus(GamingManager game)
    {
        if (coinBonusSummary == null || coinBonusStatus == null)
            return;

        bool ru = YG2.saves.langRu;
        int coins = game.SettledReward.coins;
        string summary = string.Empty;
        string status = string.Empty;
        if (game.HasRewardBeenApplied)
        {
            if (coins == 0)
                summary = ru ? "За этот раунд нет монет для бонуса" : "No coins to boost this round";
            else if (game.HasClaimedCoinBonus)
                summary = ru ? $"Бонус +{coins * 2} · всего {coins * 3}" : $"Bonus +{coins * 2} · total {coins * 3}";
            else if (game.IsCoinBonusPending)
                status = ru ? "Запускаем видео…" : "Opening video…";
            else if (adResult == AdResult.Cancelled)
                status = ru ? "Просмотр прерван" : "Video interrupted";
            else if (adResult == AdResult.Failed)
                status = ru ? "Видео недоступно. Попробуйте ещё раз" : "Video unavailable. Try again.";
        }
        SetFeedback(coinBonusSummary, summary);
        SetFeedback(coinBonusStatus, status);
    }

    private static void SetFeedback(Text label, string message)
    {
        label.text = message;
        label.gameObject.SetActive(message.Length > 0);
    }
}
