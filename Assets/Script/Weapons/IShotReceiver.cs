using UnityEngine;

/// <summary>Quelque chose qui réagit à l'endroit exact où une balle le touche (vitre, moteur). Appelé par ArmeAFeu.</summary>
public interface IShotReceiver
{
    /// <summary>Renvoie vrai si c'est une vitre qui a été touchée (elle montre ses propres dégâts : pas de trou à ajouter).</summary>
    bool OnShot(Vector3 point, Vector3 direction);
}
