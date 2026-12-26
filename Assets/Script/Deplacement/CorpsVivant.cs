using UnityEngine;

/// <summary>Tout ce qui rend le corps vivant (docs/DEPLACEMENT.md, partie 13). À poser sur un personnage : il ajoute le reste tout seul.</summary>
[DisallowMultipleComponent]
public class CorpsVivant : MonoBehaviour
{
    private void Awake()
    {
        Avec<Respiration>();
        Avec<Clignement>();
        Avec<Equilibre>();
        Avec<MainsOccupees>();
        Avec<AttentesVariees>();
        Avec<BruitsDePas>();
        Avec<SanteVisible>();
        Avec<Desequilibre>();
        Avec<MarcherAvec>();
        Avec<CorpsEtMeteo>();
    }

    private void Avec<T>() where T : Component { if (!TryGetComponent<T>(out _)) gameObject.AddComponent<T>(); }
}
