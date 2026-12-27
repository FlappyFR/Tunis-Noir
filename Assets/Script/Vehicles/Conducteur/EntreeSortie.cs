using System;
using UnityEngine;

/// <summary>
/// Entrer dans une voiture et en sortir, par la portière la plus pratique. Fait marcher le personnage jusqu'à la poignée, puis conduit le corps
/// d'une pose clé à l'autre ; les mains et les pieds visent les vraies pièces de la voiture (FicheVehicule), et la portière suit la main.
/// Les temps sont ceux de docs/VOITURE.md. Une entrée ou une sortie rapide est le même geste, joué sur une horloge plus rapide.
/// PlayerVehicleInteraction garde la touche, les caméras et la fin (au volant ou à pied).
/// </summary>
[DefaultExecutionOrder(-5)] // Update : après les commandes, avant le moteur. LateUpdate : avant CorpsConducteur, qui exécute
[RequireComponent(typeof(CorpsConducteur))]
[DisallowMultipleComponent]
public class EntreeSortie : MonoBehaviour
{
    [Header("Choisir la portière")]
    [Tooltip("À moins de cette distance d'une poignée, la touche E sert à cette voiture avant tout le reste.")] [SerializeField] private float portee = 4f;
    [Tooltip("Plus loin, jusqu'à cette distance, il marche tout seul jusqu'à la portière si la voiture est devant lui et visible.")] [SerializeField] private float porteeEnMarchant = 12f;
    [Tooltip("Plus près que ça, il y va en marchant ; plus loin, en trottinant.")] [SerializeField] private float distanceDeMarche = 4.5f;
    [Tooltip("La voiture doit rouler à moins de cette vitesse, en km/h.")] [SerializeField] private float vitesseMaximum = 5f;
    [Tooltip("Ajouté à la distance pour le côté passager.")] [SerializeField] private float malusPassager = 2f;
    [Tooltip("En dessous, la portière est bloquée.")] [SerializeField] private float ouvertureMinimum = 40f;

    [Header("Portière")]
    [Tooltip("Ouverture pour sortir, en degrés.")] [SerializeField] private float ouvertureNormale = 57f;
    [Tooltip("Ouverture pour entrer, en degrés : il garde la portière en main.")] [SerializeField] private float ouvertureEntree = 47f;
    [Tooltip("Plus ouverte que ça, la portière n'est plus à portée de main depuis le siège : il la ramène en s'asseyant, il la lance en sortant.")] [SerializeField] private float ouvertureAPortee = 27f;
    [Tooltip("La portière reste ouverte ; elle se ferme avec la voiture si elle accélère plus que ça, en m/s².")] [SerializeField] private float accelerationQuiPresse = 1.2f;

    [Header("Interruptions")]
    [Tooltip("La voiture bouge de plus que ça pendant l'entrée : il est repoussé.")] [SerializeField] private float ecartMaximum = 0.5f;

    public enum Phase { Aucune, Approche, Refus, Entrer, Glisser, Fermer, Ouvrir, Sortir, Confiee }

    /// <summary>Une pose clé. Côté gauche : x négatif = dehors ; tout est retourné pour la portière droite.</summary>
    private struct Cle
    {
        public float t;
        public Vector3 bassin;
        public float lacet, dos, cote, courbe, assise;
        public Cle(float t, Vector3 bassin, float lacet, float dos, float cote, float courbe, float assise) =>
            (this.t, this.bassin, this.lacet, this.dos, this.cote, this.courbe, this.assise) = (t, bassin, lacet, dos, cote, courbe, assise);
    }

    // Du temps réel au temps du geste normal, pour les versions rapides
    private static readonly Vector2[] EntreeRapide = { new Vector2(0f, 0f), new Vector2(0.12f, 0.2f), new Vector2(0.2f, 0.4f), new Vector2(0.52f, 0.9f), new Vector2(0.9f, 1.32f), new Vector2(1.16f, 1.65f) };
    private static readonly Vector2[] SortieRapide = { new Vector2(0f, 0.1f), new Vector2(0.12f, 0.35f), new Vector2(0.2f, 0.45f), new Vector2(0.4f, 0.8f), new Vector2(1.1f, 1.66f) };

    private IOccupant lien;
    private CorpsConducteur corps;
    private MainsVolant mains;
    private PiedsPedales pieds;
    private RegardConducteur regardAssis;
    private GestesHabitacle gestes;
    private ThirdPersonController personnage;
    private MoteurDeplacement moteur;
    private CommandesJoueur commandes;
    private AnimationCorps anim;
    private Etat entrer, sortir;

    private EnterableVehicle voiture;
    private Habitacle h;
    private Portiere porte;
    private int cote;             // -1 = portière gauche, 1 = droite
    private bool vite, conducteur, pressee;
    private float t, rythme = 1f, attente, ouverture, sol, hanches, debutImmobile, commence;
    private bool stickLibre, claquee;
    private Vector3 departVoiture, sortie, versSortie;
    private Cle[] cles;
    private Vector2 regard, elanRegard;
    private readonly bool[] pasFait = new bool[12];

    public Phase EnCours { get; private set; }
    public bool Occupe => EnCours != Phase.Aucune;
    /// <summary>Le geste en cours est la version rapide.</summary>
    public bool Vite => vite;
    /// <summary>Temps du geste normal, en secondes (voir les tableaux de docs/VOITURE.md).</summary>
    public float Temps => t;
    public Portiere Porte => porte;
    /// <summary>-1 = portière gauche, 1 = droite.</summary>
    public int Cote => cote;

    /// <summary>Repères de contact : MainPoignee, PorteOuverte, Assis, PorteFermee, Debout.</summary>
    public event Action<string> Repere;

    private void Awake()
    {
        lien = GetComponent<IOccupant>();
        corps = GetComponent<CorpsConducteur>();
        mains = GetComponent<MainsVolant>();
        pieds = GetComponent<PiedsPedales>();
        regardAssis = GetComponent<RegardConducteur>();
        gestes = GetComponent<GestesHabitacle>();
        personnage = GetComponent<ThirdPersonController>();
        entrer = new Etat("Entrer en voiture", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, Duree = 5f, PartEngagee = 2f, IK = new Poids(), Fin = Interrompu };
        sortir = new Etat("Sortir de voiture", Priorites.Geste) { PiloteLeCorps = true, PrendLeHaut = true, Duree = 4f, PartEngagee = 2f, IK = new Poids(), Fin = Interrompu };
    }

    private void Start()
    {
        moteur = GetComponent<MoteurDeplacement>();
        commandes = GetComponent<CommandesJoueur>();
        anim = GetComponent<AnimationCorps>();
    }

    // ------------------------------------------------------------------
    // Choisir
    // ------------------------------------------------------------------

    /// <summary>Vérification légère, à chaque image : cette voiture a une fiche et une de ses poignées est à moins de 4 m.</summary>
    public bool APortee(EnterableVehicle v, out float distance)
    {
        distance = float.PositiveInfinity;
        if (!v.TryGetComponent(out Habitacle cabine) || cabine.Fiche == null || v.Car.SpeedKmh > vitesseMaximum || SortieRetournee.Renversee(v)) return false;
        if (Mathf.Abs(v.transform.InverseTransformPoint(transform.position).y) > 1.5f) return false;
        foreach (var c in new[] { ContactVehicule.PoigneeGauche, ContactVehicule.PoigneeDroite })
            distance = Mathf.Min(distance, Flat(v.transform.TransformPoint(cabine.PointAuRepos(c)) - transform.position).magnitude);
        if (distance < portee) return true;
        if (distance > porteeEnMarchant) return false;
        // De loin : celle qu'il regarde, et qu'il voit
        Vector3 vers = Flat(v.transform.position - transform.position);
        float angle = Vector3.Angle(transform.forward, vers);
        if (personnage != null && personnage.Vue != null) angle = Mathf.Min(angle, Vector3.Angle(Flat(personnage.Vue.forward), vers));
        if (angle > 55f || !Visible(v)) return false;
        distance += angle * 0.08f;
        return true;
    }

    /// <summary>Distance en dessous de laquelle la voiture passe avant tout le reste pour la touche E.</summary>
    public float PorteeProche => portee;

