using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Starts a tower preview as soon as the user presses a Canvas shop button.</summary>
public class TowerShopButton : MonoBehaviour, IPointerDownHandler
{
    [SerializeField] private TowerPlacementController placementController;
    [SerializeField] private int towerIndex;

    public void Configure(TowerPlacementController controller, int index)
    {
        placementController = controller;
        towerIndex = index;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && placementController != null)
            placementController.StartPlacementByIndex(towerIndex);
    }
}
