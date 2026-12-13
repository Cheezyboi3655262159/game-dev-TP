using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Selects a tower slot and starts a cursor-following preview.</summary>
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