    // Rien entre ses yeux et la voiture : il ne part pas vers une voiture garée derrière un mur
    private bool Visible(EnterableVehicle v)
    {
        Vector3 yeux = transform.position + Vector3.up * 1.5f, vers = v.transform.TransformPoint(0f, 1f, 0f) - yeux;
        float d = vers.magnitude;
        return !moteur.Rayon(yeux, vers / d, d, out var touche) || touche.collider.transform.IsChildOf(v.transform);
    }

    /// <summary>
    /// La portière à prendre sur cette voiture, d'après la distance : +2 côté passager, +100 si elle est bloquée.
    /// Renvoie la note (infini si la voiture est trop loin).
    /// </summary>
    public float Choisir(EnterableVehicle v, out int meilleur)
    {
        meilleur = -1;
        float note = float.PositiveInfinity;
        if (v == null || !v.CanBeEntered || SortieRetournee.Renversee(v) || v.Car.SpeedKmh > vitesseMaximum || !v.TryGetComponent(out Habitacle cabine) || cabine.Fiche == null) return note;
        if (Mathf.Abs(v.transform.InverseTransformPoint(transform.position).y) > 1.5f) return note;
        for (int c = -1; c <= 1; c += 2)
        {
            Vector3 p = PointDEntree(cabine, c);
            float d = Flat(p - transform.position).magnitude;
            if (d > porteeEnMarchant + 3f && Flat(v.transform.TransformPoint(cabine.PointAuRepos(c < 0 ? ContactVehicule.PoigneeGauche : ContactVehicule.PoigneeDroite)) - transform.position).magnitude > porteeEnMarchant) continue;
            float n = d + (c > 0 ? malusPassager : 0f) + (Bloquee(cabine, v, c) ? 100f : 0f);
            if (n < note) { note = n; meilleur = c; }
        }
        return note;
    }

    /// <summary>Moins de 40° d'ouverture, ou pas la place de s'y tenir.</summary>
    public bool Bloquee(Habitacle cabine, EnterableVehicle v, int c)
    {
        if (c > 0 && !lien.ResteADroite && PassagerVoiture.De(cabine) != null) return true; // la place est prise
        var p = Portiere.De(cabine, c);
        if (p.AngleLibre() < ouvertureMinimum) return true;
        Vector3 point = PointDEntree(cabine, c);
        return !lien.SolSous(point, v, out float y) || Mathf.Abs(y - v.transform.position.y) > 0.6f || !lien.PlaceLibre(new Vector3(point.x, y, point.z), lien.Rayon * 0.8f, lien.Taille, v);
    }

    /// <summary>Où se placer pour ouvrir cette portière, et de quel côté se tourner.</summary>
    internal void PointPour(Habitacle cabine, int c, out Vector3 point, out Quaternion face)
    {
        point = PointDEntree(cabine, c);
        face = cabine.transform.rotation * Quaternion.Euler(0f, -c * 62f, 0f);
    }

    /// <summary>Le passager est devant la portière droite : il l'ouvre et s'assoit. Il ne passera pas au volant.</summary>
    public bool MonterADroite(EnterableVehicle v)
    {
        if (Occupe || v == null || !v.TryGetComponent(out Habitacle cabine) || cabine.Fiche == null || Bloquee(cabine, v, 1)) return false;
        (voiture, h, cote, vite, pressee) = (v, cabine, 1, false, false);
        porte = Portiere.De(h, 1);
        Commencer();
        return EnCours == Phase.Entrer;
    }

    // Seul le joueur a une machine d'états
    private bool Demander(Etat e) => personnage == null || personnage.Etats.Demander(e);
    private void Terminer(Etat e) { if (personnage != null) personnage.Etats.Terminer(e); }

    // Assis à droite, portière fermée ou non : le joueur passe au volant, le passager reste là
    private void ApresLaPlaceDroite()
    {
        if (!lien.ResteADroite) { Glisser(-1); return; }
        corps.Libre = null;
        corps.BusteGeste = Vector3.zero;
        if (regardAssis != null) regardAssis.Partir(regard);
        EnCours = Phase.Aucune;
    }

    private Vector3 PointDEntree(Habitacle cabine, int c)
    {
        Vector3 l = cabine.PointAuRepos(c < 0 ? ContactVehicule.PoigneeGauche : ContactVehicule.PoigneeDroite);
        return cabine.transform.TransformPoint(new Vector3(l.x + c * 0.40f, 0f, l.z - 0.27f));
    }

    // ------------------------------------------------------------------
    // Demandes
    // ------------------------------------------------------------------

    /// <summary>Le joueur veut monter. Faux si aucune portière n'est à portée.</summary>
    public bool Monter(EnterableVehicle v, bool rapide)
    {
        if (Occupe) { if (EnCours is Phase.Approche or Phase.Entrer && t < 0.5f) vite |= rapide; return false; }
        float note = Choisir(v, out int c);
        if (float.IsPositiveInfinity(note)) return false;
        voiture = v;
        h = v.GetComponent<Habitacle>();
        cote = c;
        porte = Portiere.De(h, c);
        vite = rapide;
        pressee = note >= 100f; // tout est bloqué : il essaiera la poignée
        EnCours = Phase.Approche;
        commence = Time.time;
        debutImmobile = -1f;
        stickLibre = commandes.Stick.magnitude < 0.3f;
        ailleurs = 0f;
        evite = 0;
        distanceAuDepart = Flat(PointDEntree(h, cote) - transform.position).magnitude;
        departVoiture = v.transform.position;
        return true;
    }

    /// <summary>Deuxième appui sur la touche : il se dépêche, si le geste vient de commencer.</summary>
    public void Presser()
    {
        if (EnCours == Phase.Approche || (EnCours == Phase.Entrer && t < 0.45f) || (EnCours is Phase.Ouvrir or Phase.Sortir && t < 0.6f)) vite = true;
    }

    /// <summary>Le joueur veut descendre. La voiture doit être presque arrêtée. Faux si les deux côtés sont bloqués.</summary>
    public bool Descendre(bool rapide)
    {
        if (Occupe && EnCours != Phase.Fermer) return false;
        if (!corps.Assis || corps.Libre.HasValue) return false;
        voiture = lien.CurrentVehicle;
        h = corps.Voiture;
        if (EnCours == Phase.Fermer) FinDeFermeture();
        // Son côté d'abord ; l'autre s'il n'y a pas la place
        if (lien.ResteADroite ? !TrouverLaSortie(1) : !TrouverLaSortie(-1) && (PassagerVoiture.De(voiture) != null || !TrouverLaSortie(1))) return false;
        vite = rapide;
        conducteur = !lien.ResteADroite;
        departVoiture = voiture.transform.position;
        t = 0f;
        attente = 0f;
        claquee = false;
        if (gestes != null) gestes.Partir(rapide);
        EnCours = Phase.Ouvrir;
        return true;
    }

    private bool TrouverLaSortie(int c)
    {
        var p = Portiere.De(h, c);
        float angle = p.AngleLibre();
        if (angle < ouvertureMinimum) return false;
        // Derrière la portière, là où elle ne le touche pas en se refermant ; sinon juste à côté du siège
        foreach (float z in new[] { -0.72f, -0.45f })
            foreach (float x in new[] { 1.34f, 1.2f })
            {
                Vector3 point = voiture.transform.TransformPoint(new Vector3(c * x, 0f, z));
                if (!lien.SolSous(point, voiture, out float y) || Mathf.Abs(y - voiture.transform.position.y) > 0.6f) continue;
                point.y = y;
                if (!lien.PlaceLibre(point, lien.Rayon * 0.85f, lien.Taille, voiture)) continue;
                (cote, porte, sortie) = (c, p, voiture.transform.InverseTransformPoint(point));
                ouverture = Mathf.Min(angle, ouvertureNormale);
                return true;
            }
        return false;
    }

    private object confie;

    /// <summary>Un autre script conduit la sortie (saut en marche, voiture retournée). Faux si un geste est déjà en cours.</summary>
    internal bool Confier(object qui)
    {
        if (Occupe) return false;
        confie = qui;
        EnCours = Phase.Confiee;
        return true;
    }
    internal bool EstConfieA(object qui) => EnCours == Phase.Confiee && confie == qui;
    internal void Reprendre(object qui) { if (confie == qui) { confie = null; if (EnCours == Phase.Confiee) EnCours = Phase.Aucune; } }

