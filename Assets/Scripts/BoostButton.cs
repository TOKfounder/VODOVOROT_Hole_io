using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class BoostButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool isHolding;
    [SerializeField] private Image artwork;
    [SerializeField] private Sprite resting, held;
    private int? pointer;
    private bool keyboardHeld;

    public void OnPointerDown(PointerEventData eventData)
    {
        if (pointer.HasValue || YG.YG2.nowAdsShow || YG.YG2.isPauseGame)
            return;
        pointer = eventData.pointerId;
        isHolding = true;
        UpdateArtwork();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (pointer != eventData.pointerId)
            return;
        pointer = null;
        isHolding = false;
        UpdateArtwork();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // Touch is captured until it ends. A mouse can cancel by leaving its target.
        if (eventData.pointerId < 0)
            OnPointerUp(eventData);
    }

    public void ShowKeyboardBoost(bool active)
    {
        keyboardHeld = active;
        UpdateArtwork();
    }

    public void ResetInput()
    {
        pointer = null;
        isHolding = keyboardHeld = false;
        UpdateArtwork();
    }

    private void UpdateArtwork()
    {
        if (!artwork || !resting || !held)
            return;
        bool active = isHolding || keyboardHeld;
        Sprite value = active ? held : resting;
        if (artwork.sprite != value)
            artwork.sprite = value;
        Color tint = active && resting == held ? new Color32(112, 240, 221, 255) : Color.white;
        if (artwork.color != tint)
            artwork.color = tint;
    }

    private void OnDisable() => ResetInput();
    private void OnRectTransformDimensionsChange() => ResetInput();

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
            ResetInput();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            ResetInput();
    }
}
