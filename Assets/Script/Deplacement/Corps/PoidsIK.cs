using System;
using UnityEngine;

/// <summary>Force de chaque correction d'IK, de 0 à 1.</summary>
[Serializable]
public struct Poids
{
    [Range(0f, 1f)] public float pieds, regard, mainsDecor, mainArme;
    public Poids(float pieds, float regard, float mainsDecor, float mainArme) { this.pieds = pieds; this.regard = regard; this.mainsDecor = mainsDecor; this.mainArme = mainArme; }
}

/// <summary>
/// Applique le tableau des poids de l'IK (docs/DEPLACEMENT.md, partie 11), avec des transitions de 0,2 s.
/// Un geste peut imposer les siens avec Etat.IK.
/// </summary>
[DefaultExecutionOrder(30)]
[DisallowMultipleComponent]
public class PoidsIK : MonoBehaviour
{
    [Header("Pieds, regard, mains sur le décor, main gauche sur l'arme")]
    public Poids immobile = new Poids(1f, 1f, 0f, 0f);
    public Poids marche = new Poids(1f, 1f, 1f, 0f);
    public Poids trot = new Poids(0.8f, 0.8f, 0f, 0f);
    public Poids sprint = new Poids(0.4f, 0.4f, 0f, 0f);
    public Poids accroupi = new Poids(1f, 0.8f, 1f, 0f);
    public Poids accroupiRapide = new Poids(0.8f, 0.6f, 0f, 0f);
    public Poids enLAir = new Poids(0f, 0.6f, 0f, 0f);
    public Poids armeLevee = new Poids(1f, 1f, 0f, 1f);
    public Poids effondre = new Poids(0f, 0f, 0f, 0f);
    [Tooltip("Un poids ne saute jamais : il met ce temps pour aller de 0 à 1.")] public float duree = 0.2f;
    [Tooltip("Reprise des pieds à la réception d'un saut.")] public float dureeReception = 0.1f;

    public Poids Actuel => actuel;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Poids actuel;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        actuel = immobile;
    }

    /// <summary>Repart directement avec les poids voulus (téléportation).</summary>
    public void Caler() => actuel = Voulu();

    private Poids Voulu()
    {
        if (!moteur.enabled && (etats == null || etats.Corps == null)) return effondre;
        if (etats != null && etats.Corps != null && etats.Corps.IK.HasValue) return etats.Corps.IK.Value;
        if (!moteur.AuSol) return enLAir;
        if (moteur.FaceVers != Vector3.zero) return armeLevee;
        return moteur.Allure switch
        {
            Allure.Immobile => moteur.EstAccroupi ? accroupi : immobile,
            Allure.Marche => marche,
            Allure.Trot => trot,
            Allure.Sprint => sprint,
            Allure.AccroupiRapide => accroupiRapide,
            _ => accroupi,
        };
    }

    private void LateUpdate()
    {
        var v = Voulu();
        float pas = Time.deltaTime / Mathf.Max(0.01f, duree);
        actuel.pieds = Mathf.MoveTowards(actuel.pieds, v.pieds, v.pieds > actuel.pieds && actuel.pieds < 0.35f ? Time.deltaTime / dureeReception : pas);
        actuel.regard = Mathf.MoveTowards(actuel.regard, v.regard, pas);
        actuel.mainsDecor = Mathf.MoveTowards(actuel.mainsDecor, v.mainsDecor, pas);
        actuel.mainArme = Mathf.MoveTowards(actuel.mainArme, v.mainArme, pas);
    }
}