    /// <summary>Arrête tout de suite et remet le corps à pied à cet endroit (tests, téléportation, mise hors de combat).</summary>
    public void Oublier()
    {
        EnCours = Phase.Aucune;
        confie = null;
        suite = null;
        corps.Libre = null;
        if (mains != null) { mains.Rendre(0, this); mains.Rendre(1, this); }
        corps.BusteGeste = Vector3.zero;
        Terminer(entrer);
        Terminer(sortir);
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private Action suite; // fin d'un geste : faite au début de l'image suivante, avant l'Animator, pour que la pose se raccorde

    private void Update()
    {
        if (suite != null) { var s = suite; suite = null; s(); }
        if (EnCours == Phase.Approche) Approcher();
    }

    private void LateUpdate()
    {
        if (EnCours is Phase.Aucune or Phase.Approche or Phase.Confiee || suite != null) return;
        if (h == null || !corps.Assis) { Oublier(); return; }
        float dt = Time.deltaTime;
        rythme = 1f;
        if (vite && EnCours == Phase.Entrer) rythme = Pente(EntreeRapide, t);
        else if (vite && EnCours is Phase.Ouvrir or Phase.Sortir && vite) rythme = Pente(SortieRapide, t);
        t += dt * rythme;
        switch (EnCours)
        {
            case Phase.Refus: Refuser(); break;
            case Phase.Entrer: Entrer(); break;
            case Phase.Glisser: Glisse(); break;
            case Phase.Fermer: Fermer(); break;
            case Phase.Ouvrir: Ouvrir(); break;
            case Phase.Sortir: Sortir(); break;
        }
    }

    // Vitesse de l'horloge à ce moment du geste
    private static float Pente(Vector2[] carte, float geste)
    {
        for (int i = 1; i < carte.Length; i++) if (geste < carte[i].y || i == carte.Length - 1) return (carte[i].y - carte[i - 1].y) / (carte[i].x - carte[i - 1].x);
        return 1f;
    }

    // ------------------------------------------------------------------
    // Marcher jusqu'à la portière
    // ------------------------------------------------------------------

    private void Approcher()
    {
        if (voiture == null || !voiture.CanBeEntered || !personnage.enabled || personnage.Etats.Corps != null
            || voiture.Car.SpeedKmh > vitesseMaximum || Time.time - commence > 5f + distanceAuDepart * 1.3f) { EnCours = Phase.Aucune; return; }
        // Le joueur reprend la main : tout nouveau mouvement annule. Une touche déjà enfoncée en appuyant sur E
        // (il courait vers la voiture) n'annule que si elle l'emmène ailleurs.
        float stick = commandes.Stick.magnitude;
        if (stick < 0.3f) { stickLibre = true; ailleurs = 0f; }
        else if (stickLibre) { EnCours = Phase.Aucune; return; }
        else
        {
            ailleurs = Vector3.Angle(commandes.DansLeMonde(commandes.Stick), Flat(voiture.transform.position - transform.position)) > 60f ? ailleurs + Time.deltaTime : 0f;
            if (ailleurs > 0.2f) { EnCours = Phase.Aucune; return; }
        }

        Vector3 but = PointDEntree(h, cote), reste = Flat(but - transform.position);
        float d = reste.magnitude;
        if (moteur.VitesseSol < 0.15f) { if (debutImmobile < 0f) debutImmobile = Time.time; } else debutImmobile = -1f;
        bool coince = debutImmobile > 0f && Time.time - debutImmobile > 0.35f && Time.time - commence > 0.5f;
        if (d < 0.14f || (d < 0.32f && coince)) { Commencer(); return; }
        if (coince && Time.time - debutImmobile > 1f) { EnCours = Phase.Aucune; return; }

        Vector3 cible = Contourner(transform.position, but), vers = Flat(cible - transform.position);
        bool dernier = (cible - but).sqrMagnitude < 0.001f;
        bool calme = !vite && (commandes.MarcheChoisie || distanceAuDepart < distanceDeMarche);
        Allure allure = calme || dernier && d < 1.3f ? Allure.Marche : vite && d > 2f ? Allure.Sprint : Allure.Trot;
        moteur.AccroupiVoulu = false;
        Vector3 cap = vers.normalized;
        if (!dernier || d > 0.9f) cap = Eviter(cap, Mathf.Min(1.2f, vers.magnitude));
        moteur.Ordonner(cap * (dernier ? Mathf.Clamp(d / 0.35f, 0.3f, 1f) : 1f), allure);
        moteur.FaceVers = dernier && d < 0.7f ? voiture.transform.TransformDirection(Quaternion.Euler(0f, -cote * 62f, 0f) * Vector3.forward) : Vector3.zero;
    }

    private float ailleurs, distanceAuDepart;
    private int evite; // côté par lequel il contourne en ce moment : il n'hésite pas entre les deux

    // Un poteau, une poubelle, quelqu'un : il passe à côté
    private Vector3 Eviter(Vector3 cap, float loin)
    {
        Vector3 buste = transform.position + Vector3.up * 0.75f;
        bool Libre(Vector3 dir) => !moteur.Sphere(buste, personnage.Radius * 0.95f, dir, loin, out var t) || t.collider.transform.IsChildOf(voiture.transform);
        if (Libre(cap)) { evite = 0; return cap; }
        int premier = evite != 0 ? evite : 1;
        for (float a = 20f; a <= 100f; a += 20f)
            for (int k = 0; k < 2; k++)
            {
                int cote = k == 0 ? premier : -premier;
                Vector3 essai = Quaternion.Euler(0f, a * cote, 0f) * cap;
                if (!Libre(essai)) continue;
                evite = cote;
                return essai;
            }
        return cap;
    }

    // La voiture est sur le chemin : il en fait le tour par le côté le plus court
    private Vector3 Contourner(Vector3 ici, Vector3 but)
    {
        Transform v = voiture.transform;
        var boite = voiture.BodyCollider as BoxCollider;
        if (boite == null) return but;
        Vector2 P(Vector3 m) { Vector3 l = v.InverseTransformPoint(m) - boite.center; return new Vector2(l.x, l.z); }
        Vector2 a = P(ici), b = P(but), demi = new Vector2(boite.size.x, boite.size.z) * 0.5f, dur = demi + Vector2.one * 0.26f, large = demi + Vector2.one * 0.55f;
        // La boîte de la voiture compte les rétroviseurs : le point devant la portière ne doit pas s'y retrouver,
        // sinon aucun chemin n'y mène et il marcherait droit dans la voiture
        dur.x = Mathf.Min(dur.x, Mathf.Abs(b.x) - 0.03f);
        // Collé à la voiture : le chemin part du bord
        if (Mathf.Abs(a.x) < dur.x && Mathf.Abs(a.y) < dur.y)
        {
            if (dur.x - Mathf.Abs(a.x) < dur.y - Mathf.Abs(a.y)) a.x = (a.x < 0f ? -1f : 1f) * (dur.x + 0.01f);
            else a.y = (a.y < 0f ? -1f : 1f) * (dur.y + 0.01f);
        }
        if (!Coupe(a, b, dur)) return but;
        float mieux = float.PositiveInfinity;
        Vector2 premier = b;
        var coins = new Vector2[4];
        for (int i = 0; i < 4; i++) coins[i] = new Vector2((i & 1) == 0 ? -large.x : large.x, i < 2 ? -large.y : large.y);
        for (int i = 0; i < 4; i++)
        {
            if (Coupe(a, coins[i], dur)) continue;
            float d = (coins[i] - a).magnitude;
            if (!Coupe(coins[i], b, dur)) { if (d + (b - coins[i]).magnitude < mieux) { mieux = d + (b - coins[i]).magnitude; premier = coins[i]; } continue; }
            for (int j = 0; j < 4; j++)
            {
                if (j == i || Coupe(coins[i], coins[j], dur) || Coupe(coins[j], b, dur)) continue;
                float e = d + (coins[j] - coins[i]).magnitude + (b - coins[j]).magnitude;
                if (e < mieux) { mieux = e; premier = d < 0.3f ? coins[j] : coins[i]; }
            }
        }
        Vector3 l2 = new Vector3(premier.x, 0f, premier.y) + new Vector3(boite.center.x, 0f, boite.center.z);
        return v.TransformPoint(l2);
    }

    // Le segment traverse-t-il ce rectangle centré ?
    private static bool Coupe(Vector2 a, Vector2 b, Vector2 demi)
    {
        float t0 = 0f, t1 = 1f;
        Vector2 d = b - a;
        for (int i = 0; i < 2; i++)
        {
            if (Mathf.Abs(d[i]) < 1e-5f) { if (Mathf.Abs(a[i]) >= demi[i]) return false; continue; }
            float u = (-demi[i] - a[i]) / d[i], w = (demi[i] - a[i]) / d[i];
            if (u > w) (u, w) = (w, u);
            t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, w);
            if (t0 >= t1) return false;
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Repères de la voiture
    // ------------------------------------------------------------------

    private int Avant => cote < 0 ? 0 : 1;     // main et pied du côté de la portière, une fois assis
    private int Autre => 1 - Avant;
    private float Sens => cote < 0 ? 1f : -1f; // retourne les angles pour la portière droite
    private Vector3 V(float x, float y, float z) => new Vector3(Sens * x, y, z);
    private Vector3 Assise(bool volant)
    {
        h.Trouver(volant ? ContactVehicule.AssiseConducteur : ContactVehicule.AssisePassager, out var p, out _, out _);
        return corps.Local(p);
    }
    // Du milieu de la voiture à la poignée extérieure, portière fermée
    private float Largeur => Mathf.Abs(h.PointAuRepos(porte.Poignee).x);
    private float Dossier(bool volant) => volant ? corps.Dossier : h.Fiche.dossier;
    private float D(float duree) => duree / Mathf.Max(0.2f, rythme);
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    private static float Doux(float a, float b, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, x));

    private bool Une(int numero, float quand)
    {
        if (pasFait[numero] || t < quand) return false;
        pasFait[numero] = true;
        return true;
    }

    // ------------------------------------------------------------------
    // Entrer
    // ------------------------------------------------------------------

    private void Commencer()
    {
        bool refus = pressee;
        var etat = entrer;
        lien.Embarquer(voiture);
        if (!Demander(etat)) { lien.Debarquer(transform.position, transform.rotation); EnCours = Phase.Aucune; return; }
        conducteur = cote < 0;
        // Le sol sous ses pieds, dans le repère de la voiture
        sol = voiture.transform.InverseTransformPoint(transform.position).y;
        corps.Embarquer(h, 0.22f, !lien.ResteADroite);
        hanches = corps.Libre.Value.bassin.y - sol;
        ouverture = Mathf.Min(porte.AngleLibre(), ouvertureEntree);
        departVoiture = voiture.transform.position;
        Array.Clear(pasFait, 0, pasFait.Length);
        t = 0f; attente = 0f; vitessePorte = 0f; claquee = false;
        (regard, elanRegard) = (corps.Regard, Vector2.zero);
        var l = corps.Libre.Value;
        Vector3 s = Assise(conducteur);
        float d = Dossier(conducteur), x = Largeur, debout = sol + hanches;
        // Le toit est bas : la tête passe d'abord, penchée vers l'intérieur
        cles = new[]
        {
            new Cle(0f, l.bassin, l.lacet, l.dos, l.cote, l.courbe, 0f),
            new Cle(0.20f, V(-(x + 0.31f), debout - 0.075f, -0.58f), 58f * Sens, -15f, 0f, 6f, 0f),
            new Cle(0.42f, V(-(x + 0.33f), debout - 0.07f, -0.62f), 57f * Sens, -14f, 0f, 5f, 0f),
            new Cle(0.68f, V(-(x + 0.43f), debout - 0.055f, -0.75f), 45f * Sens, -13f, -7f * Sens, 5f, 0f),
            new Cle(0.90f, V(-(x + 0.24f), debout - 0.06f, -0.46f), 26f * Sens, -9f, 4f * Sens, 5f, 0f),
            new Cle(1.10f, V(-(x - 0.05f), Mathf.Lerp(debout, s.y, 0.34f), -0.16f), 12f * Sens, -8f, 40f * Sens, 16f, 0.25f),
            new Cle(1.32f, new Vector3(s.x - 0.03f * Sens, s.y + 0.015f, s.z), 7f * Sens, 4f, 17f * Sens, 10f, 0.85f),
            new Cle(1.42f, new Vector3(s.x, s.y - 0.018f, s.z), 4f * Sens, d * 0.7f, 6f * Sens, 4f, 1f),
            new Cle(1.65f, s, 0f, d, 0f, 0f, 1f),
        };
        if (refus) { cles = new[] { cles[0], cles[1], new Cle(1.1f, cles[2].bassin, cles[2].lacet, -5f, 0f, 2f, 0f), new Cle(1.5f, V(-(x + 0.62f), debout - 0.02f, -0.74f), 50f * Sens, 0f, 0f, 0f, 0f) }; EnCours = Phase.Refus; return; }
        pieds.Preparer(h);
        EnCours = Phase.Entrer;
    }

    private void Entrer()
    {
        // La voiture part sans lui : il est repoussé
        if (t < 1.32f && Flat(voiture.transform.position - departVoiture).magnitude > ecartMaximum) { Repousse(); return; }

        // La portière attend toujours le contact de la main
        bool tient = corps.Mains[Avant].Posee && Equals(corps.Mains[Avant].Cible, "poignée");
        if (!pasFait[0] && t >= 0.40f)
        {
            if (!tient && porte.Existe && porte.Fermee && attente < 0.6f) { attente += Time.deltaTime; t = 0.40f; }
            else { pasFait[0] = true; }
        }
        if (tient && Une(1, 0.05f)) Repere?.Invoke("MainPoignee");
        if (t > 0.30f && t < 0.75f && tient) porte.TirerPoignee(1f);
        if (pasFait[0] && t < 0.92f && porte.Angle < ouverture + 0.5f) porte.Tenir(Mathf.Max(porte.Angle, ouverture * Doux(0.40f, 0.86f, t)));
        if (Une(2, 0.9f)) Repere?.Invoke("PorteOuverte");
        // Il la ramène avec lui en s'asseyant, sinon il ne pourrait plus l'attraper
        if (!vite && porte.Existe && t > 0.78f && Equals(corps.Mains[Avant].Cible, "tirage"))
        {
            float voulu = AngleAPortee();
            vitessePorte = Mathf.MoveTowards(vitessePorte, Mathf.Clamp((porte.Angle - voulu) * 9f, 0f, 140f), 1600f * Time.deltaTime);
            porte.Tenir(Mathf.Max(Mathf.Min(voulu, porte.Angle), porte.Angle - vitessePorte * Time.deltaTime));
        }

        MainsPourEntrer();
        PiedsPourEntrer();
        Poser(t < 0.42f ? corps.Local(h.Point(porte.Poignee)) : t < 0.85f ? corps.Local(h.Point(porte.Toit)) + new Vector3(0.1f * Sens, -0.45f, 0.1f) : t < 1.2f ? Assise(conducteur) + new Vector3(0f, 0.35f, 0.5f) : Loin());
        if (Une(3, 1.32f)) { Repere?.Invoke("Assis"); if (h.TryGetComponent(out DefautVehicule manie)) manie.SAssoit(conducteur ? -1 : 1); }

        // Assis, il n'attend plus rien : le joueur peut déjà rouler
        if (conducteur && t > 1.36f && !voiture.Car.HasDriver && lien.VeutRouler) lien.Demarrer();
        if (t < 1.65f) return;
        corps.BusteGeste = Vector3.zero;
        if (conducteur) { Assoir(); return; }
        // Côté passager : il ferme, puis passe à la place du conducteur
        pressee = vite;
        if (vite || !porte.Existe || porte.Fermee) ApresLaPlaceDroite();
        else { EnCours = Phase.Fermer; t = 0f; attente = 0f; Array.Clear(pasFait, 0, pasFait.Length); }
    }

    private float vitessePorte;

    // La plus grande ouverture à laquelle sa main tient encore la poignée intérieure sans qu'il se torde
    private float AngleAPortee()
    {
        var bras = corps.Corps.Bras[Avant];
        Vector3 epaule = bras.haut.position;
        var piece = cote < 0 ? PieceVehicule.PortiereGauche : PieceVehicule.PortiereDroite;
        h.PoseDe(piece, porte.Angle, out Vector3 p0, out Quaternion r0);
        Vector3 local = Quaternion.Inverse(r0) * (h.Point(porte.Tirage) - p0);
        float portee = bras.longueur * 0.95f + corps.Corps.Doigts[Avant].LongueurPaume * 0.6f;
        float a = porte.Angle;
        for (; a > 22f; a -= 1.5f)
        {
            h.PoseDe(piece, a, out Vector3 p, out Quaternion r);
            if (Vector3.Distance(p + r * local, epaule) < portee) break;
        }
        return a;
    }

    private void MainsPourEntrer()
    {
        // Main du côté de la portière : la poignée, puis la tranche, puis de quoi s'asseoir sans tomber
        bool tirage = t >= 0.75f && !vite && porte.Existe;
        if (tirage) Tirage(D(0.23f));
        else if (t < 0.61f) Contact(Avant, "poignée", porte.Poignee, 0.022f, 0.86f, Doigts.Volant, D(0.18f), new Vector3(-0.2f * Sens, 0.3f, 0f), 0.03f);
        else if (t < 1.0f) Tranche(Avant, D(0.13f));
        else if (conducteur) SurLeVolant(Avant, cote < 0 ? -62f : 62f, D(0.24f));
        else Contact(Avant, "tableau", ContactVehicule.TableauPassager, 0.02f, 0.5f, Doigts.Plats, D(0.26f), Vector3.back, 0.04f);
        // L'autre main : le toit, puis le volant
        if (t < 0.74f) Pendre(Autre, D(0.25f));
        else if (t < 1.30f) Contact(Autre, "toit", porte.Toit, 0.012f, 0.45f, Doigts.Detendus, D(0.24f), new Vector3(-0.3f * Sens, 0.6f, -0.2f), 0.07f);
        else if (conducteur) SurLeVolant(Autre, cote < 0 ? 78f : -78f, D(0.26f));
        else corps.Mains[Autre].Viser("cuisse", corps.SurLaCuisse(Autre), D(0.3f), Vector3.up, 0.05f);
    }

    private void PiedsPourEntrer()
    {
        float x = Mathf.Abs(cles[1].bassin.x);
        // Un pas pour se placer, un demi-pas en arrière en tirant, puis une jambe après l'autre par-dessus le seuil
        if (t < 0.42f) { PiedAuSol(Autre, cles[1], 0.10f, D(0.16f), 0.05f, 1); if (t > 0.08f) PiedAuSol(Avant, cles[1], -0.11f, D(0.16f), 0.05f, 1); }
        else if (t < 0.74f) { PiedAuSol(Autre, cles[3], 0.10f, D(0.17f), 0.07f, 2); if (t > 0.54f) PiedAuSol(Avant, cles[3], -0.10f, D(0.16f), 0.07f, 2); }
        else
        {
            if (t < 1.34f) Pied(Avant, "appui", V(-(x - 0.10f), sol, -0.12f), V(0.30f, 0f, 0.95f), D(0.17f), 0.08f);
            else Dedans(Avant, D(0.28f), 0.34f);
            if (t > 0.88f) Dedans(Autre, D(0.30f), 0.36f);
        }
    }

    private void Dedans(int pied, float duree, float levee)
    {
        if (conducteur) { pieds.Repos(pied, out Vector3 talon, out Vector3 dir); corps.Pieds[pied].Viser("dedans", talon, dir, duree, levee); return; }
        Vector3 p = corps.Local(h.Point(pied == 0 ? ContactVehicule.PiedPassagerGauche : ContactVehicule.PiedPassagerDroit));
        corps.Pieds[pied].Viser("dedans", p, new Vector3(pied == 0 ? -0.10f : 0.12f, 0.02f, 1f), duree, levee);
    }

    // Au volant : le corps reprend sa conduite normale. S'il n'est pas pressé, il ferme la portière
    private void Assoir()
    {
        corps.Libre = null;
        if (regardAssis != null) regardAssis.Partir(regard);
        Terminer(entrer);
        lien.PrendreLeVolant();
        if (gestes != null) gestes.Installe();
        if (porte.Existe && !porte.Fermee && !vite && cote < 0) { mains.Preter(Avant, this); EnCours = Phase.Fermer; t = 0f; attente = 0f; claquee = false; Array.Clear(pasFait, 0, pasFait.Length); }
        else EnCours = Phase.Aucune;
    }

    // ------------------------------------------------------------------
    // Fermer la portière depuis le siège
    // ------------------------------------------------------------------

    private void Fermer()
    {
        bool auVolant = !corps.Libre.HasValue;
        var main = corps.Mains[Avant];
        if (!auVolant) { Tenir(); corps.Mains[Autre].Viser("cuisse", corps.SurLaCuisse(Autre), 0.3f, Vector3.up, 0.05f); Poser(t < 0.7f ? corps.Local(h.Point(porte.Tirage)) : Loin()); }
        else if (t < 0.7f) regardAssis.Accompagner(corps.Local(h.Point(porte.Tirage)), 0.1f);
        // Il démarre avant d'avoir fermé : l'accélération s'en charge, sa main revient au volant
        if (auVolant && !pasFait[0] && (h.Conduite.AccelerationAvant > accelerationQuiPresse || h.Conduite.VitesseKmh > 6f)) { FinDeFermeture(); return; }
        if (!porte.Existe) { FinDeFermeture(); return; }
        if (auVolant && !mains.Preter(Avant, this)) { t = 0f; return; }

        if (t < 0.62f || !claquee)
        {
            Tirage(0.27f);
            bool tient = main.Posee && main.Manque < 0.05f;
            if (!pasFait[0])
            {
                if (!tient && attente < 0.9f) { attente += Time.deltaTime; t = 0f; return; }
                // Hors de portée : il renonce, elle se fermera en roulant
                if (!tient) { FinDeFermeture(); return; }
                pasFait[0] = true; depuis = porte.Angle; t = 0.2f;
            }
            else
            {
                // Lentement d'abord, puis de plus en plus vite : elle claque
                float u = Mathf.Clamp01((t - 0.2f) / 0.40f);
                porte.Tenir(depuis * (1f - u * u));
                if (porte.Fermee) { claquee = true; Repere?.Invoke("PorteFermee"); t = Mathf.Max(t, 0.62f); }
                else if (u >= 1f) claquee = true;
            }
            return;
        }
        if (auVolant || t > 0.75f) FinDeFermeture();
    }
    private float depuis;

    private void FinDeFermeture()
    {
        mains.Rendre(Avant, this);
        if (corps.Libre.HasValue) { ApresLaPlaceDroite(); return; }
        EnCours = Phase.Aucune;
    }

    // ------------------------------------------------------------------
    // Passer d'un siège à l'autre
    // ------------------------------------------------------------------

    // vers : -1 = place du conducteur, 1 = place du passager
    private void Glisser(int vers)
    {
        versVolant = vers < 0;
        if (!corps.Libre.HasValue) { corps.Libre = corps.PostureAssise(); corps.Raccorder(0.12f); Demander(sortir); }
        Vector3 a = Assise(!versVolant), b = Assise(versVolant);
        float s = versVolant ? -1f : 1f, da = Dossier(!versVolant), db = Dossier(versVolant);
        float y = Mathf.Max(a.y, b.y);
        // Le bassin passe au-dessus du frein à main, la tête reste sous le toit
        cles = new[]
        {
            new Cle(0f, a, 0f, da, 0f, 0f, 1f),
            new Cle(0.32f, new Vector3(a.x + s * 0.10f, y + 0.055f, a.z + 0.02f), s * 10f, 3f, s * 18f, 14f, 1f),
            new Cle(0.80f, new Vector3(s * 0.02f, y + 0.10f, a.z - 0.01f), s * 7f, 2f, s * 29f, 22f, 0.95f),
            new Cle(1.12f, new Vector3(b.x - s * 0.11f, y + 0.045f, b.z), -s * 5f, 9f, s * 18f, 16f, 1f),
            new Cle(1.36f, new Vector3(b.x - s * 0.01f, b.y, b.z), -s * 2f, db * 0.98f, s * 4f, 2f, 1f),
            new Cle(1.60f, b, 0f, db, 0f, 0f, 1f),
        };
        Array.Clear(pasFait, 0, pasFait.Length);
        t = 0f;
        if (versVolant) pieds.Preparer(h);
        EnCours = Phase.Glisser;
    }
    private bool versVolant;

    private void Glisse()
    {
        int premier = versVolant ? 0 : 1, second = 1 - premier;
        if (vite) t += Time.deltaTime * 0.35f;
        // Une main sur le volant, l'autre sur le dossier du siège qu'il quitte
        if (versVolant)
        {
            // D'abord le bord du volant le plus proche, puis sa vraie place
            if (t < 0.95f) SurLeVolant(0, 62f, 0.3f); else SurLeVolant(0, -48f, 0.32f, "volant, à gauche");
            if (t < 1.10f) Contact(1, "dossier", ContactVehicule.DossierPassager, 0.02f, 0.05f, Doigts.Detendus, 0.3f, Vector3.up, 0.08f, new Vector3(-0.12f, 0f, 0f));
            else SurLeVolant(1, 84f, 0.34f);
        }
        else
        {
            if (t < 0.8f) SurLeVolant(1, 70f, 0.2f); else corps.Mains[1].Viser("cuisse", corps.SurLaCuisse(1), 0.3f, Vector3.up, 0.05f);
            if (t < 1.2f) Contact(0, "dossier", ContactVehicule.DossierConducteur, 0.02f, 0.05f, Doigts.Detendus, 0.3f, Vector3.up, 0.08f, new Vector3(0.12f, 0f, 0f));
            else corps.Mains[0].Viser("cuisse", corps.SurLaCuisse(0), 0.3f, Vector3.up, 0.05f);
        }
        conducteur = versVolant;
        if (t > 0.12f) Dedans(premier, 0.42f, 0.17f);
        if (t > 0.78f) Dedans(second, 0.42f, 0.17f);
        Poser(t < 0.9f ? Assise(versVolant) + new Vector3(0f, 0.30f, 0.45f) : Loin());

        if (versVolant && t > 1.36f && !voiture.Car.HasDriver && lien.VeutRouler) lien.Demarrer();
        if (t < 1.60f) return;
        if (versVolant) { cote = -1; Assoir(); EnCours = Phase.Aucune; }
        else { t = 0f; attente = 0f; EnCours = Phase.Ouvrir; }
    }

    // ------------------------------------------------------------------
    // Sortir
    // ------------------------------------------------------------------

    private void Ouvrir()
    {
        bool auVolant = !corps.Libre.HasValue;
        // Par l'autre portière : il se détache d'abord, puis il change de siège
        if (auVolant && cote > 0 && !lien.ResteADroite)
        {
            if ((gestes == null || gestes.PretASortir || t > 1.2f) && t > (gestes != null && gestes.EnCours(1) != null ? 0.45f : 0f)) { QuitterLeVolant(); Glisser(1); }
            return;
        }
        if (!porte.Existe || porte.Angle > ouverture - 3f) { if (t < 0.7f) t = 0.7f; }
        else
        {
            // Un œil dans le rétroviseur, puis le loquet, puis il pousse
            if (auVolant)
            {
                regardAssis.Accompagner(t < 0.22f ? corps.Local(h.Point(ContactVehicule.Retroviseur)) : corps.Local(h.Point(porte.Loquet)), 0.12f);
                if (!mains.Preter(Avant, this)) { t = 0f; attente += Time.deltaTime; if (attente < 1f) return; }
            }
            else { Tenir(); Poser(corps.Local(h.Point(porte.Loquet))); }
            bool loquet = t < 0.52f;
            if (loquet) Contact(Avant, "loquet", porte.Loquet, 0.016f, 0.95f, Doigts.Pince, D(0.24f), new Vector3(0.3f * Sens, 0.2f, 0f), 0.03f);
            else Tirage(D(0.13f), "pousse");
            bool tient = corps.Mains[Avant].Posee && Equals(corps.Mains[Avant].Cible, "loquet");
            if (porte.CoupsDEpaule > 0 && t >= 0.34f && tient) { t = 0.34f; DonnerDeLEpaule(); return; }
            if (!pasFait[0] && t >= 0.35f) { if (!tient && attente < 0.8f) { attente += Time.deltaTime; t = 0.35f; return; } pasFait[0] = true; Repere?.Invoke("MainPoignee"); }
            if (pasFait[0])
            {
                porte.TirerLoquet(t < 0.62f ? 1f : 0f);
                // Il la pousse tant que sa main l'atteint, puis elle finit sur son élan
                float portee = Mathf.Min(ouvertureAPortee, ouverture);
                if (t > 0.40f) porte.Tenir(Mathf.Max(porte.Angle, portee * Mathf.Pow(Mathf.InverseLerp(0.40f, 0.70f, t), 1.6f)));
            }
        }
        if (t < 0.70f) return;
        if (auVolant && gestes != null && !gestes.PretASortir && t < 1.7f) return; // encore attaché
        if (porte.Existe && porte.Angle < ouverture - 3f) porte.Lancer(ouverture > ouvertureNormale - 1f ? 125f : 45f);
        CommencerASortir();
    }

    // La portière est coincée : il se recule, puis la heurte de l'épaule
    private void DonnerDeLEpaule()
    {
        float avant = coup;
        coup += Time.deltaTime / 0.46f;
        float a = coup < 0.45f ? -0.45f * Mathf.SmoothStep(0f, 1f, coup / 0.45f) : coup < 0.62f ? Mathf.Lerp(-0.45f, 1f, (coup - 0.45f) / 0.17f) : 1f - Mathf.SmoothStep(0f, 1f, (coup - 0.62f) / 0.38f);
        Vector3 buste = new Vector3(2f * a, -5f * cote * a, 17f * cote * a);
        if (gestes != null && !corps.Libre.HasValue) gestes.Elan = buste; else corps.BusteGeste = buste;
        porte.TirerLoquet(1f);
        if (avant < 0.62f && coup >= 0.62f)
        {
            porte.Forcer();
            var caisse = ReponseCaisse.De(h);
            if (caisse != null) caisse.Cogner(new Vector3(0f, 0f, -4f * cote), 0.35f);
            Repere?.Invoke("CoupDEpaule");
        }
        if (coup >= 1f) coup = 0f;
        else if (porte.CoupsDEpaule == 0) coup = 0f;
    }
    private float coup;

    private void QuitterLeVolant() { if (gestes != null) gestes.Quitter(); }

    private void CommencerASortir()
    {
        QuitterLeVolant();
        if (!corps.Libre.HasValue) { mains.Rendre(Avant, this); regard = corps.Regard; corps.Libre = corps.PostureAssise(); corps.Raccorder(0.15f); Demander(sortir); }
        else regard = corps.Regard;
        lien.LacherLeVolant();
        if (!lien.ResteADroite) h.Conduite.PrendreLeContact(vite ? true : (bool?)null); // pressé, il laisse tourner le moteur
        lachee = claquee = false;
        conducteur = cote < 0;
        Array.Clear(pasFait, 0, pasFait.Length);
        Vector3 s = Assise(conducteur);
        float x = Largeur, d = Dossier(conducteur);
        lien.SolSous(voiture.transform.TransformPoint(sortie), voiture, out float y);
        sol = voiture.transform.InverseTransformPoint(new Vector3(voiture.transform.TransformPoint(sortie).x, y, voiture.transform.TransformPoint(sortie).z)).y;
        if (hanches < 0.5f) hanches = corps.HauteurDebout;
        float debout = sol + hanches, dehors = Mathf.Abs(sortie.x);
        // Peu de place : il sort de profil, le dos contre la voiture
        bool profil = ouverture < 55f && porte.AngleLibre() < 55f;
        float face = profil ? -72f : -34f;
        cles = new[]
        {
            new Cle(0.70f, s, 0f, d, 0f, 0f, 1f),
            new Cle(0.95f, new Vector3(s.x - 0.09f * Sens, s.y + 0.02f, s.z), 0.9f * face * Sens, -4f, -12f * Sens, 14f, 0.95f),
            new Cle(1.18f, V(-(x - 0.16f), Mathf.Lerp(s.y, debout, 0.24f), s.z + 0.01f), face * Sens, -24f, -24f * Sens, 24f, 0.6f),
            new Cle(1.42f, V(-(x + 0.11f), Mathf.Lerp(s.y, debout, 0.82f), -0.14f), 0.75f * face * Sens, -17f, -8f * Sens, 10f, 0.12f),
            new Cle(1.64f, V(-Mathf.Min(dehors, x + 0.42f), debout - 0.055f, -0.27f), (profil ? -50f : -4f) * Sens, -13f, -8f * Sens, 5f, 0f),
            new Cle(1.90f, new Vector3(sortie.x, debout - 0.04f, sortie.z), 22f * Sens, -7f, 0f, 2f, 0f),
            new Cle(2.20f, new Vector3(sortie.x, debout - 0.01f, sortie.z), 26f * Sens, 0f, 0f, 0f, 0f),
        };
        t = 0.70f;
        EnCours = Phase.Sortir;
    }

    private void Sortir()
    {
        if (Flat(voiture.transform.position - departVoiture).magnitude > ecartMaximum && t < 1.3f) departVoiture = voiture.transform.position; // il suit la voiture, encore assis dessus
        bool referme = !vite && porte.Existe;

        // Mains : la portière et le volant pour se pousser, puis le toit
        if (t < 1.12f) corps.Mains[Avant].Viser("cuisse", corps.SurLaCuisse(Avant), D(0.26f), Vector3.up, 0.04f); // il s'appuie sur sa jambe pour se lever
        else if (t < 1.44f || !referme || lachee) Pendre(Avant, D(0.28f));
        else Tranche(Avant, D(0.20f));
        if (t < 1.08f) { if (conducteur) SurLeVolant(Autre, cote < 0 ? 50f : -50f, D(0.18f)); else Contact(Autre, "tableau", ContactVehicule.TableauPassager, 0.02f, 0.5f, Doigts.Plats, D(0.2f), Vector3.back, 0.04f); }
        else if (t < 1.50f) Contact(Autre, "toit", porte.Toit, 0.012f, 0.45f, Doigts.Detendus, D(0.20f), new Vector3(-0.5f * Sens, 0.4f, -0.2f), 0.06f);
        else Pendre(Autre, D(0.3f));

        // Pieds
        float x = Largeur;
        if (t > 0.78f && t < 1.56f) Pied(Avant, "dehors", V(-Mathf.Min(Mathf.Abs(sortie.x), x + 0.30f), sol, 0.02f), V(-0.42f, 0f, 0.9f), D(0.30f), 0.20f);
        if (t > 1.08f && t < 1.62f) Pied(Autre, "dehors", V(-Mathf.Min(Mathf.Abs(sortie.x) - 0.05f, x + 0.24f), sol, -0.28f), V(-0.10f, 0f, 1f), D(0.30f), 0.28f);
        if (t >= 1.56f) PiedAuSol(Avant, cles[5], -0.10f, D(0.19f), 0.07f, 5);
        if (t >= 1.68f) PiedAuSol(Autre, cles[5], 0.10f, D(0.19f), 0.07f, 5);

        // Portière : il la tire par la tranche, puis la lâche ; elle finit sur son élan
        if (referme && !claquee && t > 1.5f)
        {
            if (porte.Fermee) { claquee = true; Repere?.Invoke("PorteFermee"); }
            else if (!lachee && (pasFait[4] || (corps.Mains[Avant].Posee && corps.Mains[Avant].Manque < 0.06f)))
            {
                if (!pasFait[4]) { pasFait[4] = true; depuis = porte.Angle; debutFerme = t; }
                float u = Mathf.Clamp01((t - debutFerme) / 0.30f), lacher = Mathf.Min(24f, depuis);
                porte.Tenir(Mathf.Lerp(depuis, lacher, u * u));
                if (u >= 1f) { lachee = true; porte.Lancer(-210f); }
            }
        }

        Poser(t < 1.3f ? new Vector3(sortie.x * 1.5f, sol + 0.9f, sortie.z + 1.4f) : referme && t < 2.08f ? corps.Local(h.Point(porte.Poignee)) : corps.Local(corps.Corps.Tete.position) + V(0.4f, 0f, 2f));

        bool reprend = t > 1.70f && commandes != null && lien.VeutMarcher;
        if (t < (vite ? 1.66f : 2.20f) && !(reprend && (claquee || vite))) return;
        if (!vite && porte.Existe && !porte.Fermee && !lachee) porte.Lancer(-210f);
        var l = corps.Libre.Value;
        Vector3 p = voiture.transform.TransformPoint(new Vector3(l.bassin.x, sol, l.bassin.z));
        Quaternion face2 = Quaternion.LookRotation(Flat(voiture.transform.rotation * Quaternion.Euler(0f, l.lacet, 0f) * Vector3.forward));
        suite = () =>
        {
            EnCours = Phase.Aucune;
            Terminer(sortir);
            lien.Debarquer(p, face2);
            Repere?.Invoke("Debout");
        };
    }
    private float debutFerme;
    private bool lachee;

    // ------------------------------------------------------------------
    // Portière bloquée, voiture qui part, interruption
    // ------------------------------------------------------------------

    // Il tire deux fois sur la poignée, qui résiste, puis recule
    private void Refuser()
    {
        if (t < 0.98f)
        {
            Contact(Avant, "poignée", porte.Poignee, 0.022f, 0.86f, Doigts.Volant, 0.18f, new Vector3(-0.2f * Sens, 0.3f, 0f), 0.03f);
            bool tient = corps.Mains[Avant].Posee;
            float coup = tient ? Mathf.Max(Doux(0.28f, 0.36f, t) * Doux(0.52f, 0.42f, t), Doux(0.60f, 0.68f, t) * Doux(0.84f, 0.74f, t)) : 0f;
            porte.TirerPoignee(coup);
            if (coup > 0.01f) porte.Tenir(1.4f * coup); // un peu de jeu dans la serrure
            corps.BusteGeste = new Vector3(-7f * coup, 0f, 0f);
        }
        else Pendre(Avant, 0.3f);
        Pendre(Autre, 0.25f);
        if (t < 0.95f) { PiedAuSol(Autre, cles[1], 0.10f, 0.16f, 0.05f, 1); if (t > 0.08f) PiedAuSol(Avant, cles[1], -0.11f, 0.16f, 0.05f, 1); }
        else { PiedAuSol(Autre, cles[3], 0.10f, 0.2f, 0.07f, 2); if (t > 1.12f) PiedAuSol(Avant, cles[3], -0.10f, 0.2f, 0.07f, 2); }
        Poser(t < 1f ? corps.Local(h.Point(porte.Poignee)) : corps.Local(h.Point(porte.Toit)) + new Vector3(0f, 0.1f, 0.6f));
        if (t < 1.5f) return;
        suite = () => RendreAPied();
    }

    private void RendreAPied()
    {
        var l = corps.Libre.Value;
        Vector3 p = voiture.transform.TransformPoint(new Vector3(l.bassin.x, sol, l.bassin.z));
        Quaternion face = Quaternion.LookRotation(Flat(voiture.transform.rotation * Quaternion.Euler(0f, l.lacet, 0f) * Vector3.forward));
        EnCours = Phase.Aucune;
        corps.BusteGeste = Vector3.zero;
        Terminer(entrer);
        lien.Debarquer(p, face);
    }

    private void Repousse()
    {
        Vector3 v = voiture.Car.GetComponent<Rigidbody>().linearVelocity;
        // Jamais dans la tôle : il retombe à côté de la portière
        var l = corps.Libre.Value;
        l.bassin.x = Sens * -Mathf.Max(Mathf.Abs(l.bassin.x), 1.42f);
        corps.Libre = l;
        suite = () =>
        {
            RendreAPied();
            if (moteur == null || anim == null) return;
            moteur.ImposerVitesse(Vector3.ClampMagnitude(Flat(v) * 0.5f + voiture.transform.right * cote * 1.2f, 3f));
            anim.Jouer(Geste.TrebucherArriere, 0.1f, 1.4f, 0.1f);
        };
    }

    /// <summary>Un choc violent : s'il est encore surtout dehors, il lâche tout et se retrouve debout à côté. Sinon, la voiture le protège.</summary>
    public bool Lacher()
    {
        if (EnCours is not (Phase.Entrer or Phase.Sortir or Phase.Refus) || !corps.Libre.HasValue || Mathf.Abs(corps.Libre.Value.bassin.x) < 0.95f) return false;
        suite = null;
        Terminer(entrer);
        Terminer(sortir);
        Interrompu(true);
        return true;
    }

    // Un choc, une mise hors de combat : tout lâcher proprement
    private void Interrompu(bool interrompu)
    {
        if (!interrompu || !Occupe) return;
        EnCours = Phase.Aucune;
        corps.BusteGeste = Vector3.zero;
        if (mains != null) { mains.Rendre(0, this); mains.Rendre(1, this); }
        if (!corps.Libre.HasValue) return;
        var l = corps.Libre.Value;
        float x = Mathf.Max(Mathf.Abs(l.bassin.x), 1.28f);
        Vector3 p = voiture.transform.TransformPoint(new Vector3(cote * x, sol, l.bassin.z));
        lien.Debarquer(p, transform.rotation);
    }

    // ------------------------------------------------------------------
    // Corps
    // ------------------------------------------------------------------

    // Le corps suit les poses clés sur une courbe lisse, et regarde ce point (repère de la voiture)
    private void Poser(Vector3 regarde)
    {
        if (EnCours is Phase.Entrer or Phase.Glisser or Phase.Sortir or Phase.Refus)
        {
            int i = 1;
            while (i < cles.Length - 1 && t > cles[i].t) i++;
            var a = cles[i - 1]; var b = cles[i];
            float duree = Mathf.Max(0.0001f, b.t - a.t), u = Mathf.Clamp01((t - a.t) / duree);
            float Courbe(Func<Cle, float> f)
            {
                float pa = i > 1 ? (f(b) - f(cles[i - 2])) / Mathf.Max(0.0001f, b.t - cles[i - 2].t) : 0f;
                float pb = i < cles.Length - 1 ? (f(cles[i + 1]) - f(a)) / Mathf.Max(0.0001f, cles[i + 1].t - a.t) : 0f;
                float u2 = u * u, u3 = u2 * u;
                return (2f * u3 - 3f * u2 + 1f) * f(a) + (u3 - 2f * u2 + u) * duree * pa + (3f * u2 - 2f * u3) * f(b) + (u3 - u2) * duree * pb;
            }
            corps.Libre = new CorpsConducteur.Posture
            {
                bassin = new Vector3(Courbe(c => c.bassin.x), Courbe(c => c.bassin.y), Courbe(c => c.bassin.z)),
                lacet = Courbe(c => c.lacet), dos = Courbe(c => c.dos), cote = Courbe(c => c.cote), courbe = Courbe(c => c.courbe), assise = Mathf.Clamp01(Courbe(c => c.assise)),
                sousLeToit = EnCours == Phase.Glisser,
            };
        }
        var l = corps.Libre ?? default;
        Vector3 d = regarde - (corps.Local(corps.Corps.Tete.position) + new Vector3(0f, 0.08f, 0f));
        Vector2 voulu = new Vector2(Mathf.Atan2(d.x, d.z), Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude)) * Mathf.Rad2Deg;
        voulu.x = l.lacet + Mathf.Clamp(Mathf.DeltaAngle(l.lacet, voulu.x), -68f, 68f);
        voulu.y = Mathf.Clamp(voulu.y, -42f, 25f);
        regard = Vector2.SmoothDamp(regard, voulu, ref elanRegard, D(0.10f), 900f, Mathf.Max(0.0001f, Time.deltaTime));
        corps.Regard = regard;
        // Le corps du jeu (caméra, zones de touche) suit le vrai corps
        if (EnCours is Phase.Entrer or Phase.Sortir or Phase.Refus)
            transform.SetPositionAndRotation(voiture.transform.TransformPoint(new Vector3(l.bassin.x, sol, l.bassin.z)), voiture.transform.rotation * Quaternion.Euler(0f, l.lacet, 0f));
    }

