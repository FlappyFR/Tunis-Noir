using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Attendre une heure précise (docs/TELEPHONE.md, partie 13). Pas d'écran noir : il s'installe là où il peut (banc, muret, mur, ou accroupi),
/// la caméra reste sur lui et le temps défile. Un geste du joueur, un coup ou un événement prévu arrête tout, à l'heure juste.
/// </summary>
[DefaultExecutionOrder(-6)] // après les commandes, avant le moteur
[RequireComponent(typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class PasserLeTemps : MonoBehaviour
{
    public enum Etape { Non, Rejoint, SInstalle, Passe, SeReleve }
    public enum Endroit { Accroupi, Assis, Mur, Voiture }

    [Tooltip("Il va s'asseoir ou s'adosser jusqu'à cette distance, en mètres.")] [SerializeField] private float portee = 3f;
    [Tooltip("Aucun ennemi plus près que ça, en mètres.")] [SerializeField] private float ennemiA = 30f;
    [Tooltip("Durée montrée : base + par heure, au plus, en secondes.")] [SerializeField] private Vector3 duree = new Vector3(2f, 0.4f, 6f);

    /// <summary>D'autres raisons de refuser (un passager de mission, une filature). Renvoie une phrase, ou vide.</summary>
    public static readonly List<Func<string>> Refus = new List<Func<string>>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() => Refus.Clear();

    public Etape Actuelle { get; private set; }
    public Endroit Ou { get; private set; }
    public bool EnCours => Actuelle != Etape.Non;
    /// <summary>Où il en est, de 0 à 1, pendant que le temps défile.</summary>
    public float Avancement { get; private set; }
    /// <summary>Heures vraiment passées pendant la dernière attente, et ce qui l'a arrêtée (vide : rien).</summary>
    public double Passees { get; private set; }
    public string ArretePar { get; private set; } = "";
    public event Action Fini;

    /// <summary>Endroit choisi : point d'appui, et direction que son corps regarde.</summary>
    public Vector3 Point { get; private set; }
    public Vector3 Face { get; private set; }

    private MoteurDeplacement moteur;
    private ThirdPersonController personnage;
    private CommandesJoueur commandes;
    private Telephone telephone;
    private Souffle souffle;
    private Sante sante;
    private Nage nage;
    private Etat etat;
    private PoseAuRepos pose;
    private ReposAuVolant repos;
    private double debut, heures;
    private float t, dureeMontree, depuis, immobile;
    private Vector3 but;
    private bool stickLibre;
    private Text horloge;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        personnage = GetComponent<ThirdPersonController>();
        etat = new Etat("Attendre", Priorites.Geste) { PrendLeHaut = true, Fin = _ => { if (Actuelle is Etape.SInstalle or Etape.Passe) Arreter(""); } };
    }

    private void Start()
    {
        commandes = GetComponent<CommandesJoueur>();
        telephone = GetComponent<Telephone>();
        souffle = GetComponent<Souffle>();
        sante = GetComponent<Sante>();
        nage = GetComponent<Nage>();
        pose = gameObject.AddComponent<PoseAuRepos>();
    }

    private void OnEnable() => HeureJeu.Arrive += Interrompre;
    private void OnDisable() { HeureJeu.Arrive -= Interrompre; if (EnCours) Arreter(""); if (horloge != null) horloge.enabled = false; }

    /// <summary>Durée montrée à l'écran pour tant d'heures d'attente : minimum(6, 2 + 0,4 × attente).</summary>
    public float DureeMontree(double attente) => Mathf.Min(duree.z, duree.x + duree.y * (float)attente);

    /// <summary>Peut-il attendre ici et maintenant ? Sinon, une phrase simple dit pourquoi.</summary>
    public bool Possible(out string raison)
    {
        raison = "";
        if (EnCours) raison = "Vous attendez déjà.";
        else if (sante != null && sante.EstHorsDeCombat) raison = "Vous êtes à terre.";
        else if (Affrontement.EnCours) raison = "Pas en plein combat.";
        else if (nage != null && (nage.EnCours || nage.Profondeur > 0.6f)) raison = "Pas dans l'eau.";
        else if (AuVolant)
        {
            if (telephone.AuVolant.Voiture.SpeedKmh > 1.5f) raison = "Arrêtez d'abord la voiture.";
            else if (EnnemiProche()) raison = "Quelqu'un vous en veut, tout près d'ici.";
            else foreach (var r in Refus) { raison = r() ?? ""; if (raison != "") break; }
        }
        else if (!personnage.isActiveAndEnabled || !moteur.enabled) raison = "Pas maintenant, vous êtes occupé.";
        else if (!moteur.AuSol || moteur.Glisse || personnage.Etats.Corps != null) raison = "Pas maintenant, vous êtes occupé.";
        else if (EnnemiProche()) raison = "Quelqu'un vous en veut, tout près d'ici.";
        else foreach (var r in Refus) { raison = r() ?? ""; if (raison != "") break; }
        return raison == "";
    }

    private bool AuVolant => telephone != null && telephone.AuVolant != null && telephone.AuVolant.Conduit;
    // Les commandes qui le réveillent : marcher, ou accélérer et tourner
    private float Commande => Ou == Endroit.Voiture && AuVolant ? Mathf.Max(Mathf.Abs(telephone.AuVolant.Voiture.ThrottleInput), Mathf.Abs(telephone.AuVolant.Voiture.SteerInput)) : commandes != null ? commandes.Stick.magnitude : 0f;

    private bool EnnemiProche()
    {
        foreach (var c in CorpsPNJ.Tous)
        {
            if (c == null || c.gameObject == gameObject || (c.transform.position - transform.position).sqrMagnitude > ennemiA * ennemiA) continue;
            if (c.TryGetComponent<CombattantPNJ>(out var x) && x.isActiveAndEnabled && x.ARepere(gameObject) && x.Choix is not (Decision.Calme or Decision.HorsCombat or Decision.SeRend or Decision.Fuit)) return true;
        }
        return false;
    }

    /// <summary>Attend tant d'heures. Faux : refusé (voir raison).</summary>
    public bool Commencer(double combien, out string raison)
    {
        if (!Possible(out raison)) return false;
        if (combien <= 0d) { raison = "C'est déjà l'heure."; return false; }
        if (telephone != null) telephone.RangerTout();
        (heures, Passees, ArretePar, Avancement, t) = (combien, 0d, "", 0f, 0f);
        dureeMontree = DureeMontree(combien);
        depuis = Time.time;
        immobile = 0f;
        if (AuVolant)
        {
            // Il reste à sa place
            (Ou, Actuelle, Face) = (Endroit.Voiture, Etape.SInstalle, transform.forward);
            if (repos == null) repos = gameObject.AddComponent<ReposAuVolant>();
            repos.Prendre();
        }
        else { Choisir(); Actuelle = Etape.Rejoint; }
        stickLibre = Commande < 0.3f;
        return true;
    }

    // ------------------------------------------------------------------
    // Où s'installer
    // ------------------------------------------------------------------

    private static readonly Collider[] autour = new Collider[64];

    private void Choisir()
    {
        (Ou, but, Face) = (Endroit.Accroupi, transform.position, transform.forward);
        float mieux = portee;
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up * 0.4f, portee, autour, moteur.Decor, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = autour[i];
            if (moteur.EstAMoi(c) || c is TerrainCollider or CharacterController || c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic || c.GetComponentInParent<EnterableVehicle>() != null) continue;
            if (Assise(c, out var p, out var face, out var devant))
            {
                float d = Vector3.Distance(devant, transform.position);
                if (d < mieux && Accessible(devant)) (mieux, Ou, Point, Face, but) = (d, Endroit.Assis, p, face, devant);
            }
        }
        if (Ou == Endroit.Assis) return;
        mieux = portee;
        for (int i = 0; i < 16; i++)
        {
            Vector3 d = Quaternion.Euler(0f, transform.eulerAngles.y + 180f + i * 22.5f, 0f) * Vector3.forward, o = transform.position;
            if (!moteur.Rayon(o + Vector3.up * 1.35f, d, portee, out var h) || Mathf.Abs(h.normal.y) > 0.1f || h.distance > mieux || h.collider.GetComponentInParent<EnterableVehicle>() != null) continue;
            Vector3 m = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized, pied = new Vector3(h.point.x, o.y, h.point.z), ici = pied + m * 0.36f;
            // Un vrai mur : plein en bas comme en haut, et de la place devant
            bool plein = true;
            foreach (float y in new[] { 0.35f, 0.9f, 1.3f }) plein &= moteur.Rayon(pied + m * 0.3f + Vector3.up * y, -m, 0.36f, out var k) && Mathf.Abs(k.distance - 0.3f) < 0.05f;
            if (!plein || !moteur.PlaceLibre(ici + m * 0.05f, moteur.Reglages.hauteurDebout) || !Accessible(ici)) continue;
            (mieux, Ou, Point, Face, but) = (h.distance, Endroit.Mur, new Vector3(h.point.x, o.y, h.point.z), m, ici);
        }
    }

    // Un banc, une chaise, un muret : un plateau de 33 à 65 cm de haut, libre au-dessus et devant
    private bool Assise(Collider c, out Vector3 point, out Vector3 face, out Vector3 devant)
    {
        (point, face, devant) = (default, default, default);
        Vector3 o = transform.position, b = c.bounds.center;
        if (c.bounds.max.y < o.y + 0.3f) return false;
        Vector3 vers = c is MeshCollider { convex: false } ? new Vector3(b.x, o.y, b.z) : c.ClosestPoint(o + Vector3.up * 0.3f);
        Vector3 d = Vector3.ProjectOnPlane(vers - o, Vector3.up);
        if (d.sqrMagnitude < 0.0004f) return false;
        d.Normalize();
        if (!moteur.Rayon(o + Vector3.up * 0.3f, d, portee, out var h) || h.collider != c || Mathf.Abs(h.normal.y) > 0.3f) return false;
        face = Vector3.ProjectOnPlane(h.normal, Vector3.up).normalized;
        Vector3 bord = h.point, dedans = bord - face * 0.2f;
        dedans.y = o.y + 1.1f;
        if (!moteur.Rayon(dedans, Vector3.down, 1f, out var dessus) || dessus.normal.y < 0.95f) return false;
        float hauteur = dessus.point.y - o.y;
        if (hauteur is < 0.33f or > 0.65f) return false;
        // Assez profond, et rien au-dessus de la tête
        if (!moteur.Rayon(dedans - face * 0.04f, Vector3.down, 1f, out var fond) || Mathf.Abs(fond.point.y - dessus.point.y) > 0.03f) return false;
        if (moteur.Rayon(dessus.point + Vector3.up * 0.05f, Vector3.up, 0.95f, out _)) return false;
        point = new Vector3(bord.x, dessus.point.y, bord.z);
        devant = new Vector3(bord.x, o.y, bord.z) + face * (moteur.Corps.radius + 0.04f);
        return moteur.PlaceLibre(devant + face * 0.02f, moteur.Reglages.hauteurDebout);
    }

    private bool Accessible(Vector3 la)
    {
        Vector3 d = la - transform.position;
        d.y = 0f;
        return d.magnitude < 0.3f || !moteur.Sphere(transform.position + Vector3.up * 0.9f, moteur.Corps.radius * 0.8f, d.normalized, d.magnitude, out _);
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        Horloge();
        if (Actuelle == Etape.Non) return;
        if (Ou == Endroit.Voiture && !AuVolant) { Arreter(""); if (EnCours) Terminer(); return; } // il est descendu
        float dt = Time.deltaTime, stick = Commande;
        if (stick < 0.3f) stickLibre = true;
        else if (stickLibre && Actuelle != Etape.SeReleve) { Arreter(""); return; }
        if (Actuelle != Etape.SeReleve && (Affrontement.EnCours || sante != null && sante.EstHorsDeCombat)) { Arreter("On vous attaque !"); return; }
        // Le dos au mur : la caméra passe devant lui, sauf si le joueur la tourne lui-même
        if (Actuelle is Etape.SInstalle or Etape.Passe && Ou is Endroit.Assis or Endroit.Mur && personnage.CameraPied != null && personnage.CameraPied.DernierMouvement < depuis)
        {
            float devant = Quaternion.LookRotation(-Face).eulerAngles.y, ici = personnage.CameraPied.transform.eulerAngles.y, cote = Mathf.DeltaAngle(devant, ici) >= 0f ? 38f : -38f;
            personnage.CameraPied.TournerVers(devant + cote, 0.45f);
        }
        switch (Actuelle)
        {
            case Etape.Rejoint: Rejoindre(dt); break;
            case Etape.SInstalle:
                if (Ou is Endroit.Assis or Endroit.Mur) Tourner(dt);
                if (Ou == Endroit.Voiture ? repos.Poids >= 1f || Time.time - depuis > 5f : Time.time - depuis > (Ou == Endroit.Accroupi ? 0.75f : 1f)) { Actuelle = Etape.Passe; debut = HeureJeu.Total; t = 0f; }
                break;
            case Etape.Passe:
                t += dt;
                Avancement = Mathf.Clamp01(t / dureeMontree);
                double la = debut + heures * Doux(Avancement);
                bool stop = HeureJeu.Defiler(la - HeureJeu.Total);
                if (Actuelle != Etape.Passe) break;
                if (stop || Avancement >= 1f) Arreter(ArretePar, Avancement >= 1f);
                break;
            case Etape.SeReleve:
                if (Time.time - depuis > (Ou == Endroit.Accroupi ? 2.1f : 0.7f) || stick > 0.3f && Time.time - depuis > 0.3f) Terminer();
                break;
        }
    }

    // Lent au début et à la fin : on voit le jour glisser
    private static double Doux(float x) { double d = x; return d >= 1d ? 1d : d * d * (3d - 2d * d); }

    private void Rejoindre(float dt)
    {
        Vector3 reste = but - transform.position;
        reste.y = 0f;
        immobile = moteur.VitesseSol < 0.1f ? immobile + dt : 0f;
        bool arrive = reste.magnitude < 0.09f || Ou == Endroit.Accroupi, bloque = immobile > 0.6f && Time.time - depuis > 0.7f || Time.time - depuis > 5f;
        if (!arrive && !bloque)
        {
            moteur.AccroupiVoulu = false;
            moteur.Ordonner(reste.normalized * Mathf.Clamp(reste.magnitude / 0.35f, 0.3f, 1f), Allure.Marche);
            moteur.FaceVers = reste.magnitude < 0.8f ? Face : Vector3.zero;
            return;
        }
        if (!arrive && reste.magnitude > 0.3f) (Ou, Face) = (Endroit.Accroupi, transform.forward); // le chemin est bouché : il attend ici
        moteur.FaceVers = Vector3.zero;
        if (Ou == Endroit.Accroupi) moteur.AccroupiVoulu = true;
        moteur.Ordonner(Vector3.zero, Allure.Marche);
        etat.PiloteLeCorps = Ou != Endroit.Accroupi;
        if (!personnage.Etats.Demander(etat)) { Actuelle = Etape.Non; return; }
        if (Ou != Endroit.Accroupi) moteur.Arreter();
        (Actuelle, depuis) = (Etape.SInstalle, Time.time);
        pose.Prendre(this);
    }

    private void Tourner(float dt)
    {
        Quaternion q = Quaternion.LookRotation(Face, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, q, 1f - Mathf.Exp(-dt / 0.09f));
        Vector3 reste = but - transform.position;
        reste.y = 0f;
        moteur.AvancerAuSol(Vector3.ClampMagnitude(reste, 0.8f * dt));
    }

    // Un appel, un rappel : pile à l'heure prévue
    private void Interrompre(HeureJeu.RendezVous r) { if (Actuelle == Etape.Passe) ArretePar = r.Quoi; }

    /// <summary>Arrête l'attente là où elle en est.</summary>
    public void Arreter(string pourquoi) => Arreter(pourquoi, false);

    private void Arreter(string pourquoi, bool jusquAuBout)
    {
        if (Actuelle is Etape.Non or Etape.SeReleve) return;
        ArretePar = pourquoi ?? "";
        bool passait = Actuelle == Etape.Passe;
        if (passait)
        {
            Passees = HeureJeu.Total - debut;
            HeureJeu.FinDuDefilement(Passees);
            if (souffle != null) souffle.Remettre(100f);
        }
        if (Actuelle == Etape.Rejoint) { moteur.FaceVers = Vector3.zero; Terminer(); return; }
        (Actuelle, depuis) = (Etape.SeReleve, Time.time);
        if (Ou == Endroit.Accroupi) moteur.AccroupiVoulu = false;
        if (Ou == Endroit.Voiture) repos.Rendre(); else pose.Rendre(jusquAuBout);
        // Jusqu'au bout : il prend son temps pour se relever. Sinon le joueur est libre tout de suite.
        if (!jusquAuBout) Terminer();
        else if (Ou is Endroit.Assis or Endroit.Mur) personnage.Etats.Terminer(etat);
    }

    private void Terminer()
    {
        Actuelle = Etape.Non;
        if (Ou != Endroit.Voiture) personnage.Etats.Terminer(etat);
        Fini?.Invoke();
    }

    // L'heure qui défile, en grand
    private void Horloge()
    {
        bool voir = Actuelle == Etape.Passe || Actuelle == Etape.SeReleve && Passees > 0d && Time.time - depuis < 1.2f;
        if (horloge == null)
        {
            if (!voir) return;
            horloge = InterfaceJeu.Texte("Heure qui passe", InterfaceJeu.Racine, new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(700f, 130f), 84, TextAnchor.UpperCenter, Color.white);
            horloge.font = ReglagesTelephone.ParDefaut.Police(2);
            var o = horloge.gameObject.AddComponent<Shadow>();
            (o.effectColor, o.effectDistance) = (new Color(0f, 0f, 0f, 0.6f), new Vector2(2f, -2f));
        }
        float a = Mathf.MoveTowards(horloge.color.a, voir ? 1f : 0f, Time.deltaTime / 0.3f);
        horloge.color = new Color(1f, 1f, 1f, a);
        horloge.enabled = a > 0f;
        if (voir) horloge.text = $"{HeureJeu.Texte}\n<size=34>{Calendrier.Long(HeureJeu.Jour)}</size>";
    }
}
