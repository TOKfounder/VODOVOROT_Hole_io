using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;
using System.Collections.Generic;
using Vodovorot.RoundExperience;
using Vodovorot.Stage3;
using YG;

public class VodovorotGameManager : MonoBehaviour
{
    public static VodovorotGameManager Instance { get; private set; }

    public static List<Collider> allPlatforms = new List<Collider>();

    [Header("Core Controllers")]
    public GameController GameController;
    public AudioManager AudioManager;
    public LanguageManager LanguageManager;

    [Header("Menu Controllers")]
    public MainMenuController MainMenuController;

    [Header("Gameplay Controllers")]
    public GamingManager GamingManager;
    public ModeManager ModeManager;
    public HorizontalLayout3D HorizontalLayout3D;
    private bool showInterAdWhenMenuReady;
    private bool loadingScene;
    private readonly RoundMapLoader mapLoader = new RoundMapLoader();
    private RoundLoadingView loadingView;
    private int roundMusicMap = -1;

    public bool IsInGame => RoundMaps.SceneId(SceneManager.GetActiveScene()) >= 0;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeAllSystems();
    }

    private void InitializeAllSystems()
    {
        // Используем FindAnyObjectByType как ты просил
        if (GameController == null)
            GameController = FindAnyObjectByType<GameController>();

        if (AudioManager == null)
            AudioManager = FindAnyObjectByType<AudioManager>();

        if (LanguageManager == null)
            LanguageManager = FindAnyObjectByType<LanguageManager>();

        if (MainMenuController == null)
            MainMenuController = FindAnyObjectByType<MainMenuController>();

        if (GamingManager == null)
            GamingManager = FindAnyObjectByType<GamingManager>();

        if (ModeManager == null)
            ModeManager = FindAnyObjectByType<ModeManager>();

        if (HorizontalLayout3D == null)
            HorizontalLayout3D = FindAnyObjectByType<HorizontalLayout3D>();

        allPlatforms.Clear();
    }

    // Методы для сохранения
    public void SaveProgress() => YG2.SaveProgress();

    public void AddExp(int amount)
    {
        YG2.saves.exp += amount;
        SaveProgress();
    }

    public void AddGoldCoins(int amount)
    {
        YG2.saves.goldCoins += amount;
        SaveProgress();
    }

    public void AddDiamonds(int amount)
    {
        YG2.saves.diamonds += amount;
        SaveProgress();
    }

    public void StartGame(int mapID = -1)
    {
        if (loadingScene || YG2.nowAdsShow || YG2.isPauseGame)
            return;
        MainMenuController?.CommitNicknameBeforePlay();
        int map = RoundMaps.Normalize(mapID >= 0 ? mapID : YG2.saves.selectedMapID);
        loadingScene = true;
        StartCoroutine(LoadRound(map, YG2.saves.chosenMode, false));
    }

    public void ReplayRound()
    {
        var previous = GamingManager;
        if (loadingScene || YG2.nowAdsShow || YG2.isPauseGame || previous == null || !previous.HasRoundEnded)
            return;
        loadingScene = true;
        previous.FinalizeInterruptedMatchIfNeeded();
        StartCoroutine(LoadRound(RoundMaps.Normalize(previous.Stage2Map), previous.Stage2Mode, true));
    }

    private IEnumerator LoadRound(int map, int mode, bool betweenRounds)
    {
        if (betweenRounds)
            yield return WaitForInterstitial();

        if (RoundMapLoader.NeedsDownload(map) && loadingView == null)
        {
            var prefab = Resources.Load<RoundLoadingView>("Turboefir/MapLoading");
            if (prefab != null) loadingView = Instantiate(prefab);
        }
        if (loadingView != null) loadingView.SetProgress(0f);

        bool ready = false;
        yield return mapLoader.Fetch(map, percent =>
        {
            if (loadingView != null) loadingView.SetProgress(percent * .95f);
        }, value => ready = value);
        if (!ready)
        {
            if (loadingView != null)
                loadingView.SetFailed(() => StartCoroutine(LoadRound(map, mode, false)), CancelRoundLoad);
            else CancelRoundLoad();
            yield break;
        }

        // A tab/platform pause can arrive during download. The next round must
        // not start while the SDK still owns gameplay time or input.
        while (YG2.nowAdsShow || YG2.isPauseGame)
            yield return null;
        YG2.saves.selectedMapID = map;
        YG2.saves.chosenMode = mode;
        YG2.saves.isGaming = true;
        SaveProgress();
        if (loadingView != null) loadingView.SetProgress(1f);
        SceneManager.LoadSceneAsync(RoundMaps.ScenePath(map), LoadSceneMode.Single);
    }

    private void CancelRoundLoad()
    {
        if (loadingView != null) Destroy(loadingView.gameObject);
        loadingView = null;
        loadingScene = false;
    }

    private static IEnumerator WaitForInterstitial()
    {
        bool requested = false, opened = false, finished = false;
        void Requested() => requested = true;
        void Opened() => opened = true;
        void Finished() => finished = true;

        YG2.onAdvNotification += Requested;
        YG2.onOpenInterAdv += Opened;
        YG2.onCloseInterAdv += Finished;
        YG2.onErrorInterAdv += Finished;
        try
        {
            YG2.InterstitialAdvShow();
            float deadline = Time.realtimeSinceStartup + 15f;
            while (requested && !finished && (opened || Time.realtimeSinceStartup < deadline))
                yield return null;
            while (YG2.nowAdsShow || YG2.isPauseGame)
                yield return null;
        }
        finally
        {
            YG2.onAdvNotification -= Requested;
            YG2.onOpenInterAdv -= Opened;
            YG2.onCloseInterAdv -= Finished;
            YG2.onErrorInterAdv -= Finished;
        }
    }

    public void ReturnToMenu()
    {
        if (loadingScene || YG2.nowAdsShow || YG2.isPauseGame)
            return;
        loadingScene = true;
        showInterAdWhenMenuReady = IsInGame;
        if (IsInGame && GamingManager != null)
            GamingManager.FinalizeInterruptedMatchIfNeeded();

        YG2.saves.isGaming = false;
        SaveProgress();
        SceneManager.LoadScene(RoundMaps.Menu);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        loadingScene = false;
        loadingView = null;
        InitializeAllSystems();

        if (IsInGame)
            ResetGameplayRuntimeState();

        RouteRoundMusic(scene);

        // Даём YG2 один кадр на инициализацию
        StartCoroutine(DelayedMenuUpdate());
    }

    private void RouteRoundMusic(Scene scene)
    {
        int map = RoundMaps.SceneId(scene);
        if (map == roundMusicMap) return;
        mapLoader.CancelMusicLoad();
        roundMusicMap = map;
        if (map >= 0 && RoundMapLoader.NeedsDownload(map))
            StartCoroutine(LoadRoundMusicAfterHud(map));
    }

    private IEnumerator LoadRoundMusicAfterHud(int map)
    {
        yield return null;
        yield return new WaitForEndOfFrame();
        if (roundMusicMap != map) yield break;

        yield return mapLoader.FetchMusic(map, clip =>
        {
            if (roundMusicMap != map) return;
            if (clip != null) BackgroundMusicPlayer.SupplyBundledRoundClip(map, clip);
            else roundMusicMap = -1;
        });
    }

    private void ResetGameplayRuntimeState()
    {
        HoleParent.totalScore = 0;
        HoleParent.holeList.Clear();
        EnemyController.count = 0;
        GamingManager?.ResetForNewGame();
    }

    private IEnumerator DelayedMenuUpdate()
    {
        yield return null;        // ждём один кадр

        if (IsInGame)
        {
            if (GamingManager != null)
                GamingManager.UpdateUI();
        }
        else
        {
            if (MainMenuController != null)
                MainMenuController.UpdateMainMenu();
            if (showInterAdWhenMenuReady)
            {
                showInterAdWhenMenuReady = false;
                YG2.InterstitialAdvShow();
            }
        }
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;
}
