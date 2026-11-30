using UnityEngine;
using UnityEngine.UI;
using Vodovorot.RoundExperience;
using YG;

public sealed class TutorialController : MonoBehaviour
{
    [SerializeField] private GamingManager game;
    [SerializeField] private GameObject tutorialCanvas;
    [SerializeField] private TutorialPrompt[] prompts;
    private float boostCueTime;
    private bool showPractice;

    private void OnEnable()
    {
        foreach (TutorialPrompt prompt in prompts)
            prompt.Skip.onClick.AddListener(Skip);
        game.DirectPlayerAbsorbed += OnAbsorbed;
    }

    private void Start() => Refresh();

    private void Update()
    {
        if (game.HasRoundEnded)
            boostCueTime = 0f;
        else if (!game.IsRoundSuspended && boostCueTime > 0f)
            boostCueTime -= Time.deltaTime;
        Refresh();
    }

    private void Refresh()
    {
        bool practice = game.PracticeActive;
        bool visible = !game.HasRoundEnded && !game.IsRoundSuspended && (practice || boostCueTime > 0f);
        tutorialCanvas.SetActive(visible);
        if (!visible)
            return;
        showPractice = practice;
        bool mobile = YG2.envir.isMobile;
        foreach (TutorialPrompt prompt in prompts)
            prompt.Show(prompt.Mobile == mobile, showPractice, YG2.saves.langRu);
    }

    private void OnAbsorbed(FallingObject item, int amount)
    {
        if (!game.PracticeActive)
            return;

        boostCueTime = 3.5f;
        game.CompletePractice();
        Refresh();
    }

    private void Skip()
    {
        if (game.IsRoundSuspended)
            return;
        game.CompletePractice();
        Refresh();
    }

    private void OnDisable()
    {
        foreach (TutorialPrompt prompt in prompts)
            if (prompt.Skip != null)
                prompt.Skip.onClick.RemoveListener(Skip);
        if (game != null)
            game.DirectPlayerAbsorbed -= OnAbsorbed;
    }
}
