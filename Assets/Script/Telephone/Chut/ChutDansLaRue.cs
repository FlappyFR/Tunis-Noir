using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Chut, dehors (docs/TELEPHONE.md, partie 16) : le marchand qui attend au rendez-vous, l'échange en espèces, et les liens collés aux murs.
/// Il arrive hors de la vue du joueur, regarde autour de lui, échange de la main à la main, puis s'en va.
/// </summary>
[DefaultExecutionOrder(56)] // avant MainsIK
[DisallowMultipleComponent]
public class ChutDansLaRue : MonoBehaviour
{
    private const float Portee = 1.7f, DureeDuGeste = 1.5f;

    public CorpsPNJ Personne { get; private set; }
    public Marchand Avec { get; private set; }
    public bool Echange { get; private set; }
    public string Message { get; private set; } = "";

    private Telephone telephone;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private InventaireArmes armes;
    private MainsIK mains;
    private Squelette corps;
    private Regard regard;
    private Etat etat;
    private InputAction touche;
    private LienDeChut lien;
    private float prochain, debut, part, cote;
    private bool donne, arrive;
    private GameObject billets;
    private GameObject objet; // le marchand, dès qu'il existe ; Personne n'est prêt qu'un instant plus tard

    private void Awake()
    {
        telephone = GetComponent<Telephone>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        TryGetComponent(out armes); TryGetComponent(out regard);
        etat = new Etat("Échange", Priorites.Geste) { Duree = DureeDuGeste, FinAutomatique = true, PrendLeHaut = true, IK = new Poids(1f, 1f, 1f, 0f), Fin = _ => Lacher() };
        touche = new InputAction("Chut", InputActionType.Button);
        touche.AddBinding("<Keyboard>/e");
        touche.AddBinding("<Gamepad>/buttonNorth");
    }

    private void OnEnable() { touche.Enable(); if (armes != null) armes.ContenuChange += Charger; }
    private void OnDisable() { touche.Disable(); Message = ""; if (armes != null) armes.ContenuChange -= Charger; }
    private void OnDestroy() { touche.Dispose(); if (objet != null) Destroy(objet); }

    private bool Libre => moteur.enabled && moteur.AuSol && etats.Corps == null && (armes == null || !armes.ArmeAPortee && armes.APied) && !telephone.Ouvert;

    private void Update()
    {
        if (Time.time >= prochain) { prochain = Time.time + 0.25f; Chercher(); }
        if (Echange) { Echanger(); return; }
        Message = !Libre ? "" : PretAEchanger ? "E : échanger" : lien != null ? lien.canal != null ? "E : ouvrir le lien" : "E : lire le papier" : "";
        if (Message == "" || !touche.WasPressedThisFrame()) return;
        if (PretAEchanger) Commencer(); else lien.Ouvrir(telephone);
    }

    private float Distance => Personne != null ? Vector3.Distance(Personne.transform.position, transform.position) : 999f;
    private bool PretAEchanger => Avec != null && part <= 0f && Personne != null && Personne.Debout && Distance < Portee;

    // ------------------------------------------------------------------
    // Le marchand arrive, attend, s'en va
    // ------------------------------------------------------------------

    private void Chercher()
    {
        lien = Libre ? LienDeChut.Proche(transform.position + Vector3.up * 1.3f + transform.forward * 0.4f, 1.5f) : null;
        var m = MessagerieChut.QuiAttend();
        if (Avec != null && part <= 0f && (m != Avec || objet == null || Personne != null && !Personne.Debout)) Partir();
        if (Avec != null || m == null || objet != null) return;
        if (Vector3.Distance(m.place, transform.position) > 90f) return;
        // Personne n'apparaît sous ses yeux : déjà sur place si le joueur est loin, sinon il arrive à pied
        if (!Discretion.Vue(m.place, transform, null, 0.4f, 22f)) { Arrive(m, m.place); return; }
        float a = Random.value * 360f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = m.place + Quaternion.Euler(0f, a + i * 45f, 0f) * Vector3.forward * 30f;
            if (!Physics.Raycast(p + Vector3.up * 8f, Vector3.down, out var sol, 16f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(sol.point.y - m.place.y) > 2.5f || sol.normal.y < 0.9f) continue;
            if (Physics.CheckCapsule(sol.point + Vector3.up * 0.5f, sol.point + Vector3.up * 1.7f, 0.35f, ~0, QueryTriggerInteraction.Ignore) || Discretion.Vue(sol.point, transform, null, 0.4f, 22f)) continue;
            Arrive(m, sol.point);
            return;
        }
    }

