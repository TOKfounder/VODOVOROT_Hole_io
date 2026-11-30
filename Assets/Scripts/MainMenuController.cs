using UnityEngine;
using UnityEngine.UI;
using YG;
using YG.Utils.LB;
using Vodovorot.RoundExperience;

public class MainMenuController : MonoBehaviour
{
    [Header("Input Fields")]
    public InputField nameInput;
    public InputField DnameInput;

    [Header("Level & Points")]
    public Image levelImage;
    public Text levelText;
    public Text pointText;
    public Image DlevelImage;
    public Text DlevelText;
    public Text DpointText;

    [Header("Maps")]
    public Sprite[] maps;
    public Image mapField;

    [Header("Diamonds & Exchange")]
    public Text cntOfDiamonds;
    public Button exchangeBut;
    public Text DcntOfDiamonds;
    public Button DexchangeBut;

    [Header("Audio")]
    public AudioSource dzyn;
    public AudioSource fart;

    [Header("Mobile UI")]
    public Text rank;
    public GameObject triggerForDaimonds;
    public GameObject triggerForNewSkin;

    public Button couple, hand, bag, box;
    public Text Tcouple, Thand, Tbag, Tbox;
    public Text scoreText;

    [Header("Desktop UI")]
    public Text Drank;
    public GameObject DtriggerForDaimonds;
    public GameObject DtriggerForNewSkin;

    public Button Dcouple, Dhand, Dbag, Dbox;
    public Text DTcouple, DThand, DTbag, DTbox;
    public Text DscoreText;

    [Header("Text Arrays for Localization")]
    public Text[] MainMenu;
    public Text[] PanelOfSkins;
    public Text PanelOfLeaders;
    public Text[] MobilePanelOfSettings;
    public Text[] PanelOfMaps;
    public Text[] PanelOfModes;
    public Text[] PanelOfProgress;
    public Text[] PanelOfValute;

    public Text[] DMainMenu;
    public Text[] DPanelOfSkins;
    public Text DPanelOfLeaders;
    public Text[] DesktopPanelOfSettings;
    public Text[] DPanelOfMaps;
    public Text[] DPanelOfModes;
    public Text[] DPanelOfProgress;
    public Text[] DPanelOfValute;

    // Счётчики для rewarded рекламы
    [SerializeField] private RoundExperienceSettings experienceSettings;
    private int experiencePerLevel = 100;
    private float roundSeconds = 180f;
    private RoundExperienceValues experienceValues;
    [SerializeField] private Text currencyBalance, desktopCurrencyBalance;
    [SerializeField] private Text rewardStatus, desktopRewardStatus;
    [SerializeField] private MenuLegendsView[] legendsViews;
    private enum RewardStatus { Idle, Pending, Cancelled, Failed }
    private RewardStatus adStatus;
    private string pendingRewardId;
    private bool centeredProgress;
    private string nicknameDraft;
    private bool nicknameEdited;
    public event System.Action ProgressUpdated;

    private void Awake()
    {
        if (experienceSettings != null)
        {
            RoundExperienceValues values = experienceSettings.CreateRuntimeValues();
            experienceValues = values;
            experiencePerLevel = values.ExperiencePerLevel;
            roundSeconds = values.RoundSeconds;
        }
        if (VodovorotGameManager.Instance != null)
            VodovorotGameManager.Instance.MainMenuController = this;

        YG2.saves.isGaming = false;
    }

    private void OnEnable()
    {
        YG2.onPurchaseSuccess += SuccessPurchased;
        YG2.onPurchaseFailed += FailedPurchased;
        YG2.onRewardAdv += UpgradeForAdv;
        YG2.onCloseRewardedAdv += CancelRewardRequest;
        YG2.onErrorRewardedAdv += FailRewardRequest;
        YG2.onGetLeaderboard += onUpdateLB;
        Vodovorot.Stage2.LeaderboardRoundService.Changed += OnStage2RankingUpdated;
        YG2.GetLeaderboard("BestPlayers");
    }

