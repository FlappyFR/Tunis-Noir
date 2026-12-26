using UnityEngine;

/// <summary>
/// La main qui presse une plaie (docs/REACTIONS_AUX_BALLES.md, partie 4). Elle vise le vrai point d'impact, le suit avec l'os,
/// et le quitte un instant toutes les 3 à 6 secondes pour le regarder. Donne seulement une cible à MainsIK.
/// </summary>
[DefaultExecutionOrder(40)] // avant MainsIK
[RequireComponent(typeof(MainsIK), typeof(Squelette))]
[DisallowMultipleComponent]
public class MainPlaie : MonoBehaviour
{
    [Tooltip("Force de l'IK sur la plaie. À 0,8 la paume resterait à 4 cm de la plaie.")] [Range(0f, 1f)] [SerializeField] private float poids = 0.97f;
    [Tooltip("Temps pour atteindre la plaie (min, max), en secondes.")] [SerializeField] private Vector2 duree = new Vector2(0.25f, 0.45f);
    [Tooltip("Il décolle la main pour la regarder, toutes les tant de secondes (min, max).")] [SerializeField] private Vector2 intervalle = new Vector2(3f, 6f);

    /// <summary>Plaie pressée en ce moment, ou null.</summary>
    public Blessures.Plaie Plaie { get; private set; }
    /// <summary>Main utilisée : 0 gauche, 1 droite, -1 aucune. Les deux mains : DeuxMains.</summary>
    public int Main { get; private set; } = -1;
    public bool DeuxMains { get; private set; }
    /// <summary>La plaie est hors de portée (dans le dos) : la main s'arrête sur la hanche.</summary>
    public bool HorsDePortee { get; private set; }
    /// <summary>Il regarde sa main en ce moment.</summary>
    public bool RegardeSaMain => Time.time < finDuRegard;
    public float TempsDuRegard => RegardeSaMain ? 0.9f - (finDuRegard - Time.time) : 0f;
    /// <summary>La main est posée sur la plaie : elle saigne deux fois moins.</summary>
    public bool Presse => Plaie != null && Main >= 0 && !HorsDePortee && mains.Mains[Main].Poids > 0.6f * poids;
    /// <summary>Distance entre la paume et la vraie plaie, mesurée sur les os affichés, en mètres. À lire en fin d'image.</summary>
    public float Ecart => Presse ? Vector3.Distance(mains.PaumeReelle(Main), Plaie.Point) : 1f;

    private MainsIK mains;
    private Squelette corps;
    private Vector3 decalage, normale;
    private Transform os;
    private float tempsPose, prochainRegard, finDuRegard, retard;
    private Vector3 suivi;

    private CorpsPNJ personne;

    private void Awake()
    {
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        personne = GetComponent<CorpsPNJ>();
    }

    private float prochainChoix;
    private GesteDeSoin geste;
    private CombattantPNJ combattant;
    private ReactionBalle reaction;
    private AppuiDecor appui;
    private ArmePNJ arme;
    private FichePNJ fiche;

