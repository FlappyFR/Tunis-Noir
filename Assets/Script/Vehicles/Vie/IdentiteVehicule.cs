using UnityEngine;

/// <summary>
/// Le numéro personnel d'un véhicule : toujours le même pour une voiture posée dans la scène ou appartenant au joueur, tiré au sort pour la circulation.
/// Ampoule grillée, défauts : tout ce qui rend une voiture unique part de lui.
/// </summary>
[DisallowMultipleComponent]
public class IdentiteVehicule : MonoBehaviour
{
    private int numero;
    private bool impose;
    private Vector3 depart;

    private void Awake() => depart = transform.position;

    public int Numero
    {
        get
        {
            if (numero != 0) return numero;
            // Voiture du joueur : son identifiant dans la sauvegarde. Sinon : son nom et sa place de départ
            string cle = TryGetComponent(out VoitureDuJoueur v) ? v.Cle : $"{name}/{Mathf.RoundToInt(depart.x * 2f)}/{Mathf.RoundToInt(depart.z * 2f)}";
            unchecked
            {
                uint n = 2166136261;
                foreach (char c in cle) n = (n ^ c) * 16777619;
                numero = (int)(n & 0x7fffffff) | 1;
            }
            return numero;
        }
        set { numero = value; impose = true; }
    }
    /// <summary>Numéro donné par un essai ou une sauvegarde.</summary>
    public bool Impose => impose;

    public static IdentiteVehicule De(Component c) => c.TryGetComponent(out IdentiteVehicule i) ? i : c.gameObject.AddComponent<IdentiteVehicule>();
}