    private void OnDisable()
    {
        YG2.onPurchaseSuccess -= SuccessPurchased;
        YG2.onPurchaseFailed -= FailedPurchased;
        YG2.onRewardAdv -= UpgradeForAdv;
        YG2.onCloseRewardedAdv -= CancelRewardRequest;
        YG2.onErrorRewardedAdv -= FailRewardRequest;
        YG2.onGetLeaderboard -= onUpdateLB;
        Vodovorot.Stage2.LeaderboardRoundService.Changed -= OnStage2RankingUpdated;
    }

    void Start()
    {
        nameInput.onValueChanged.AddListener(TrackNicknameDraft);
        DnameInput.onValueChanged.AddListener(TrackNicknameDraft);
        nameInput.onEndEdit.AddListener(value => SaveNick(nameInput, value));
        DnameInput.onEndEdit.AddListener(value => SaveNick(DnameInput, value));

        exchangeBut.onClick.AddListener(ExchangeButton);
        DexchangeBut.onClick.AddListener(ExchangeButton);

        couple.onClick.AddListener(() => ShowRewardedAdv("couple"));
        hand.onClick.AddListener(() => ShowRewardedAdv("hand"));
        bag.onClick.AddListener(() => ShowRewardedAdv("bag"));
        box.onClick.AddListener(() => ShowRewardedAdv("box"));

        Dcouple.onClick.AddListener(() => ShowRewardedAdv("couple"));
        Dhand.onClick.AddListener(() => ShowRewardedAdv("hand"));
        Dbag.onClick.AddListener(() => ShowRewardedAdv("bag"));
        Dbox.onClick.AddListener(() => ShowRewardedAdv("box"));

        UpdateMainMenu();
        UpdateTriggers();
    }