    private Vector3 Loin() => new Vector3(Assise(true).x, 1.0f, 8f);

    // Garde la posture assise du siège où il se trouve
    private void Tenir()
    {
        bool volant = conducteur;
        corps.Libre = new CorpsConducteur.Posture { bassin = Assise(volant), dos = Dossier(volant), assise = 1f };
    }

    // ------------------------------------------------------------------
    // Mains et pieds
    // ------------------------------------------------------------------

    private void Contact(int main, string cible, ContactVehicule c, float profondeur, float avance, float[] doigts, float duree, Vector3 detour, float ecart, Vector3 decalage = default)
    {
        if (!h.Trouver(c, out var p, out var n, out var d)) { Pendre(main, duree); return; }
        Transform v = voiture.transform;
        corps.Mains[main].Viser(cible, Prise.Sur(main, v.InverseTransformPoint(p) + decalage, -v.InverseTransformDirection(n), v.InverseTransformDirection(d), profondeur, corps.Corps.Doigts[main].LongueurPaume * avance, doigts), duree, detour, ecart);
    }

    // Tranche arrière de la portière, à hauteur de vitre
    private void Tranche(int main, float duree)
    {
        if (!porte.Existe) { Pendre(main, duree); return; }
        PointDePorte(new Vector3(-0.80f, 0.90f, -0.36f), new Vector3(0.25f, 0.15f, -1f), new Vector3(-0.9f, 0.42f, 0f), out Vector3 p, out Vector3 n, out Vector3 d);
        corps.Mains[main].Viser("tranche", Prise.Sur(main, p, -n, d, 0.02f, corps.Corps.Doigts[main].LongueurPaume * 0.8f, Doigts.Pommeau), duree, new Vector3(-0.6f * Sens, 0.5f, -0.5f), 0.05f);
    }

