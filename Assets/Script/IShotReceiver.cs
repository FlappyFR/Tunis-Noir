using UnityEngine;

/// <summary>Quelque chose qui réagit à l'endroit exact où une balle le touche (vitre, moteur). Appelé par PlayerWeapons.</summary>
public interface IShotReceiver
{
    void OnShot(Vector3 point, Vector3 direction);
}
