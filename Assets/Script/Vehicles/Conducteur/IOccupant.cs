using UnityEngine;

/// <summary>Ce que EntreeSortie attend de celui qui monte ou descend : le joueur (PlayerVehicleInteraction) ou un passager (PassagerVoiture).</summary>
public interface IOccupant
{
    EnterableVehicle CurrentVehicle { get; }
    /// <summary>Il monte à droite, reste à cette place et ne touche pas au volant.</summary>
    bool ResteADroite { get; }
    float Rayon { get; }
    float Taille { get; }
    bool VeutRouler { get; }
    bool VeutMarcher { get; }

    void Embarquer(EnterableVehicle voiture);
    void Demarrer();
    void PrendreLeVolant();
    void LacherLeVolant();
    void Debarquer(Vector3 pieds, Quaternion rotation);
    bool SolSous(Vector3 point, EnterableVehicle voiture, out float y);
    bool PlaceLibre(Vector3 pieds, float rayon, float hauteur, EnterableVehicle voiture);
}
