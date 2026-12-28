using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quelqu'un et son parapluie (docs/METEO.md, partie 9) : l'ouvrir, le pencher vers la pluie, le changer de main, le lâcher, et le vent qui le retourne. Le joueur et les passants s'en servent pareil.
/// Aucune touche ici : ParapluieDuJoueur et ParapluiePNJ décident.
/// </summary>
[DefaultExecutionOrder(59)] // après les autres gestes des mains, juste avant MainsIK
[RequireComponent(typeof(MainsIK), typeof(Squelette))]
[DisallowMultipleComponent]
public class Parapluie : MonoBehaviour
{
    public enum Etape { Range, Ouvre, Ouvert, Ferme }

    /// <summary>Temps pour l'ouvrir ou le fermer ; et l'instant où le pouce pousse, avant que la toile s'ouvre.</summary>
    public const float Duree = 0.5f, Contact = 0.34f;
    /// <summary>Au-dessus de ce vent (km/h), il se retourne au bout de ce temps (s). Au troisième retournement, il est cassé.</summary>
    public const float VentMaximum = 50f, Resiste = 5f; public const int AvantDeCasser = 3;
    /// <summary>Dessous, on se mouille six fois moins vite.</summary>
    public const float Protection = 5f / 6f;
    /// <summary>Points de certitude en moins pour un témoin à qui la toile cache le visage.</summary>
    public const float Gene = 40f;
    /// <summary>L'arme tenue d'une seule main est moins stable, comme avec la lampe.</summary>
    public const float BloomDUneMain = 1.15f;

    private static readonly List<Parapluie> tous = new List<Parapluie>();
    public static IReadOnlyList<Parapluie> Tous => tous;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => tous.Clear();

    public Etape Actuelle { get; private set; }
    /// <summary>Il en a un sur lui, en main ou à la ceinture.</summary>
    public bool Possede { get; private set; }
    public int Couleur { get; private set; }
    /// <summary>La main qui le tient : 0 gauche, 1 droite.</summary>
    public int Main { get; private set; } = 1;
    public bool EnMain => Actuelle != Etape.Range;
    /// <summary>Ouvert et du bon côté : il protège.</summary>
    public bool Protege => Possede && Actuelle == Etape.Ouvert && !EstRetourne;
    public bool EstRetourne => retourVoulu > 0f || retour > 0.01f;
    /// <summary>Combien de fois le vent l'a retourné.</summary>
    public int Retournements { get; set; }
    /// <summary>Tordu par un coup : il ne s'ouvre plus.</summary>
    public bool Tordu { get; set; }
    /// <summary>Levé pour passer au-dessus des gens ou dans une ruelle étroite, de 0 à 1.</summary>
    public float Leve { get; private set; }
    /// <summary>Penché de combien, en degrés, et vers où.</summary>
    public float Angle => Vector3.Angle(axe, Vector3.up);
    public Vector3 Axe => axe;
    /// <summary>Quelqu'un à abriter aussi, ou null.</summary>
    public Transform Avec { get; set; }
    public ModeleParapluie Modele { get; private set; }
    /// <summary>Du pouce qui pousse à la toile ouverte : l'instant du contact, puis celui où la toile bouge (essais).</summary>
    public (float contact, float toile) DerniereOuverture { get; private set; }
    /// <summary>Il l'a lâché ; vrai : il était cassé.</summary>
    public event Action<GameObject, bool> Lache;

    private MainsIK mains;
    private Squelette corps;
    private Regard regard;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private IPorteurArme porteur;
    private ArmeAFeu arme;
    private BloomEtRecul bloom;
    private TenueArme tenue;
    private TelephoneEnMain telephone;
    private Mouille mouille;
    private Vector3 axe = Vector3.up, vitesseAxe, dePlace, dernierePlace;
    private float debut, depuisOuverture, ouverture, retour, retourVoulu, venteux, finRetourne, passage = 1f, cale, prochainLieu, serre;
    private bool etroit, sansMain, coupeDuVent, tientSeul, pousse;

