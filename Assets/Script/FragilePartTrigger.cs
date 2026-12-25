using System;
using UnityEngine;

/// <summary>
/// Posé (par le code) sur la forme de collision d'une pièce fragile encore accrochée, comme un rétroviseur.
/// Cette forme est un « trigger » : elle détecte l'obstacle sans arrêter la voiture.
/// </summary>
public class FragilePartTrigger : MonoBehaviour
{
    public event Action<Collider> Touched;

    private void OnTriggerEnter(Collider other) => Touched?.Invoke(other);
    // Déjà contre l'obstacle à l'arrêt, puis la voiture accélère
    private void OnTriggerStay(Collider other) => Touched?.Invoke(other);
}
