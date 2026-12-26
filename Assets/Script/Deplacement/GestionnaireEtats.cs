using System;
using UnityEngine;

/// <summary>Partie du corps utilisée. Deux actions sur deux canaux différents peuvent se faire en même temps.</summary>
public enum Canal { Corps, Haut, Regard }

/// <summary>Priorités de docs/DEPLACEMENT.md, partie 12.</summary>
public static class Priorites
{
    public const int HorsDeCombat = 100, KO = 95, CorpsEffondre = 90, Choc = 80, SeRelever = 70, Geste = 60,
                     EnLAir = 50, Nager = 50, Suspendu = 50, AuVolant = 50, ACouvert = 40, Deplacement = 30, Pivot = 20, Attente = 10;
}

/// <summary>
/// Un état du corps (grimper, rouler, conduire...). Le script qui le possède le prépare une fois, puis le demande à GestionnaireEtats.
/// </summary>
public sealed class Etat
{
    public readonly string Nom;
    public readonly int Priorite;
    public Canal Canal = Canal.Corps;
    /// <summary>Durée prévue, en secondes. 0 = sans limite. Au-delà du double, le gestionnaire l'arrête et écrit une alerte.</summary>
    public float Duree;
    /// <summary>Le gestionnaire le termine tout seul à la fin de la durée.</summary>
    public bool FinAutomatique;
    /// <summary>L'état déplace le corps lui-même : les ordres de marche sont ignorés.</summary>
    public bool PiloteLeCorps;
    /// <summary>L'état a besoin des bras : l'arme passe au repos, une recharge est annulée.</summary>
    public bool PrendLeHaut;
    /// <summary>Temps après la fin avant de pouvoir de nouveau viser ou tirer.</summary>
    public float DelaiDuHaut;
    /// <summary>Durée du mélange d'animation à l'entrée, en secondes.</summary>
    public float Melange = 0.15f;
    /// <summary>Le joueur peut reprendre la main après cette part de la durée.</summary>
    public float PartEngagee = 0.7f;
    /// <summary>Poids de l'IK pendant cet état. null = ceux de l'allure.</summary>
    public Poids? IK;
    /// <summary>Les pieds posés restent fixés au sol pendant cet état.</summary>
    public bool VerrouillerLesPieds;
    /// <summary>Refusé si cette condition est fausse, quelle que soit la priorité.</summary>
    public Func<bool> Condition;
    public Action Debut;
    /// <summary>Toujours appelé une fois : l'état nettoie derrière lui. vrai = il a été interrompu.</summary>
    public Action<bool> Fin;

    public float Commence { get; internal set; }
    public bool EnCours { get; internal set; }
    public float Temps => EnCours ? Time.time - Commence : 0f;
    public float Progression => Duree > 0f ? Mathf.Clamp01(Temps / Duree) : 0f;

    public Etat(string nom, int priorite) { Nom = nom; Priorite = priorite; }
    public override string ToString() => $"{Nom} ({Priorite})";
}