    private void Arrive(Marchand m, Vector3 ou)
    {
        var modele = ReglagesTelephone.ParDefaut.passant;
        if (modele == null) return;
        var g = Instantiate(modele, ou, Quaternion.Euler(0f, Hasard.De("chut face", m.numero, HeureJeu.Jour) * 360f, 0f));
        g.name = "Marchand de Chut";
        (objet, Personne, Avec, part, arrive) = (g, null, m, 0f, false);
    }

    /// <summary>Il s'éloigne, et disparaît quand plus personne ne le voit.</summary>
    private void Partir() { Avec = null; part = 0.01f; }

    private void LateUpdate()
    {
        if (Echange) { Main(); return; }
        if (objet == null) return;
        // Son propre comportement de passant est mis de côté dès que son corps est prêt
        if (Personne == null && objet.TryGetComponent<PedestrianAI>(out var ia) && ia.Corps != null && ia.Corps.Valide) { ia.enabled = false; Personne = ia.Corps; }
        if (Personne == null) return;
        if (!Personne.Valide || !Personne.Debout) return;
        Vector3 vers = Vector3.ProjectOnPlane(transform.position - Personne.transform.position, Vector3.up);
        if (part > 0f)
        {
            part += Time.deltaTime;
            Vector3 sens = Evitement.Chercher(Personne.transform, -vers, ref cote);
            Personne.FaceVers = Vector3.zero;
            Personne.Avancer(sens, 1.5f, sens);
            if (vers.magnitude > 25f && !Discretion.Vue(Personne.transform.position, transform, Personne.transform, 0.4f) || part > 90f) { Destroy(objet); (objet, Personne, part) = (null, null, 0f); }
            return;
        }
        // Il vient jusqu'au lieu, et s'arrête devant le joueur s'il y est déjà
        Vector3 reste = Avec != null ? Vector3.ProjectOnPlane(Avec.place - Personne.transform.position, Vector3.up) : Vector3.zero;
        arrive = arrive ? reste.magnitude < 3f : reste.magnitude < 0.5f || vers.magnitude < 1.5f;
        if (!arrive)
        {
            Vector3 pas = Evitement.Chercher(Personne.transform, reste, ref cote);
            Personne.FaceVers = Vector3.zero;
            Personne.Avancer(pas, 1.35f, pas);
            if (vers.magnitude < 7f) Personne.Regard.Attirer(1, transform.position + Vector3.up * 1.6f, 0.4f);
            return;
        }
        // Il attend : il regarde la rue, puis le joueur quand il approche
        bool pres = vers.magnitude < 7f;
        Vector3 ailleurs = Quaternion.Euler(0f, 70f * Mathf.Sin(Time.time * 0.45f), 0f) * Personne.transform.forward;
        Personne.Regard.Attirer(1, pres ? transform.position + Vector3.up * 1.6f : Personne.transform.position + ailleurs * 6f + Vector3.up * 1.5f, 0.4f);
        Vector3 face = pres ? vers : Personne.transform.forward;
        Personne.Avancer(Vector3.zero, 0f, face);
        Personne.FaceVers = face;
        if (vers.magnitude < 6f && Avec != null && !Avec.prevenu && !MessagerieChut.Arriver(Avec)) Partir();
    }

    // ------------------------------------------------------------------
    // L'échange
    // ------------------------------------------------------------------

    private void Commencer()
    {
        if (Avec.faux != Marchand.Faux.Non)
        {
            bool police = Avec.faux == Marchand.Faux.Police;
            SousTitres.Dire("", police ? "Police. L'argent, sur le sol." : "Merci pour l'argent, khouya.", 0f, Personne.transform);
            MessagerieChut.Tomber(Avec);
            Partir();
            return;
        }
        if (Portefeuille.Especes < Avec.choix.prix) { SousTitres.Dire("", $"{Portefeuille.Court(Avec.choix.prix)}. Reviens avec.", 0f, Personne.transform); return; }
        if (!etats.Demander(etat)) return;
        moteur.Arreter();
        (Echange, donne, debut) = (true, false, Time.time);
    }