    private void Awake()
    {
        mains = GetComponent<MainsIK>(); corps = GetComponent<Squelette>(); regard = GetComponent<Regard>(); moteur = GetComponent<MoteurDeplacement>(); etats = GetComponent<GestionnaireEtats>();
        if (!TryGetComponent<PoseDuParapluie>(out _)) gameObject.AddComponent<PoseDuParapluie>();
    }
    private void Start() { porteur = GetComponent<IPorteurArme>(); arme = GetComponent<ArmeAFeu>(); bloom = GetComponent<BloomEtRecul>(); tenue = GetComponent<TenueArme>(); telephone = GetComponent<TelephoneEnMain>(); mouille = GetComponent<Mouille>(); }
    private void OnEnable() => tous.Add(this);
    private void OnDisable() { tous.Remove(this); Rendre(); if (Modele != null) Modele.gameObject.SetActive(false); }
    private void OnDestroy() { if (Modele != null) Destroy(Modele.gameObject); }

    // ------------------------------------------------------------------
    // Ordres
    // ------------------------------------------------------------------

    public void Donner(int couleur, int retournements = 0, bool tordu = false)
    {
        Oter();
        (Possede, Couleur, Retournements, Tordu) = (true, Mathf.Clamp(couleur, 0, ModeleParapluie.Couleurs.Length - 1), retournements, tordu);
        Modele = ModeleParapluie.Creer(Couleur);
    }
    /// <summary>Il ne l'a plus.</summary>
    public void Oter()
    {
        Rendre();
        Possede = false; Actuelle = Etape.Range; (ouverture, retour, retourVoulu, venteux, cale, passage) = (0f, 0f, 0f, 0f, 0f, 1f); Avec = null; Main = 1;
        if (Modele != null) Destroy(Modele.gameObject);
        Modele = null;
    }

    /// <summary>Debout, à pied, les bras à lui, sans sprinter.</summary>
    public bool PeutLeTenir => corps.Valide && corps.Animator.enabled && moteur != null && moteur.enabled && moteur.AuSol && moteur.Allure != Allure.Sprint && (etats == null || etats.HautLibre && etats.Corps is not { PrendLeHaut: true }) && (!TryGetComponent<Nage>(out var n) || !n.EnCours);

