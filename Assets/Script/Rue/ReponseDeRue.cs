using UnityEngine;

/// <summary>
/// Quelqu'un de la bande se souvient et se prépare : sa vieille blessure revient avec lui (Rancunes), et si le quartier parle de la manière du joueur
/// (SignatureTireur), un garde ou un lieutenant sur trois s'équipe en conséquence. Tout se voit sur lui avant le combat.
/// </summary>
[RequireComponent(typeof(CombattantPNJ))]
[DisallowMultipleComponent]
public class ReponseDeRue : MonoBehaviour
{
    private CombattantPNJ combattant;
    private ArmePNJ arme;
    private FichePNJ fiche;
    private bool aFaire = true, casque, gilet, deuxieme;

    /// <summary>Ce à quoi il s'est préparé.</summary>
    public Signature Prepare { get; private set; }

    private void Awake() { combattant = GetComponent<CombattantPNJ>(); arme = GetComponent<ArmePNJ>(); fiche = FichePNJ.De(gameObject); }
    private void OnEnable() => HeureJeu.NouveauJour += Demain;
    private void OnDisable() => HeureJeu.NouveauJour -= Demain;
    private void Demain(int jour) => aFaire = true;

    private void Start() { if (TryGetComponent<EtatBlesse>(out var e)) Rancunes.Appliquer(e); }

    private void Update()
    {
        // On ne change pas de tenue au milieu d'un combat
        if (!aFaire || combattant.Choix != Decision.Calme) return;
        aFaire = false;
        string quartier = Quartier.De(transform.position);
        var s = SignatureTireur.Reponse(quartier);
        SePreparer(s != Signature.Aucune && SignatureTireur.SePrepare(quartier, fiche) ? s : Signature.Aucune);
    }

    private void SePreparer(Signature s)
    {
        if (s == Prepare) return;
        Prepare = s;
        // D'abord, ranger ce qu'il avait sorti pour l'ancienne signature
        if (casque || gilet)
        {
            var p = Protection.De(gameObject);
            p.Mettre(casque ? TypeDeCasque.Aucun : p.Casque, gilet ? TypeDeGilet.Aucun : p.Gilet);
            casque = gilet = false;
        }
        if (deuxieme) { arme.RetirerLaDeuxieme(); deuxieme = false; }
        (combattant.Prudent, combattant.Mobile, combattant.TenteSaChance) = (s == Signature.Genoux, s == Signature.Tete, s == Signature.SansTuer);
        switch (s)
        {
            case Signature.Tete:
            {
                var p = Protection.De(gameObject);
                if (p.Casque == TypeDeCasque.Aucun) { p.Mettre(TypeDeCasque.PareBalles, p.Gilet); casque = true; }
                break;
            }
            case Signature.Coeur:
            {
                var p = Protection.De(gameObject);
                if (p.Gilet == TypeDeGilet.Aucun) { p.Mettre(p.Casque, fiche.Rang == RangDeBande.Lieutenant ? TypeDeGilet.Lourd : TypeDeGilet.Leger); gilet = true; }
                break;
            }
            case Signature.Bras:
                if (arme.Deuxieme == null && arme.Portee != null) { arme.DonnerLaDeuxieme(arme.Portee.Fiche); deuxieme = true; }
                break;
        }
    }
}