    // Poignée de tirage intérieure
    private void Tirage(float duree, string cible = "tirage")
    {
        if (!h.Trouver(porte.Tirage, out var p, out var n, out _)) { Pendre(Avant, duree); return; }
        // Portière fermée, les doigts pointent vers l'avant ; ouverte, il l'attrape par-dessus, dans le sens de son bras
        Vector3 bras = Vector3.ProjectOnPlane(p - corps.Corps.Bras[Avant].haut.position, n).normalized + voiture.transform.TransformDirection(0f, -0.35f, 0.25f);
        Transform v = voiture.transform;
        corps.Mains[Avant].Viser(cible, Prise.Sur(Avant, v.InverseTransformPoint(p), -v.InverseTransformDirection(n), v.InverseTransformDirection(bras), 0.020f, corps.Corps.Doigts[Avant].LongueurPaume * 0.86f, Doigts.Volant), duree, new Vector3(-0.3f * Sens, 0.2f, 0.1f), 0.05f);
    }

    // Un point du panneau, donné portière fermée côté gauche, là où il est maintenant
    private void PointDePorte(Vector3 ferme, Vector3 normale, Vector3 doigts, out Vector3 p, out Vector3 n, out Vector3 d)
    {
        var suit = cote < 0 ? PieceVehicule.PortiereGauche : PieceVehicule.PortiereDroite;
        Matrix4x4 m = voiture.transform.worldToLocalMatrix * h.Matrice(suit);
        p = m.MultiplyPoint3x4(V(ferme.x, ferme.y, ferme.z));
        n = m.MultiplyVector(V(normale.x, normale.y, normale.z)).normalized;
        d = m.MultiplyVector(V(doigts.x, doigts.y, doigts.z)).normalized;
    }