    public bool Ouvrir()
    {
        if (!Possede || Tordu || Actuelle is Etape.Ouvre or Etape.Ouvert || !PeutLeTenir || !MainPour(out int c)) return false;
        Main = c;
        (Actuelle, debut, sansMain, pousse, venteux) = (Etape.Ouvre, Time.time, false, false, 0f);
        return true;
    }
    /// <summary>vite : les bras servent à autre chose, il se referme et retourne à la ceinture tout seul.</summary>
    public void Fermer(bool vite = false)
    {
        if (Actuelle is Etape.Range) return;
        if (Actuelle == Etape.Ferme) { sansMain |= vite; return; }
        float avance = Actuelle == Etape.Ouvre ? Mathf.Max(0f, Duree - (Time.time - debut)) : 0f; // il n'était qu'à moitié ouvert
        (Actuelle, debut, sansMain) = (Etape.Ferme, Time.time - avance, vite);
        if (ouverture > 0.5f) SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.volet, transform.position + Vector3.up * 1.6f, 0.6f, 10f, 0.10f, transform, 2.1f);
        retourVoulu = 0f;
    }

    // La main qui reste, ou aucune
    private bool MainPour(out int c)
    {
        bool arm = porteur != null && (porteur is InventaireArmes i ? i.ArmeSortie : porteur.EnMain != null || porteur.EnMouvement != null), tel = telephone != null && telephone.MainPrise;
        c = arm ? 0 : 1;
        return !arm || !tel && !porteur.UneSeuleMain && !porteur.MainGauche && !DeuxMains;
    }
    private bool DeuxMains { get { var i = porteur as InventaireArmes; var a = i != null ? (i.Case(i.CaseVoulue) ?? i.EnMain)?.Fiche : arme != null && arme.AUneArme ? arme.Fiche : null; return a != null && a.ADeuxMains; } }

    /// <summary>Il l'ouvre les mains et le laisse tomber là.</summary>
    public GameObject Lacher(bool casse = false)
    {
        if (!Possede || Modele == null) return null;
        Vector3 p = Modele.transform.position; Quaternion q = Modele.transform.rotation; float o = ouverture, r = Mathf.Max(retour, retourVoulu);
        var objet = ParapluieAuSol.Poser(Couleur, p, q, moteur != null ? moteur.Vitesse : Vector3.zero, o, casse || r > 0f ? 1f : 0f, transform.position.y);
        Oter();
        Lache?.Invoke(objet.gameObject, casse);
        return objet.gameObject;
    }

    /// <summary>Un coup donné avec : il se tord et ne s'ouvre plus. La mêlée n'existe pas encore dans le jeu : elle appellera ceci.</summary>
    public void Tordre() { Tordu = true; Fermer(); }

    // ------------------------------------------------------------------
    // Le temps
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!Possede) return;
        float dt = Time.deltaTime, t = Time.time - debut;
        if (moteur != null && moteur.AuSol) dernierSol = Time.time;
        switch (Actuelle)
        {
            case Etape.Range: return;
            case Etape.Ouvre:
                if (!Tenable()) return;
                if (!pousse && t >= Contact) { pousse = true; DerniereOuverture = (t, 0f); SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.volet, transform.position + Vector3.up * 1.6f, 0.8f, 14f, 0.16f, transform, 1.8f); }
                float o = EtatMeteo.Passage(Contact + 0.05f, Duree, t);
                if (o > 0f && ouverture <= 0f) DerniereOuverture = (DerniereOuverture.contact, t);
                ouverture = o;
                if (t >= Duree) { Actuelle = Etape.Ouvert; depuisOuverture = Time.time; }
                break;
            case Etape.Ouvert:
                if (!Tenable()) return;
                Changer();
                ouverture = Mathf.MoveTowards(ouverture, etroit ? 0.8f : 1f, dt / 1.2f); // entre deux murs, il le referme un peu
                Vent(dt);
                break;
            case Etape.Ferme:
                ouverture = Mathf.Min(ouverture, 1f - EtatMeteo.Passage(0f, 0.17f, t));
                if (t >= Duree) { Actuelle = Etape.Range; enVoiture = false; Rendre(); }
                break;
        }
        retour = Mathf.MoveTowards(retour, retourVoulu, dt / (retourVoulu > 0f ? 0.13f : 0.35f));
        if (mouille != null) mouille.Protege = Protege ? Protection : 0f;
        if (Time.time >= prochainLieu) { prochainLieu = Time.time + 0.3f; Regarder(); }
        Leve = Mathf.MoveTowards(Leve, serre, dt / 0.35f);
    }

    // Vrai : il peut le garder. Renversé, il le lâche ; les bras pris ou en courant, il le referme
    private bool Tenable()
    {
        // Au volant, l'animation est coupée aussi : il n'est pas tombé pour autant, il le replie
        if (corps.Valide && !corps.Animator.enabled && TryGetComponent<CorpsConducteur>(out var volant) && volant.Assis) { enVoiture = true; Fermer(true); return true; }
        if (!corps.Valide || !corps.Animator.enabled || etats != null && etats.Corps is { Priorite: >= Priorites.Choc }) { Lacher(); return false; }
        if (!MainPour(out _)) { Lacher(); return false; }
        if (PeutLeTenir) return true;
        if (moteur != null && moteur.enabled && !moteur.AuSol && moteur.Allure != Allure.Sprint && Time.time - dernierSol < 0.35f) return true; // une marche, un trottoir
        Fermer(moteur == null || !moteur.enabled || etats != null && (!etats.HautLibre || etats.Corps is { PrendLeHaut: true }) || !moteur.AuSol);
        return true;
    }
    private float dernierSol;
    private bool enVoiture;

    private void Changer()
    {
        if (!MainPour(out int c)) return;
        if (c != Main) { (dePlace, passage) = (Quaternion.Inverse(transform.rotation) * (dernierePlace - transform.position), 0f); if (Main == 0) LibererLaGauche(); Main = c; }
        passage = Mathf.MoveTowards(passage, 1f, Time.deltaTime / 0.25f);
        // Pour recharger, il le cale contre l'épaule
        cale = Mathf.MoveTowards(cale, Main == 0 && arme != null && arme.Occupee ? 1f : 0f, Time.deltaTime / 0.18f);
        if (bloom != null && Main == 0) { bloom.Soutien = BloomDUneMain; tientSeul = true; } else if (tientSeul) LibererLaGauche();
    }
    private void LibererLaGauche() { if (tientSeul && bloom != null) bloom.Soutien = 1f; tientSeul = false; if (tenue != null && (telephone == null || !telephone.MainPrise)) tenue.SoutienRetenu = 0f; }
    private void Rendre()
    {
        LibererLaGauche();
        if (mouille != null) mouille.Protege = 0f;
        (cale, passage, Leve, ouverture, retour, retourVoulu) = (0f, 1f, 0f, 0f, 0f, 0f);
    }

    // Le vent : il tient cinq secondes, puis il se retourne. Il le remet, deux fois. La troisième, c'est fini
    private void Vent(float dt)
    {
        if (retourVoulu > 0f)
        {
            if (Time.time < finRetourne) return;
            if (Retournements >= AvantDeCasser) { Lacher(true); return; }
            retourVoulu = 0f; venteux = 0f;
            return;
        }
        float force = coupeDuVent || !Meteo.Actif || !VentMeteo.Actif ? 0f : Meteo.Etat.vent; // le vent annoncé : une accalmie d'une seconde ne le sauve pas
        venteux = force > VentMaximum ? venteux + dt : Mathf.Max(0f, venteux - dt);
        if (venteux < Resiste) return;
        Retournements++;
        (retourVoulu, finRetourne, venteux) = (1f, Time.time + (Retournements >= AvantDeCasser ? 1.1f : 1.6f), 0f);
        SonsDuJeu.Jouer(SonsDeMeteo.ParDefaut.volet, transform.position + Vector3.up * 1.8f, 1f, 20f, 0.3f, transform, 1.45f);
    }

    private static readonly Collider[] autour = new Collider[24];
    private void Regarder()
    {
        Vector3 p = transform.position + Vector3.up * 1.75f;
        coupeDuVent = VentMeteo.Force > 20f && VentMeteo.Coupe(p);
        // Moins d'un mètre entre deux murs, ou trois personnes tout près
        etroit = false;
        for (int k = 0; k < 4 && !etroit; k++)
        {
            Vector3 d = Quaternion.Euler(0f, transform.eulerAngles.y + k * 45f, 0f) * Vector3.forward;
            etroit = moteur.Rayon(p, d, 1f, out var a) && moteur.Rayon(p, -d, 1f, out var b) && a.distance + b.distance < 1f;
        }
        int gens = 0, n = Physics.OverlapSphereNonAlloc(p, 1.3f, autour, ~0, QueryTriggerInteraction.Ignore);
        Transform dernier = null;
        for (int i = 0; i < n && gens < 3; i++) if (autour[i] is CharacterController && autour[i].transform != transform && autour[i].transform != dernier) { gens++; dernier = autour[i].transform; }
        serre = etroit || gens >= 3 || Avec != null ? 1f : 0f;
    }

    // ------------------------------------------------------------------
    // Le visage caché
    // ------------------------------------------------------------------

    /// <summary>De cet œil, la toile cache son visage : vu d'en haut, ou du côté où il penche. Jamais de face à hauteur d'homme, ni par temps sec.</summary>
    public bool Cache(Vector3 oeil)
    {
        if (!Protege || !Meteo.Actif || Meteo.Etat.pluie < 0.1f || !corps.Valide) return false;
        Vector3 tete = corps.Tete.position + Vector3.up * 0.08f, d = oeil - tete, plat = Vector3.ProjectOnPlane(d, Vector3.up), penche = Vector3.ProjectOnPlane(axe, Vector3.up);
        return Cache(Mathf.Atan2(d.y, plat.magnitude) * Mathf.Rad2Deg, Angle, plat.sqrMagnitude > 0.01f ? Vector3.Angle(plat, penche) : 0f);
    }
    /// <summary>hauteur : angle de l'œil au-dessus du visage. penche : angle de la toile. ecart : entre l'œil et le côté où elle penche.</summary>
    public static bool Cache(float hauteur, float penche, float ecart) => hauteur > 28f || penche > 14f && ecart < 45f && hauteur > -10f;
    /// <summary>Ce que son parapluie retire à la certitude d'un témoin placé là.</summary>
    public static float GeneDe(GameObject qui, Vector3 oeil) => qui != null && qui.TryGetComponent<Parapluie>(out var p) && p.Cache(oeil) ? Gene : 0f;

    // ------------------------------------------------------------------
    // La main
    // ------------------------------------------------------------------

    private Quaternion Buste => Quaternion.Euler(0f, transform.eulerAngles.y + (regard != null ? regard.Torse * 0.7f : 0f), 0f);

    // À l'arrière de la hanche droite, la pointe vers le bas
    private void Ceinture(out Vector3 place, out Vector3 haut)
    {
        Quaternion r = corps.Bassin.rotation * Quaternion.Inverse(corps.Repos(corps.Bassin));
        (place, haut) = (corps.Bassin.position + r * new Vector3(0.115f, 0.005f, -0.135f), r * new Vector3(0.10f, -1f, -0.10f).normalized);
    }

    // Où la main le tient, bras plié devant l'épaule
    private Vector3 EnPlace(Quaternion q)
    {
        float s = Main == 1 ? 1f : -1f;
        Vector3 p = corps.Bras[Main].haut.position + q * new Vector3(-0.015f * s, -0.13f + 0.17f * Leve, 0.25f);
        if (Avec != null) p += Vector3.ClampMagnitude(Vector3.ProjectOnPlane(Avec.position - transform.position, Vector3.up), 1f) * 0.2f;
        return p;
    }

    private void Pencher(Quaternion q, Vector3 main, float dt)
    {
        // Au-dessus de sa tête, puis vers la pluie et le vent
        Vector3 vers = Vector3.ProjectOnPlane(corps.Tete.position - main, Vector3.up) * (etroit ? 1.3f : 0.75f) / ModeleParapluie.Tige;
        var e = Meteo.Etat;
        if (Meteo.Actif && Avec == null) vers -= e.VersOu * (Mathf.Tan(Mathf.Lerp(0f, 26f, EtatMeteo.Passage(4f, 45f, coupeDuVent ? VentMeteo.Force * 0.3f : VentMeteo.Force)) * Mathf.Deg2Rad) * (etroit ? 0f : 1f - 0.5f * Leve));
        if (Avec != null) vers += Vector3.ProjectOnPlane(Avec.position - transform.position, Vector3.up) * 0.14f;
        if (retourVoulu > 0f) vers += e.VersOu * 0.35f; // arraché vers l'arrière
        vers = Vector3.ClampMagnitude(vers, 0.62f);
        axe = Vector3.SmoothDamp(axe, (Vector3.up + vers).normalized, ref vitesseAxe, 0.13f, 20f, dt).normalized;
    }

    private void LateUpdate()
    {
        if (Actuelle == Etape.Range || !corps.Valide || !corps.Animator.enabled || sansMain) return;
        float t = Time.time - debut, dt = Mathf.Max(0.0001f, Time.deltaTime);
        Quaternion q = Buste;
        Vector3 place = EnPlace(q);
        Pencher(q, place, dt);
        Ceinture(out var ceinture, out var bas);
        float s = Main == 1 ? 1f : -1f;
        // De la ceinture à sa place, en passant devant la hanche
        float monte = Actuelle == Etape.Ouvre ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, Contact, t)) : Actuelle == Etape.Ferme ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.36f, t)) : 1f;
        if (Actuelle == Etape.Ferme && t > 0.38f || cale > 0.5f) { if (cale > 0.5f && tenue != null) tenue.SoutienRetenu = 0f; return; }
        Vector3 milieu = Vector3.Lerp(ceinture, place, 0.45f) + q * new Vector3(0.16f * s, -0.05f, 0.05f);
        Vector3 ou = Vector3.Lerp(Vector3.Lerp(ceinture, milieu, monte), Vector3.Lerp(milieu, place, monte), monte), dresse = Vector3.Slerp(-bas, axe, monte);
        Vector3 n = Vector3.ProjectOnPlane(q * Vector3.right * s, dresse).normalized, doigts = Vector3.Cross(n, dresse);
        if (Vector3.Dot(doigts, q * Vector3.forward) < 0f) doigts = -doigts;
        mains.Reserver(Main);
        mains.Poser(Main, ou + n * ModeleParapluie.Epaisseur, n, doigts, 1f, Actuelle == Etape.Ouvre ? 0.12f : 0.16f, Doigts.Volant);
        if (Main == 0 && (tenue != null || TryGetComponent(out tenue))) tenue.SoutienRetenu = 1f;
    }

    // Une fois la main vraiment en place
    internal void Suivre()
    {
        if (Modele == null) return;
        bool la = corps.Valide && moteur != null && (corps.Animator.enabled && moteur.enabled || enVoiture && Actuelle == Etape.Ferme);
        if (Modele.gameObject.activeSelf != la) Modele.gameObject.SetActive(la);
        if (!la) return;
        Ceinture(out var ceinture, out var bas);
        float t = Time.time - debut;
        bool pris = Actuelle == Etape.Ouvert || Actuelle == Etape.Ouvre && t > 0.13f || Actuelle == Etape.Ferme && t < 0.37f;
        Vector3 p = ceinture, haut = bas;
        if (pris && !sansMain)
        {
            Quaternion q = Buste;
            float s = Main == 1 ? 1f : -1f;
            p = mains.PaumeReelle(Main) - Vector3.ProjectOnPlane(q * Vector3.right * s, axe).normalized * ModeleParapluie.Epaisseur;
            if (passage < 1f) p = Vector3.Lerp(transform.position + transform.rotation * dePlace, p, Mathf.SmoothStep(0f, 1f, passage));
            if (cale > 0f) p = Vector3.Lerp(p, corps.Bras[0].haut.position + q * new Vector3(0.035f, -0.13f, 0.12f), Mathf.SmoothStep(0f, 1f, cale));
            float monte = Actuelle == Etape.Ouvre ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, Contact, t)) : Actuelle == Etape.Ferme ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.14f, 0.36f, t)) : 1f;
            // De la pointe en bas à la pointe en haut, en tournant vers l'extérieur
            haut = Quaternion.AngleAxis(180f * (1f - monte), q * new Vector3(0f, 0f, 1f)) * axe;
        }
        else if (sansMain && Actuelle == Etape.Ferme) { float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.4f, t)); (p, haut) = (Vector3.Lerp(dernierePlace, ceinture, k), Vector3.Slerp(axe, bas, k)); }
        if (!sansMain || Actuelle != Etape.Ferme) dernierePlace = p; else dernierePlace += (moteur.Vitesse) * Time.deltaTime;
        Vector3 devant = Vector3.ProjectOnPlane(transform.forward, haut);
        Modele.transform.SetPositionAndRotation(p, Quaternion.LookRotation(devant.sqrMagnitude > 0.001f ? devant : transform.right, haut));
        Modele.Former(ouverture, retour);
    }
}

/// <summary>Garde le parapluie dans la main, une fois la main à sa place définitive.</summary>
[AddComponentMenu("")]
[DefaultExecutionOrder(103)] // après MainsIK, TenueArme et le téléphone
[DisallowMultipleComponent]
public class PoseDuParapluie : MonoBehaviour
{
    private Parapluie p;
    private void Awake() => p = GetComponent<Parapluie>();
    private void LateUpdate() { if (p != null && p.Possede) p.Suivre(); }
}