    // ====================== ЛОКАЛИЗАЦИЯ ======================
    private void UpdateAllTexts()
    {
        bool ru = YG2.saves.langRu;

        // Main Menu
        SetPair(MainMenu[0], DMainMenu[0], ru, "ВОДОВОРОТ Дыра.ио", "WHIRLPOOL Hole");
        SetPair(MainMenu[1], DMainMenu[1], ru, "Введите ваш ник", "Enter your nickname");
        SetPair(MainMenu[2], DMainMenu[2], ru, "Уровень", "Level");
        SetPair(MainMenu[3], DMainMenu[3], ru, "Магазин скинов", "Skin Store");
        SetPair(MainMenu[4], DMainMenu[4], ru, "Карты", "Maps");
        SetPair(MainMenu[5], DMainMenu[5], ru, "Режимы", "Modes");
        SetPair(MainMenu[6], DMainMenu[8], ru, "ИГРАТЬ", "PLAY");     // порядок в массивах немного отличается
        SetPair(MainMenu[7], DMainMenu[6], ru, "Лидеры", "Leaders");
        SetPair(MainMenu[8], DMainMenu[7], ru, "НАСТРОЙКИ", "SETTINGS");

        // Skins
        SetPair(PanelOfSkins[0], DPanelOfSkins[0], ru, "Магазин скинов", "Skin Store");
        SetPair(PanelOfSkins[1], DPanelOfSkins[1], ru, "Белый\nДруг", "White\nFriend");
        SetPair(PanelOfSkins[2], DPanelOfSkins[2], ru, "Золотой\nунитаз", "Golden\nbowl");
        SetPair(PanelOfSkins[3], DPanelOfSkins[3], ru, "Трон\nКощея", "Scrag's\nThrone");
        SetPair(PanelOfSkins[4], DPanelOfSkins[4], ru, "Туалет\nБога", "God's\nToilet");
        SetPair(PanelOfSkins[5], DPanelOfSkins[5], ru, "Красный\nТазик", "Red\nbasin");
        SetPair(PanelOfSkins[6], DPanelOfSkins[6], ru, "Особенности", "Features");

        // Leaders
        PanelOfLeaders.text = DPanelOfLeaders.text = ru ? "Легенды" : "Legends";

        // Settings
        SetPair(MobilePanelOfSettings[0], DesktopPanelOfSettings[0], ru, "Настройки", "Settings");
        SetPair(MobilePanelOfSettings[1], DesktopPanelOfSettings[1], ru, "Язык", "Language");
        SetPair(MobilePanelOfSettings[2], DesktopPanelOfSettings[2], ru, "Звуки", "Sounds");
        SetPair(MobilePanelOfSettings[3], DesktopPanelOfSettings[3], ru, "Музыка", "Music");

        // Maps
        SetPair(PanelOfMaps[0], DPanelOfMaps[0], ru, "Доступные Локации", "Available Locations");
        SetPair(PanelOfMaps[1], DPanelOfMaps[1], ru, "Городской Вайб", "City Vibe");
        SetPair(PanelOfMaps[2], DPanelOfMaps[2], ru, "Садовый Парк", "Garden Park");
        SetPair(PanelOfMaps[3], DPanelOfMaps[3], ru, "Средневековый Вайб", "Medieval Vibe");
        SetPair(PanelOfMaps[4], DPanelOfMaps[4], ru, "Новые карты скоро...", "New maps coming soon...");

        // Modes
        SetPair(PanelOfModes[0], DPanelOfModes[0], ru, "Доступные Режимы", "Available Modes");
        SetPair(PanelOfModes[1], DPanelOfModes[1], ru, "Тотальная Зачистка", "Total Cleaning");
        SetPair(PanelOfModes[2], DPanelOfModes[2], ru,
            "Поглоти максимум объектов за " + System.TimeSpan.FromSeconds(roundSeconds).ToString(@"mm\:ss"),
            "Absorb as much as you can in " + System.TimeSpan.FromSeconds(roundSeconds).ToString(@"mm\:ss"));
        SetPair(PanelOfModes[3], DPanelOfModes[3], ru, "Босс Туалетов", "The Toilet Boss");
        SetPair(PanelOfModes[4], DPanelOfModes[4], ru,
            "Задача перегнать Босса по уровню и победить поглотив его",
            "The task is to overtake the Boss by level and defeat him by absorbing him");
        SetPair(PanelOfModes[5], DPanelOfModes[5], ru, "Охота", "Hunting");
        SetPair(PanelOfModes[6], DPanelOfModes[6], ru,
            "Появляется 6 врагов-туалетов. Твоя задача - поглотить всех",
            "6 toilet enemies appear. Your task is to consume everyone");
        SetPair(PanelOfModes[7], DPanelOfModes[7], ru, "Командный", "Teamwork");
        SetPair(PanelOfModes[8], DPanelOfModes[8], ru,
            "3 Красных Vs 3 Синих. Задача задавить вражескую команду",
            "3 Red Vs 3 Blue. The task is to crush the enemy team");
        SetPair(PanelOfModes[9], DPanelOfModes[9], ru, "Скоро в игре", "Coming soon in the game");
        SetPair(PanelOfModes[10], DPanelOfModes[10], ru, "Скоро в игре", "Coming soon in the game");
        SetPair(PanelOfModes[11], DPanelOfModes[11], ru, "Скоро в игре", "Coming soon in the game");

        // Progress
        SetPair(PanelOfProgress[0], DPanelOfProgress[0], ru, "Прогресс", "Progress");
        SetPair(PanelOfProgress[1], DPanelOfProgress[1], ru, "Красный\nТазик", "Red\nbasin");
        SetPair(PanelOfProgress[2], DPanelOfProgress[2], ru, "Белый\nДруг", "White\nFriend");
        SetPair(PanelOfProgress[3], DPanelOfProgress[3], ru, "Золотой\nунитаз", "Golden\nbowl");
        SetPair(PanelOfProgress[4], DPanelOfProgress[4], ru, "Трон\nКощея", "Scrag's\nThrone");
        SetPair(PanelOfProgress[5], DPanelOfProgress[5], ru, "Туалет\nБога", "God's\nToilet");

        // Valute
        SetPair(PanelOfValute[0], DPanelOfValute[0], ru, "Магазин валюты", "Currency Store");
        SetPair(PanelOfValute[1], DPanelOfValute[1], ru, "Баланс:", "Balance:");
        SetPair(PanelOfValute[2], DPanelOfValute[2], ru, "Пара бриллиантов", "Couple diamonds");
        SetPair(PanelOfValute[3], DPanelOfValute[3], ru, "Горсть бриллиантов", "Bunch diamonds");
        SetPair(PanelOfValute[4], DPanelOfValute[4], ru, "Мешок бриллиантов", "Bag diamonds");
        SetPair(PanelOfValute[5], DPanelOfValute[5], ru, "Бочка бриллиантов", "Barrel diamonds");
        SetPair(PanelOfValute[6], DPanelOfValute[6], ru, "Сундук бриллиантов", "Chest diamonds");
        SetPair(PanelOfValute[7], DPanelOfValute[7], ru, "Обменять", "Exchange");
    }