/// <summary>
/// Décide seul de ce que fait le corps. Tous les autres scripts lui DEMANDENT la permission.
///  - une priorité plus haute interrompt tout de suite ; égale ou plus basse, elle est refusée ou attend 0,15 s ;
///  - un geste engagé va jusqu'au bout, mais le joueur peut reprendre la main pendant ses 30 derniers pour cent ;
///  - un état qui dure deux fois trop longtemps est arrêté : le joueur ne reste jamais bloqué.
/// Marcher, tomber et attendre ne se demandent pas : ils viennent de MoteurDeplacement et servent de fond.
/// </summary>
[DefaultExecutionOrder(-9)] // avant les commandes et le moteur
[RequireComponent(typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class GestionnaireEtats : MonoBehaviour
{
    /// <summary>Une commande refusée est gardée ce temps-là, en secondes.</summary>
    public const float Memoire = 0.15f;

    /// <summary>État demandé en cours sur le corps entier, ou null (marche, chute, attente).</summary>
    public Etat Corps => enCours[(int)Canal.Corps];
    public Etat Haut => enCours[(int)Canal.Haut];
    public Etat Regard => enCours[(int)Canal.Regard];
    /// <summary>État gardé en mémoire, en attente d'être accepté.</summary>
    public Etat EnMemoire { get; private set; }
    /// <summary>Nombre d'états arrêtés parce qu'ils duraient trop longtemps (doit rester à 0).</summary>
    public int Alertes { get; private set; }

    public string Nom => Corps != null ? Corps.Nom : NomDuFond;
    public int Priorite => Corps != null ? Corps.Priorite : PrioriteDuFond;
    /// <summary>Les bras sont libres : on peut viser, tirer, recharger, changer d'arme.</summary>
    public bool HautLibre => (Corps == null || !Corps.PrendLeHaut) && Time.time >= hautLibreA;

    /// <summary>L'état du corps change : ancien, nouveau (null = marche, chute ou attente).</summary>
    public event Action<Etat, Etat> EtatChange;
    /// <summary>Un état a besoin des bras : l'arme doit passer au repos et la recharge s'arrêter.</summary>
    public event Action HautPris;

    private MoteurDeplacement moteur;
    private readonly Etat[] enCours = new Etat[3];
    private float finDeMemoire, hautLibreA = float.NegativeInfinity;

    private void Awake() => moteur = GetComponent<MoteurDeplacement>();

    private int PrioriteDuFond => moteur.Pilote ? Priorites.Attente
        : !moteur.AuSol ? Priorites.EnLAir
        : moteur.Allure != Allure.Immobile ? Priorites.Deplacement : Priorites.Attente;

    private string NomDuFond => !moteur.AuSol ? "En l'air" : moteur.Glisse ? "Glisse" : moteur.Allure switch
    {
        Allure.Immobile => moteur.EstAccroupi ? "Accroupi, immobile" : "Immobile",
        Allure.AccroupiRapide => "Accroupi rapide",
        _ => moteur.Allure.ToString(),
    };

    /// <summary>
    /// Demande à passer dans cet état. memoriser : si c'est refusé, la demande est retentée pendant 0,15 s.
    /// Renvoie vrai si l'état commence maintenant.
    /// </summary>
    public bool Demander(Etat etat, bool memoriser = false)
    {
        if (etat == null || etat.EnCours) return false;
        if (Accepte(etat)) { Commencer(etat); return true; }
        if (memoriser)
        {
            EnMemoire = etat;
            finDeMemoire = Time.time + Memoire;
        }
        return false;
    }

    /// <summary>La demande serait-elle acceptée maintenant ?</summary>
    public bool Accepte(Etat etat)
    {
        if (!isActiveAndEnabled || (etat.Condition != null && !etat.Condition())) return false;
        var actuel = enCours[(int)etat.Canal];
        if (actuel != null) return etat.Priorite > actuel.Priorite || (Engage(actuel) == false && etat.Priorite >= Priorites.Deplacement);
        return etat.Canal != Canal.Corps || etat.Priorite >= PrioriteDuFond;
    }

    // Un geste (60) est engagé jusqu'à ses 30 derniers pour cent. Les états plus forts vont toujours jusqu'au bout.
    private static bool Engage(Etat e) => e.Priorite != Priorites.Geste || e.Duree <= 0f || e.Progression < e.PartEngagee;

    private void Commencer(Etat etat)
    {
        int canal = (int)etat.Canal;
        var ancien = enCours[canal];
        if (ancien != null) Finir(ancien, true);
        enCours[canal] = etat;
        etat.EnCours = true;
        etat.Commence = Time.time;
        if (EnMemoire == etat) EnMemoire = null;
        if (etat.Canal == Canal.Corps)
        {
            moteur.Pilote = etat.PiloteLeCorps;
            if (etat.PrendLeHaut)
            {
                if (Haut != null) { var h = Haut; enCours[(int)Canal.Haut] = null; Finir(h, true); }
                HautPris?.Invoke();
            }
            EtatChange?.Invoke(ancien, etat);
        }
        etat.Debut?.Invoke();
    }

    /// <summary>L'état est fini (appelé par le script qui le possède). Sans effet s'il n'est plus en cours.</summary>
    public void Terminer(Etat etat)
    {
        if (etat == null || !etat.EnCours) return;
        Retirer(etat, false);
    }

    /// <summary>L'état est coupé avant la fin (il lâche prise, il perd l'équilibre).</summary>
    public void Interrompre(Etat etat)
    {
        if (etat != null && etat.EnCours) Retirer(etat, true);
    }

    /// <summary>Arrête tout de suite ce que fait le corps, quelle que soit la priorité (téléportation, respawn).</summary>
    public void ToutArreter()
    {
        EnMemoire = null;
        for (int i = 0; i < enCours.Length; i++) if (enCours[i] != null) Retirer(enCours[i], true);
        hautLibreA = float.NegativeInfinity;
    }

    private void Retirer(Etat etat, bool interrompu)
    {
        enCours[(int)etat.Canal] = null;
        if (etat.Canal == Canal.Corps) moteur.Pilote = false;
        Finir(etat, interrompu);
        if (etat.Canal == Canal.Corps) EtatChange?.Invoke(etat, Corps);
    }

    private void Finir(Etat etat, bool interrompu)
    {
        etat.EnCours = false;
        if (etat.PrendLeHaut && etat.DelaiDuHaut > 0f) hautLibreA = Time.time + etat.DelaiDuHaut;
        etat.Fin?.Invoke(interrompu);
    }

    private void Update()
    {
        for (int i = 0; i < enCours.Length; i++)
        {
            var e = enCours[i];
            if (e == null) continue;
            if (e.Duree > 0f && e.FinAutomatique && e.Temps >= e.Duree) { Retirer(e, false); continue; }
            if (e.Duree > 0f && e.Temps > e.Duree * 2f + 0.1f)
            {
                Alertes++;
                Debug.LogWarning($"GestionnaireEtats : « {e.Nom} » dure {e.Temps:0.0} s au lieu de {e.Duree:0.0} s. Retour à immobile.", this);
                Retirer(e, true);
                continue;
            }
            // Le fond reprend la main : marcher interrompt un pivot, tomber fait quitter un couvert
            if (e.Canal == Canal.Corps && !e.PiloteLeCorps && PrioriteDuFond > e.Priorite) Retirer(e, true);
        }

        // Le joueur bouge pendant les 30 derniers pour cent d'un geste : il reprend la main
        if (Corps != null && Corps.Priorite == Priorites.Geste && !Engage(Corps) && moteur.DirectionVoulue.sqrMagnitude > 0.01f) Retirer(Corps, false);

        if (EnMemoire == null) return;
        var attente = EnMemoire;
        if (Time.time > finDeMemoire) EnMemoire = null;
        else if (Accepte(attente)) Commencer(attente);
    }

    private void OnDisable() => ToutArreter();
}