    private void SurLeVolant(int main, float cadran, float duree, object cible = null) =>
        corps.Mains[main].Viser(cible ?? MainsVolant.Cercle, mains.SurLeVolant(main, cadran + h.AngleVolant, mains.Serres(main, h)), duree, new Vector3(main == 0 ? -0.3f : 0.3f, 0.5f, -0.8f), 0.06f);

    private void Pendre(int main, float duree) => corps.Mains[main].Viser("bras le long du corps", corps.LeLongDuCorps(main), duree, new Vector3(-0.4f * Sens, 0f, -0.2f), 0.04f);

    private void Pied(int pied, string cible, Vector3 talon, Vector3 direction, float duree, float levee) => corps.Pieds[pied].Viser(cible, talon, direction, duree, levee);

    // Pied posé à sa place sous le corps pour cette pose clé
    private void PiedAuSol(int pied, Cle cle, float ecart, float duree, float levee, int numero)
    {
        Quaternion r = Quaternion.Euler(0f, cle.lacet, 0f);
        Vector3 talon = new Vector3(cle.bassin.x, sol, cle.bassin.z) + r * new Vector3(ecart * Sens, 0f, -0.075f);
        corps.Pieds[pied].Viser(numero, talon, Quaternion.Euler(0f, cle.lacet + Mathf.Sign(ecart) * Sens * 9f, 0f) * Vector3.forward, duree, levee);
    }
}