    private void SetPair(Text mobile, Text desktop, bool ru, string russian, string english)
    {
        if (mobile != null) mobile.text = ru ? russian : english;
        if (desktop != null) desktop.text = ru ? russian : english;
    }

    // ====================== ОБНОВЛЕНИЕ UI ======================
    public void UpdateMainMenu()
    {
        RefreshSelectedMapArt(YG2.saves.selectedMapID);

        YG2.saves.levelOfProgress = Mathf.Max(0, YG2.saves.exp) / experiencePerLevel;

        levelText.text = YG2.saves.levelOfProgress.ToString();
        pointText.text = Tool.ConvertText(YG2.saves.goldCoins);
        levelImage.fillAmount = (YG2.saves.exp % experiencePerLevel) / (float)experiencePerLevel;

        DlevelText.text = YG2.saves.levelOfProgress.ToString();
        DpointText.text = Tool.ConvertText(YG2.saves.goldCoins);
        DlevelImage.fillAmount = levelImage.fillAmount;
        scoreText.text = DscoreText.text = Tool.ConvertText(YG2.saves.exp);

        if (YG2.saves.isNickGiven && !nicknameEdited)
        {
            if (!nameInput.isFocused) nameInput.SetTextWithoutNotify(YG2.saves.nickName);
            if (!DnameInput.isFocused) DnameInput.SetTextWithoutNotify(YG2.saves.nickName);
        }

        UpdateAllTexts();
        UpdatePanelOfValute();
        UpdateTriggers();
    }

    public void UpdatePanelOfValute()
    {
        bool ru = YG2.saves.langRu;

        int handRemaining = RemainingRewardAds("hand", YG2.saves.rewardedHandProgress);
        int bagRemaining = RemainingRewardAds("bag", YG2.saves.rewardedBagProgress);
        int boxRemaining = RemainingRewardAds("box", YG2.saves.rewardedBoxProgress);
        int singleRemaining = RemainingRewardAds("couple", 0);

        cntOfDiamonds.text = DcntOfDiamonds.text = YG2.saves.diamonds.ToString();

        Tcouple.text = DTcouple.text = AdProgress("couple", singleRemaining, ru);
        Thand.text = DThand.text = AdProgress("hand", handRemaining, ru);
        Tbag.text = DTbag.text = AdProgress("bag", bagRemaining, ru);
        Tbox.text = DTbox.text = AdProgress("box", boxRemaining, ru);
        bool canRequest = pendingRewardId == null;
        couple.interactable = Dcouple.interactable = canRequest;
        hand.interactable = Dhand.interactable = canRequest;
        bag.interactable = Dbag.interactable = canRequest;
        box.interactable = Dbox.interactable = canRequest;

        int diamonds = YG2.saves.diamonds;
        int exchange = diamonds * SkinAcquisition.CoinsPerDiamond;
        exchangeBut.interactable = DexchangeBut.interactable = diamonds > 0;
        string conversion = ru ? $"{diamonds} брил. за {exchange} мон." : $"{diamonds} gems for {exchange} coins";
        PanelOfValute[7].text = DPanelOfValute[7].text = conversion;
        string balance = ru ? $"{YG2.saves.goldCoins} монет · {diamonds} брил." : $"{YG2.saves.goldCoins} coins · {diamonds} gems";
        currencyBalance.text = desktopCurrencyBalance.text = balance;

        string message = adStatus switch
        {
            RewardStatus.Pending => ru ? "Запускаем видео…" : "Opening video…",
            RewardStatus.Cancelled => ru ? "Просмотр прерван" : "Video interrupted",
            RewardStatus.Failed => ru ? "Видео недоступно. Попробуйте ещё раз" : "Video unavailable. Try again.",
            _ => string.Empty
        };
        rewardStatus.text = desktopRewardStatus.text = message;
        ProgressUpdated?.Invoke();
    }