    /// <summary>
    /// Choisit la plaie la plus grave qu'une main libre peut atteindre, et la main : la libre, sinon la plus proche.
    /// Une main ne presse pas son propre bras ; le cou prend les deux.
    /// </summary>
    public void Choisir(Blessures blessures)
    {
        if (Time.time < prochainChoix) return;
        prochainChoix = Time.time + 0.2f;
        if (geste == null) TryGetComponent(out geste);
        if (geste != null && geste.Quoi != GesteDAide.Aucun) { Lacher(); return; } // ses mains soignent quelqu'un d'autre
        if (combattant == null) TryGetComponent(out combattant);
        if (combattant != null && combattant.Choix == Decision.SeRend && combattant.Debout) { Lacher(); return; } // il se rend : ses deux mains restent visibles
        if (arme == null) TryGetComponent(out arme);
        if (arme != null) arme.MainPrise = Plaie != null && !RegardeSaMain;
        if (fiche == null) fiche = FichePNJ.De(gameObject);
        // Trop loin de la caméra : personne ne voit sa main
        if (reaction == null) TryGetComponent(out reaction);
        if (reaction != null && reaction.Distance != Detail.Complet) { Lacher(); return; }
        // Il se traîne par terre : ses mains servent à avancer
        if (personne.Allonge && personne.PoseAuSol is Geste.Ramper or Geste.RamperAssis) { Lacher(); return; }
        Blessures.Plaie choix = null;
        int main = -1;
        float mieux = 50f;
        int preferee = fiche.Hasard(10) < 0.5f ? 0 : 1;
        foreach (var p in blessures.Plaies)
        {
            if (p.soignee || p.os == null || p.zone is ZoneDuCorps.Pied || CalculImpact.EstLaTete(p.zone)) continue;
            for (int c = 0; c < 2; c++)
            {
                if (!EstLibre(c) || CalculImpact.EstUnBras(p.zone) && p.cote == c) continue;
                float loin = Vector3.Distance(corps.Bras[c].haut.position, p.Point) - LongueurDuBras(c);
                // Assis par terre, il se penche pour attraper sa jambe
                if (loin > (AssisSurSaJambe(p) ? 0.45f : 0.02f) && !(DansLeDos(p) && CalculImpact.Rang(p.zone) <= 7)) continue;
                float note = CalculImpact.Rang(p.zone) + (Time.time - p.depuis) * 0.02f + Mathf.Max(0f, loin + 0.3f) * 6f;
                if (c != preferee) note += 0.35f;
                foreach (var q in blessures.Plaies) if (q.cote == c && CalculImpact.EstUnBras(q.zone)) { note += 3f; break; }
                if (p == Plaie && c == Main) note -= 1.2f; // il ne change pas de main sans raison
                if (note < mieux) (mieux, choix, main) = (note, p, c);
            }
        }
        if (choix == null) { Lacher(); return; }
        bool deux = (choix.zone == ZoneDuCorps.Cou || choix.zone == ZoneDuCorps.Genou && personne.Allonge) && EstLibre(1 - main)
            && Vector3.Distance(corps.Bras[1 - main].haut.position, choix.Point) < LongueurDuBras(1 - main) + (AssisSurSaJambe(choix) ? 0.45f : -0.02f);
        Presser(choix, main, deux, 1f - Mathf.Clamp01(choix.degatsImpact / 40f));
    }

    private bool AssisSurSaJambe(Blessures.Plaie p) => personne != null && personne.Allonge && personne.PoseAuSol is Geste.SolAssis or Geste.ChuteMur && CalculImpact.EstUneJambe(p.zone);

    // Assis, le dos se penche juste assez pour que sa main arrive à la jambe
    private float penche;
    private void SePencher()
    {
        bool veut = Plaie != null && Main >= 0 && AssisSurSaJambe(Plaie) && corps.Valide && corps.Animator.enabled;
        if (!veut && penche <= 0f) return;
        if (penche > 0f)
        {
            Vector3 droite = transform.right;
            for (int i = 0; i < corps.Colonne.Length; i++) corps.Colonne[i].rotation = Quaternion.AngleAxis(penche / corps.Colonne.Length, droite) * corps.Colonne[i].rotation;
            corps.Tete.rotation = Quaternion.AngleAxis(-penche * 0.3f, droite) * corps.Tete.rotation;
        }
        float manque = -1f;
        if (veut) for (int c = 0; c < 2; c++) if (c == Main || DeuxMains) manque = Mathf.Max(manque, Vector3.Distance(corps.Bras[c].haut.position, Plaie.Point) - LongueurDuBras(c) * 0.88f);
        penche = !veut ? Mathf.MoveTowards(penche, 0f, 60f * Time.deltaTime) : Mathf.Clamp(penche + Mathf.Clamp(manque * 400f, -30f, 70f) * Time.deltaTime, 0f, 62f);
    }

    private float LongueurDuBras(int c)
    {
        var b = corps.Bras[c];
        return Vector3.Distance(b.haut.position, b.milieu.position) + Vector3.Distance(b.milieu.position, b.bas.position) + 0.07f;
    }

    // Une arme en main, ou une arme à deux mains : celle-ci n'est pas libre. Les peureux lâchent le soutien
    private bool EstLibre(int c)
    {
        if (appui == null) TryGetComponent(out appui);
        if (appui != null && appui.Main == c) return false; // elle tient un mur
        if (arme == null || arme.EnMain == null && arme.EnMouvement == null) return true;
        int tient = arme.MainGauche ? 0 : 1;
        if (c == tient) return false;
        var f = (arme.EnMain ?? arme.EnMouvement).Fiche;
        if (f.ADeuxMains && fiche.Courage >= 0.4f) return false;
        return arme.Tir == null || !arme.Tir.Occupee;
    }

    private bool DansLeDos(Blessures.Plaie p) => (corps.Repos(p.os) * Quaternion.Inverse(p.os.rotation) * -p.Direction).z < -0.35f;

