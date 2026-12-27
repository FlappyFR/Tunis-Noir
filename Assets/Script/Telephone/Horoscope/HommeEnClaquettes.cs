using UnityEngine;

/// <summary>
/// « Méfie-toi d'un homme en claquettes » (docs/TELEPHONE.md, partie 15). Un vrai passant de la rue se met à suivre le joueur, à distance, claquettes aux pieds.
/// S'il est regardé, il s'arrête et regarde ailleurs. Au bout de trois rues, il s'approche, demande l'heure, remercie et s'en va. Il n'est jamais dangereux.
/// </summary>
[DisallowMultipleComponent]
public class HommeEnClaquettes : MonoBehaviour
{
    public enum Etape { Suit, FaitSemblant, SApproche, Attend, SEnVa }

    [Tooltip("Une « rue » : tant de mètres parcourus par le joueur, ou un vrai virage après un tiers de ce chemin.")] [SerializeField] private float uneRue = 55f;
    [SerializeField] private float derriere = 11f;

    public Etape Actuelle { get; private set; }
    /// <summary>Rues déjà faites derrière lui.</summary>
    public int Rues { get; private set; }

    private CorpsPNJ corps;
    private PedestrianAI ia;
    private Transform joueur;
    private Vector3 avant, cap;
    private float chemin, depuis, cote, perdu;