    private string AdProgress(string id, int remaining, bool ru)
    {
        if (!experienceValues.TryGetRewardedOffer(id, out RewardedOfferValues offer) || offer.RequiredAds <= 1)
            return ru ? "1 просмотр" : "1 view";
        if (ru && remaining == 1)
            return $"Остался 1 просмотр из {offer.RequiredAds}";
        return ru ? $"Осталось {remaining} из {offer.RequiredAds}"
            : $"{remaining} of {offer.RequiredAds} views left";
    }

    public bool TryCenterProgress()
    {
        if (centeredProgress)
            return false;
        centeredProgress = true;
        return true;
    }

    public void UpdateTriggers()
    {
        bool hasNew = CheckForNewSkin();
        bool hasDia = CheckForDaimonds();

        triggerForNewSkin.SetActive(hasNew);
        triggerForDaimonds.SetActive(hasDia);
        DtriggerForNewSkin.SetActive(hasNew);
        DtriggerForDaimonds.SetActive(hasDia);
    }

    public bool CheckForNewSkin()
    {
        for (int i = 0; i < SkinAcquisition.Count; i++)
        {
            if (SkinAcquisition.Owned(YG2.saves, i)) continue;
            if (SkinAcquisition.Level(i) <= YG2.saves.levelOfProgress || SkinAcquisition.Coins(i) <= YG2.saves.goldCoins)
                return true;
        }
        return false;
    }

    public bool CheckForDaimonds() => YG2.saves.diamonds != 0;

    private void ShowRewardedAdv(string id)
    {
        if (pendingRewardId != null || YG2.nowAdsShow || YG2.isPauseGame) return;
        if (!experienceValues.TryGetRewardedOffer(id, out _)) return;
        pendingRewardId = id;
        adStatus = RewardStatus.Pending;
        UpdatePanelOfValute();
        YG2.RewardedAdvShow(id);
    }

    private void CancelRewardRequest() => FinishRewardRequest(RewardStatus.Cancelled);
    private void FailRewardRequest() => FinishRewardRequest(RewardStatus.Failed);

    private void FinishRewardRequest(RewardStatus status)
    {
        if (pendingRewardId == null)
            return;
        pendingRewardId = null;
        adStatus = status;
        UpdatePanelOfValute();
    }

    private void UpgradeForAdv(string id)
    {
        if (id != pendingRewardId) return;
        // Consume the request before saving or refreshing UI so a repeated callback has no effect.
        pendingRewardId = null;
        adStatus = RewardStatus.Idle;
        if (!experienceValues.TryGetRewardedOffer(id, out RewardedOfferValues offer)) return;
        int awarded = 0;
        if (id == "couple")
        {
            int singleProgress = 0;
            awarded = RewardedProgressRules.Advance(ref singleProgress, offer.RequiredAds, offer.Diamonds);
        }
        else if (id == "hand")
            awarded = RewardedProgressRules.Advance(ref YG2.saves.rewardedHandProgress, offer.RequiredAds, offer.Diamonds);
        else if (id == "bag")
            awarded = RewardedProgressRules.Advance(ref YG2.saves.rewardedBagProgress, offer.RequiredAds, offer.Diamonds);
        else if (id == "box")
            awarded = RewardedProgressRules.Advance(ref YG2.saves.rewardedBoxProgress, offer.RequiredAds, offer.Diamonds);
        YG2.saves.diamonds += awarded;

        VodovorotGameManager.Instance.SaveProgress();
        UpdatePanelOfValute();
    }

