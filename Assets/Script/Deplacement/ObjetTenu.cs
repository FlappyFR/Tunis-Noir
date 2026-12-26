using UnityEngine;

/// <summary>Garde l'objet de MainsOccupees dans la main, une fois la main à sa place définitive.</summary>
[DefaultExecutionOrder(101)] // après MainsIK et AdoucirMembres
[RequireComponent(typeof(MainsOccupees))]
[DisallowMultipleComponent]
public class ObjetTenu : MonoBehaviour
{
    private MainsOccupees mains;
    private void Awake() => mains = GetComponent<MainsOccupees>();
    private void LateUpdate() => mains.PlacerLObjet();
}
