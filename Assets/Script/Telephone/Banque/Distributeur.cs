using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Un distributeur de billets, dans la rue : le seul endroit où déposer et retirer (docs/TELEPHONE.md, partie 9).
/// Glisser le prefab Assets/Environment/Distributeur/Distributeur dans la scène, dos au mur. AuDistributeur fait le reste.
/// </summary>
[DisallowMultipleComponent]
public class Distributeur : MonoBehaviour
{
    public Transform ecran, clavier, fente, carte, debout, volet;
    [Tooltip("Ce que montre son écran.")] public Text texte;

    public static readonly List<Distributeur> Tous = new List<Distributeur>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Tous.Clear();

    private const string Accueil = "DAR FLOUS\n\nInsérez votre carte";
    private Vector3 ferme;
    private float ouverture;

    /// <summary>Vers où regarde celui qui s'en sert.</summary>
    public Vector3 Face => Vector3.ProjectOnPlane(fente.position - debout.position, Vector3.up).normalized;
    /// <summary>Le volet des billets.</summary>
    public bool Ouvert { get; set; }
    public float Ouverture => ouverture;

    private void OnEnable() { Tous.Add(this); if (volet != null) ferme = volet.localPosition; Afficher(null); }
    private void OnDisable() => Tous.Remove(this);

    public void Afficher(string quoi) { if (texte != null) texte.text = string.IsNullOrEmpty(quoi) ? Accueil : quoi; }

    private void Update()
    {
        float but = Ouvert ? 1f : 0f;
        if (ouverture == but || volet == null) return;
        ouverture = Mathf.MoveTowards(ouverture, but, Time.deltaTime / 0.3f);
        // Il glisse vers le haut, derrière son cadre
        volet.localPosition = ferme + transform.InverseTransformVector(Vector3.up * (0.021f * ouverture));
        volet.localScale = new Vector3(1f, 1f - 0.9f * ouverture, 1f);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected() { if (debout != null) { Gizmos.color = Color.green; Gizmos.DrawWireSphere(debout.position, 0.25f); } }
#endif
}
