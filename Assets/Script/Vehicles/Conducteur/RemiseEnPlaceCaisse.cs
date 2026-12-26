using UnityEngine;

/// <summary>Avant tout autre script et avant la physique : enlève le décalage visible ajouté par ReponseCaisse à l'image précédente.</summary>
[DefaultExecutionOrder(-1000)]
[AddComponentMenu("")]
public class RemiseEnPlaceCaisse : MonoBehaviour
{
    internal ReponseCaisse Caisse;
    private void FixedUpdate() { if (Caisse != null) Caisse.Remettre(); }
    private void Update() { if (Caisse != null) Caisse.Remettre(); }
}