    /// <summary>Presse cette plaie avec cette main (les deux si deuxMains : la gorge, un genou). lenteur : 0 vite, 1 doucement.</summary>
    public void Presser(Blessures.Plaie plaie, int main, bool deuxMains = false, float lenteur = 0.5f)
    {
        if (plaie == null || plaie.os == null || main < 0) { Lacher(); return; }
        if (Plaie == plaie && Main == main && DeuxMains == deuxMains) return;
        (Plaie, Main, DeuxMains) = (plaie, main, deuxMains);
        os = plaie.os;
        Quaternion debout = corps.Repos(os) * Quaternion.Inverse(os.rotation);
        decalage = debout * (plaie.Point - os.position);
        // La peau regarde vers l'extérieur du membre, plutôt que face à la balle
        normale = debout * -plaie.Direction;
        tempsPose = Mathf.Lerp(duree.x, duree.y, lenteur);
        prochainRegard = Time.time + Random.Range(intervalle.x, intervalle.y);
        finDuRegard = 0f;
        // Dans le dos, la main cherche, n'y arrive pas et s'arrête sur la hanche
        HorsDePortee = DansLeDos(plaie) && CalculImpact.Rang(plaie.zone) <= 7;
    }

    public void Lacher() { Plaie = null; Main = -1; DeuxMains = false; HorsDePortee = false; if (arme != null) arme.MainPrise = false; }

    private void LateUpdate()
    {
        SePencher();
        if (Plaie == null || Main < 0 || !corps.Valide || !corps.Animator.enabled) return;
        if (Time.time > prochainRegard && !DeuxMains && !HorsDePortee)
        {
            finDuRegard = Time.time + 0.9f;
            prochainRegard = Time.time + Random.Range(intervalle.x, intervalle.y);
        }
        Poser(Main);
        if (DeuxMains) Poser(1 - Main);
    }

    private void Poser(int cote)
    {
        float s = cote == 0 ? -1f : 1f;
        mains.Reserver(cote);
        if (RegardeSaMain && cote == Main)
        {
            // Il décolle la paume et la regarde
            Vector3 devant = transform.forward, haut = Vector3.up;
            Vector3 tete = corps.Tete.position;
            mains.Poser(cote, tete + devant * 0.3f - haut * 0.24f + transform.right * (s * 0.06f), (tete + haut * 0.05f - (tete + devant * 0.3f - haut * 0.24f)).normalized * -1f, haut * 0.7f + transform.right * (-s * 0.6f), poids * 0.85f, 0.4f, Doigts.Detendus);
            return;
        }
        if (HorsDePortee)
        {
            var hanche = corps.Bassin;
            mains.PoserSurLeCorps(cote, hanche, new Vector3(0.15f * s, 0.06f, -0.06f), new Vector3(0.8f * s, 0.1f, -0.55f), new Vector3(-0.4f * s, -0.3f, -0.85f), poids, 0.55f);
            return;
        }
        // Les doigts partent vers l'autre côté du corps, en travers de la plaie
        Vector3 n = normale;
        Vector3 place = decalage, doigts;
        Quaternion versDebout = corps.Repos(os) * Quaternion.Inverse(os.rotation);
        Vector3 epaule = versDebout * (corps.Bras[cote].haut.position - os.position);
        bool enTravers = (place.x - epaule.x) * -s > 0.24f || CalculImpact.EstUnBras(Plaie.zone);
        Vector3 coude = enTravers ? new Vector3(s * 0.25f, -0.75f, 0.9f) : default;
        if (Plaie.zone == ZoneDuCorps.Cou) doigts = new Vector3(-s * 0.75f, 0.5f, -0.3f);
        else
        {
            // Le poignet reste droit : les doigts prolongent l'avant-bras
            Vector3 bras = versDebout * (Plaie.Point - mains.Mains[cote].Coude);
            doigts = Vector3.Slerp(CalculImpact.EstUneJambe(Plaie.zone) ? new Vector3(-s * 0.35f, -0.9f, 0.2f).normalized : new Vector3(-s * 0.95f, 0.1f, 0.2f).normalized, bras.normalized, 0.6f);
        }
        if (cote != Main) place += Vector3.up * 0.035f + n * 0.02f; // la deuxième main par-dessus
        mains.PoserSurLeCorps(cote, os, place, n, doigts, poids, tempsPose, coude);
    }
}