    private int RemainingRewardAds(string id, int progress)
    {
        return experienceValues.TryGetRewardedOffer(id, out RewardedOfferValues offer)
            ? RewardedProgressRules.Remaining(progress, offer.RequiredAds) : 0;
    }

    private void SuccessPurchased(string id)
    {
#if UNITY_EDITOR
        // Editor's purchase simulator has no platform receipt. Real WebGL delivery
        // is applied centrally with a receipt before this UI notification.
        Vodovorot.QualityPass.PurchaseDeliveryRules.TryApply(
            YG2.saves, id, System.Guid.NewGuid().ToString("N"));
        VodovorotGameManager.Instance.SaveProgress();
#endif

        VodovorotGameManager.Instance.HorizontalLayout3D?.UpdateForChosen();
        UpdatePanelOfValute();
        UpdateTriggers();
    }

    private void FailedPurchased(string id) => Debug.Log($"Покупка {id} отменена или не удалась");

    private void SaveNick(InputField input, string name)
    {
        if (input.wasCanceled)
        {
            nicknameEdited = false;
            nicknameDraft = null;
            string saved = YG2.saves.isNickGiven ? YG2.saves.nickName : string.Empty;
            nameInput.SetTextWithoutNotify(saved);
            DnameInput.SetTextWithoutNotify(saved);
            return;
        }
        if (nicknameEdited || YG2.saves.isNickGiven)
            CommitNickname(name);
    }

    private void TrackNicknameDraft(string name)
    {
        nicknameDraft = name;
        nicknameEdited = true;
    }

    public void CommitNicknameBeforePlay()
    {
        if (nicknameEdited)
            CommitNickname(nicknameDraft);
    }

    private void CommitNickname(string name)
    {
        nicknameEdited = false;
        nicknameDraft = null;
        if (YG2.saves.isNickGiven && YG2.saves.nickName == name)
            return;
        YG2.saves.isNickGiven = true;
        YG2.saves.nickName = name;
        VodovorotGameManager.Instance.SaveProgress();
    }

    private void ExchangeButton()
    {
        if (YG2.saves.diamonds == 0)
        {
            fart.Play();
            return;
        }

        YG2.saves.goldCoins += YG2.saves.diamonds * SkinAcquisition.CoinsPerDiamond;
        YG2.saves.diamonds = 0;

        VodovorotGameManager.Instance.SaveProgress();
        UpdateMainMenu();
    }

    private void OnStage2RankingUpdated(Vodovorot.Stage2.LeaderboardRoundSnapshot result)
    {
        if (result == null || result.bonusCoins <= 0 || result.status != Vodovorot.Stage2.LeaderboardRoundStatus.Confirmed)
            return;
        string balance = Tool.ConvertText(YG2.saves.goldCoins);
        if (pointText != null) pointText.text = balance;
        if (DpointText != null) DpointText.text = balance;
        UpdateTriggers();
    }

    private void onUpdateLB(LBData data)
    {
        if (data != null && data.requestId == 0 && !data.unavailable && data.technoName == "BestPlayers")
        {
            string place = data.currentPlayer != null && data.currentPlayer.rank > 0
                ? data.currentPlayer.rank.ToString() : "—";
            if (rank != null) rank.text = place;
            if (Drank != null) Drank.text = place;
        }
    }

    private void RefreshSelectedMapArt(int id)
    {
        if (id >= 0 && id < maps.Length)
            mapField.sprite = maps[id];
    }

    public void UpdateMapOnBackground(int id)
    {
        if (id < 0 || id >= maps.Length || YG2.saves.selectedMapID == id)
            return;
        RefreshSelectedMapArt(id);
        YG2.saves.selectedMapID = id;
        VodovorotGameManager.Instance.SaveProgress();
    }

    public void OnOpenLeaderboard()
    {
        foreach (MenuLegendsView view in legendsViews)
            view.RequestIfReady();
    }
}