    private void Echanger()
    {
        float t = Time.time - debut;
        if (Personne == null || !Personne.Debout || !etat.EnCours) { Echange = false; if (etat.EnCours) etats.Terminer(etat); return; }
        Vector3 v = Vector3.ProjectOnPlane(Personne.transform.position - transform.position, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(v), 260f * Time.deltaTime);
        // Trop loin pour les bras : un petit pas
        if (v.magnitude > 1.05f) moteur.AvancerAuSol(v.normalized * (0.9f * Time.deltaTime));
        if (donne || t < 0.8f) return;
        donne = true;
        var a = MessagerieChut.Acheter(Avec);
        if (a != null) Donner(a);
        Partir();
        part = -1f; // il reste le temps de la poignée de main
    }

    // Les deux mains droites se rejoignent à mi-chemin
    private void Main()
    {
        if (Personne == null || !Personne.Valide) return;
        float t = Time.time - debut;
        Vector3 a = transform.position, b = Personne.transform.position, sens = Vector3.ProjectOnPlane(b - a, Vector3.up).normalized;
        Vector3 milieu = (a + b) * 0.5f + Vector3.up * 1.08f;
        float poids = Mathf.SmoothStep(0f, 1f, t / 0.45f) * Mathf.SmoothStep(0f, 1f, (DureeDuGeste - t) / 0.4f);
        Vector3 cotePouce = Vector3.Cross(Vector3.up, sens);
        mains.Poser(1, milieu - sens * 0.035f + cotePouce * 0.02f, (Vector3.up * 0.5f - cotePouce).normalized, sens, poids, 0.25f, Doigts.Pince);
        if (regard != null) regard.Attirer(1, t < 1f ? milieu : b + Vector3.up * 1.6f, 0.25f);
        if (Personne.TryGetComponent<MainsIK>(out var siennes)) siennes.Poser(1, milieu + sens * 0.035f - cotePouce * 0.02f, (Vector3.up * 0.5f + cotePouce).normalized, -sens, poids, 0.25f, Doigts.Pince);
        // La liasse : dans la main du joueur, puis dans la sienne
        if (billets == null && ReglagesTelephone.ParDefaut.liasse != null) billets = Instantiate(ReglagesTelephone.ParDefaut.liasse);
        if (billets != null)
        {
            var main = donne && siennes != null ? siennes.Mains[1] : mains.Mains[1];
            var os = donne && siennes != null ? Personne.Squelette.Bras[1].bas : corps.Bras[1].bas;
            billets.SetActive(poids > 0.5f);
            billets.transform.SetPositionAndRotation(main.Bout, Quaternion.LookRotation((main.Bout - os.position).normalized, Vector3.up));
        }
        Personne.Regard.Attirer(1, a + Vector3.up * 1.6f, 0.25f);
        Personne.Avancer(Vector3.zero, 0f, -sens);
        Personne.FaceVers = -sens;
    }

    // Fini, ou interrompu : les mains se lâchent et il s'en va s'il a été payé
    private void Lacher()
    {
        Echange = false;
        mains.Relacher(1);
        if (billets != null) Destroy(billets);
        if (Personne != null && Personne.TryGetComponent<MainsIK>(out var siennes)) siennes.Relacher(1);
        if (part < 0f) part = 0.01f;
    }

    private void Donner(ArticleDeMarchand a)
    {
        if (armes == null) return;
        MessagerieChut.Balles += a.munitions;
        if (a.arme != null)
        {
            bool deja = false;
            for (int i = 1; i < armes.NombreDeCases; i++) deja |= armes.Case(i)?.Fiche == a.arme;
            // Déjà la même, ou plus de place : ses balles seulement
            if (deja || armes.Ajouter(a.arme, EtatArme.Neuf(a.arme), null) < 0) MessagerieChut.Balles += a.arme.Chargeur + a.arme.ReserveDeDepart;
        }
        Charger();
    }

    // Les balles attendent une arme pour les recevoir
    private void Charger()
    {
        if (MessagerieChut.Balles <= 0) return;
        for (int i = 1; i < armes.NombreDeCases; i++) if (armes.Case(i) != null) { armes.Case(i).Etat.reserve += MessagerieChut.Balles; MessagerieChut.Balles = 0; return; }
    }
}
