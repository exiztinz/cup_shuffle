using UnityEngine;
using UnityEngine.EventSystems;

public class CupClickHandler : MonoBehaviour, IPointerClickHandler
{
    private CupShuffleManager manager;

    void Start()
    {
        manager = FindFirstObjectByType<CupShuffleManager>();
        if (manager == null)
            Debug.LogError("[CupClickHandler] CupShuffleManager not found in scene.");
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        manager?.HandlePlayerChoice(gameObject);
    }
}