    /// <summary>Un passant adulte et calme, entre 14 et 60 m, que le joueur ne voit pas. Null : personne pour l'instant.</summary>
    public static HommeEnClaquettes Choisir(GameObject joueur)
    {
        PedestrianAI mieux = null;
        float proche = 60f;
        foreach (var p in PedestrianAI.All)
        {
            if (p == null || !p.isActiveAndEnabled || p.Corps == null || !p.Corps.Valide || !p.Corps.Debout || p.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle)) continue;
            float d = Vector3.Distance(p.transform.position, joueur.transform.position);
            if (d < 14f || d > proche || FichePNJ.De(p.gameObject).Policier || p.TryGetComponent<CombattantPNJ>(out _) || Discretion.Vue(p.transform.position, joueur.transform, p.transform, 0.4f, 14f)) continue;
            (mieux, proche) = (p, d);
        }
        return mieux != null ? Suivre(mieux.Corps, joueur) : null;
    }

    /// <summary>Cette personne-là.</summary>
    public static HommeEnClaquettes Suivre(CorpsPNJ c, GameObject joueur)
    {
        var h = c.gameObject.AddComponent<HommeEnClaquettes>();
        (h.corps, h.joueur) = (c, joueur.transform);
        (h.avant, h.cap) = (joueur.transform.position, joueur.transform.forward);
        if (c.TryGetComponent(out h.ia) && h.ia.enabled) h.ia.enabled = false; else h.ia = null;
        c.Animation.PiedPose += h.Claquer;
        return h;
    }

    private void Claquer(int pied)
    {
        var sons = ReglagesTelephone.ParDefaut.claquettes;
        if (sons != null) SonsDuJeu.Jouer(sons, transform.position, 2f, 26f, corps.Moteur.VitesseSol > 0.4f ? 0.9f : 0.4f);
    }

    private void OnDestroy() { if (corps != null && corps.Animation != null) corps.Animation.PiedPose -= Claquer; }
    private void Finir() { if (corps != null) corps.FaceVers = Vector3.zero; if (ia != null) ia.enabled = true; Destroy(this); }
    private void Passer(Etape e) => (Actuelle, depuis) = (e, 0f);

    private void Update()
    {
        if (joueur == null || corps == null || !corps.Debout) { Finir(); return; } // renversé, blessé : l'histoire s'arrête là
        float dt = Time.deltaTime;
        depuis += dt;
        Vector3 vers = Vector3.ProjectOnPlane(joueur.position - transform.position, Vector3.up);
        float d = vers.magnitude;
        bool aPied = joueur.TryGetComponent<ThirdPersonController>(out var p) && p.isActiveAndEnabled;
        // Des coups de feu, une arme sortie, une voiture : il a mieux à faire
        if (Affrontement.EnCours || !aPied || joueur.TryGetComponent<InventaireArmes>(out var arme) && arme.CaseVoulue != 0 && d < 20f || d > 90f) perdu += dt; else perdu = 0f;
        if (perdu > (Affrontement.EnCours ? 0f : 3f)) { Finir(); return; }
        Compter(dt);
        switch (Actuelle)
        {
            case Etape.Suit:
                if (Rues >= 3) { Passer(Etape.SApproche); break; }
                if (Regarde(vers, d)) { Passer(Etape.FaitSemblant); break; }
                Marcher(vers, d > derriere + 1.5f ? Mathf.Clamp(1.2f + (d - derriere) * 0.24f, 1.2f, 4.4f) : d > derriere ? 1.1f : 0f, vers);
                break;
            case Etape.FaitSemblant:
                // Il s'arrête, et le ciel devient très intéressant
                Vector3 ailleurs = Quaternion.Euler(0f, 75f, 0f) * vers.normalized;
                Marcher(Vector3.zero, 0f, ailleurs);
                corps.Regard.Attirer(1, transform.position + ailleurs * 6f + Vector3.up * 4f, 0.3f);
                if (depuis > 2.2f && !Regarde(vers, d) || depuis > 9f) Passer(Etape.Suit);
                break;
            case Etape.SApproche:
                corps.Regard.Attirer(1, joueur.position + Vector3.up * 1.6f, 0.3f);
                Marcher(vers, d > 1.75f ? d > 6f ? 2.6f : 1.5f : 0f, vers);
                if (d <= 1.9f) { SousTitres.Dire("", "Khouya, t'as l'heure ?", 0f, transform); Passer(Etape.Attend); }
                else if (depuis > 40f) Passer(Etape.SEnVa);
                break;
            case Etape.Attend:
                corps.Regard.Attirer(1, joueur.position + Vector3.up * 1.6f, 0.3f);
                Marcher(Vector3.zero, 0f, vers);
                if (depuis > 3.2f) { SousTitres.Dire("", "Merci.", 0f, transform); Passer(Etape.SEnVa); }
                break;
            case Etape.SEnVa:
                Marcher(-vers, depuis > 0.8f ? 1.4f : 0f, -vers);
                if (depuis > 12f) Finir();
                break;
        }
    }

    private void Marcher(Vector3 direction, float vitesse, Vector3 face)
    {
        Vector3 sens = vitesse > 0f ? Evitement.Chercher(transform, direction, ref cote) : Vector3.zero;
        corps.Avancer(sens, vitesse, face);
        corps.FaceVers = vitesse > 0f ? Vector3.zero : face;
    }

    // La caméra du joueur est tournée vers lui, et rien ne le cache
    private bool Regarde(Vector3 vers, float d)
    {
        var oeil = RepereDeLieu.Oeil;
        if (oeil == null || d > 35f) return false;
        Vector3 v = transform.position + Vector3.up * 1.2f - oeil.transform.position;
        return Vector3.Angle(oeil.transform.forward, v) < 24f && Discretion.Vue(transform.position, joueur, transform, 0.3f, 0f);
    }

    private void Compter(float dt)
    {
        if (Actuelle is not (Etape.Suit or Etape.FaitSemblant)) return;
        Vector3 pas = Vector3.ProjectOnPlane(joueur.position - avant, Vector3.up);
        avant = joueur.position;
        if (pas.magnitude > 3f) return; // téléporté
        chemin += pas.magnitude;
        if (pas.magnitude < 0.3f * dt) return;
        bool virage = chemin > uneRue / 3f && Vector3.Angle(cap, pas) > 60f;
        if (chemin < uneRue && !virage) { if (chemin < 3f) cap = pas.normalized; return; }
        Rues++;
        (chemin, cap) = (0f, pas.normalized);
    }
}
