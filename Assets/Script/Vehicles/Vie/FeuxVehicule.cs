using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les lampes d'un véhicule, joueur ou PNJ : phares, feux rouges, stop, recul, clignotants, tableau de bord. Une ampoule chauffe, refroidit, grille, hésite.
/// Les commandes viennent d'EquipementVoiture quand la voiture a un habitacle ; sinon le conducteur s'en occupe seul. Lit la conduite, ne la change jamais.
/// </summary>
[DefaultExecutionOrder(155)] // après ReponseCaisse : les faisceaux suivent la caisse qu'on voit
[RequireComponent(typeof(LectureConduite))]
[DisallowMultipleComponent]
public class FeuxVehicule : MonoBehaviour
{
    public static bool Actif { get; set; } = true;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Oublier() { Actif = true; duJoueur = null; }

    [SerializeField] private FicheFeux fiche;

    private enum Decor { Aucun, VitreRouge, Cadran, Aiguille, Ecran }

    private class Ampoule
    {
        public Feu feu;
        public Decor decor;
        public int cote;                    // -1 = gauche, 1 = droite, 0 = au milieu
        public int bout;                    // 1 = avant, -1 = arrière, 0 = répétiteur ou habitacle
        public string piece;                // pièce qui peut se détacher
        public Color couleur;
        public float niveau = -1f;
        public readonly List<(Renderer rendu, int matiere)> surfaces = new List<(Renderer, int)>();
        public readonly List<FicheFeux.Zone> zones = new List<FicheFeux.Zone>();
    }
    /// <summary>Une vitre du modèle, redessinée par-dessus là où une lampe est allumée.</summary>
    private class Vitre
    {
        public MeshFilter source, copie;
        public MeshRenderer rendu;
        public readonly MaterialPropertyBlock bloc = new MaterialPropertyBlock();
        public readonly List<(Ampoule a, FicheFeux.Zone z)> lampes = new List<(Ampoule, FicheFeux.Zone)>();
        public readonly Vector4[] centres = new Vector4[12], demis = new Vector4[12], teintes = new Vector4[12];
        public bool aEcrire = true;
    }

    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    private static MaterialPropertyBlock bloc;
    private static Material matiereVitre;
    private static FeuxVehicule duJoueur;

    private readonly List<Ampoule> ampoules = new List<Ampoule>();
    private readonly List<Vitre> vitres = new List<Vitre>();
    private readonly Light[] phares = new Light[2];
    private Light tableau;
    private LectureConduite c;
    private Habitacle h;
    private AffichageFluide fluide;
    private EquipementVoiture equipement;
    private VehicleDetachableParts pieces;
    private VehicleGlassDamage verres;
    private VehicleDamage degats;
    private ChocsVehicule chocs;
    private TrafficCar circulation;
    private bool pret, allumee, panneAvant, detresseAuto, nuitVue;
    private DefautVehicule defaut;
    private float phase, demarre = -9f, retardNuit, roule, hesiteDepuis = -9f, prochaineHesitation, pique;
    private int eclats;

    /// <summary>La dernière voiture que le joueur a conduite.</summary>
    public static FeuxVehicule DuJoueur => duJoueur;
    public bool AuVolant => c != null && c.Voiture.HasDriver;
    public bool Phares { get; private set; }
    public bool PleinsPhares { get; private set; }
    public bool Detresse { get; private set; }
    /// <summary>-1 = gauche, 0 = aucun, 1 = droite.</summary>
    public int Clignotant { get; private set; }
    /// <summary>Le phare qui a pris un coup : -1 gauche, 1 droite, 0 aucun.</summary>
    public int Hesite { get; set; }
    /// <summary>La seule ampoule grillée de cette voiture, s'il y en a une.</summary>
    public (Feu feu, int cote, bool avant)? Grillee { get; set; }
    /// <summary>Un clignotant grillé bat deux fois plus vite, de ce côté seulement.</summary>
    public bool ClignotantGrille(int cote) => Grillee is { feu: Feu.Clignotant } g && g.cote == cote;
    public FicheFeux Fiche => fiche;
    /// <summary>Lumière d'une lampe, de 0 à 1 environ (tests).</summary>
    public float Niveau(Feu feu, int cote, bool avant)
    {
        float n = 0f;
        foreach (var a in ampoules) if (a.decor == Decor.Aucun && a.feu == feu && a.cote == cote && a.bout == (avant ? 1 : -1)) n = Mathf.Max(n, a.niveau);
        return n;
    }
    /// <summary>Direction du faisceau d'un phare du joueur (tests).</summary>
    public Light Faisceau(int cote) => phares[cote < 0 ? 0 : 1];

    private void Awake()
    {
        c = GetComponent<LectureConduite>();
        TryGetComponent(out h);
        TryGetComponent(out pieces);
        TryGetComponent(out verres);
        bloc ??= new MaterialPropertyBlock();
        TrouverLesLampes();
    }

    private void Start()
    {
        TryGetComponent(out equipement);
        TryGetComponent(out fluide);
        TryGetComponent(out degats);
        TryGetComponent(out circulation);
        if (TryGetComponent(out chocs)) chocs.Touchee += SurChoc;
        if (degats != null) degats.Repaired += Reparer;
        if (equipement != null) equipement.Demarre += Demarrer;
        PlacerLesZones();
        // Une voiture de la circulation sur quarante a une ampoule grillée, toujours la même
        if (circulation != null && Grillee == null)
        {
            int n = IdentiteVehicule.De(this).Numero;
            if (Hasard.De("ampoule", n) < ReglagesVieVoiture.ParDefaut.partAmpouleGrillee) Griller(Hasard.Entier("quelle ampoule", 100, n));
        }
        pret = true;
    }

    private void OnDestroy()
    {
        if (chocs != null) chocs.Touchee -= SurChoc;
        if (degats != null) degats.Repaired -= Reparer;
        if (equipement != null) equipement.Demarre -= Demarrer;
    }
    private void OnDisable() { foreach (var l in phares) if (l != null) l.enabled = false; if (tableau != null) tableau.enabled = false; }

    private void Demarrer() => demarre = Time.time;
    private void Reparer() { Hesite = 0; if (detresseAuto) MettreLaDetresse(false); foreach (var a in ampoules) a.niveau = -1f; }

    private void Griller(int rang)
    {
        var choix = new List<(Feu, int, bool)>();
        foreach (var a in ampoules) if (a.decor == Decor.Aucun && a.bout != 0 && a.feu is Feu.Croisement or Feu.Position or Feu.Stop or Feu.Clignotant && !choix.Contains((a.feu, a.cote, a.bout > 0))) choix.Add((a.feu, a.cote, a.bout > 0));
        if (choix.Count > 0) Grillee = choix[rang % choix.Count];
    }

    // ------------------------------------------------------------------
    // Chocs et pannes
    // ------------------------------------------------------------------

    private void SurChoc(ChocsVehicule.Choc choc) => Encaisser(choc.force, choc.point);

    // Les modèles sans habitacle n'ont pas ChocsVehicule
    private void OnCollisionEnter(Collision k) { if (chocs == null && c.Corps != null && k.contactCount > 0) Encaisser(k.impulse.magnitude / c.Corps.mass, transform.InverseTransformPoint(k.GetContact(0).point)); }

    private void Encaisser(float force, Vector3 ou)
    {
        var r = ReglagesVieVoiture.ParDefaut;
        if (force > r.chocDuPhare && ou.z > 0f && Hesite == 0 && Hasard.De("phare secoué", IdentiteVehicule.De(this).Numero, Time.frameCount) < 0.5f) Hesite = ou.x < 0f ? -1 : 1;
        if (force > r.chocDeDetresse) MettreLaDetresse(true);
    }

    private void MettreLaDetresse(bool oui)
    {
        detresseAuto = oui;
        roule = 0f;
        if (equipement != null) equipement.Commander(equipement.PharesAllumes, equipement.Clignotant, oui);
        else (Detresse, Clignotant) = (oui, 0);
    }

    // ------------------------------------------------------------------
    // Commandes
    // ------------------------------------------------------------------

    private void Commandes(float dt, ReglagesVieVoiture r)
    {
        bool ia = c.Voiture.AIControlled && !c.Voiture.HasDriver;
        bool panne = c.Voiture.EngineBroken || degats != null && degats.IsBroken;
        if (panne && !panneAvant) MettreLaDetresse(true);
        panneAvant = panne;
        // Il repart : il coupe la détresse. Le joueur, lui, a son bouton
        if (detresseAuto && !panne && (ia || equipement == null))
        {
            roule = c.VitesseKmh > 20f ? roule + dt : 0f;
            if (roule > 4f) MettreLaDetresse(false);
        }

        // Chacun allume ses phares à son heure
        bool sombre = JourEtNuit.FaitNuit || Meteo.Actif && Meteo.Etat.lumiere < 0.6f; // un gros orage aussi
        if (sombre != nuitVue && (retardNuit -= dt) <= 0f) { nuitVue = sombre; retardNuit = Random.Range(0f, 25f); }
        int vire = ia && circulation != null ? circulation.CoteDuVirage(r.clignoteAvant) : 0;
        if (equipement != null)
        {
            if (ia && (equipement.PharesAllumes != nuitVue || equipement.Clignotant != vire)) equipement.Commander(nuitVue, vire, equipement.Detresse);
            (Phares, PleinsPhares, Detresse, Clignotant) = (equipement.PharesAllumes, equipement.PleinsPhares, equipement.Detresse, equipement.Clignotant);
            allumee = equipement.LampesOranges;
            return;
        }
        (Phares, PleinsPhares) = (nuitVue, false);
        if (Clignotant != vire && !Detresse) (Clignotant, phase) = (vire, 0f);
        bool marche = Detresse || Clignotant != 0 && c.MoteurAllume;
        phase = marche ? phase + dt : 0f;
        float tic = 30f / r.battements * (Clignotant != 0 && !Detresse && ClignotantGrille(Clignotant) ? 0.5f : 1f) / (defaut != null || TryGetComponent(out defaut) ? defaut.RythmeDesClignotants : 1f);
        allumee = marche && Mathf.Repeat(phase, tic * 2f) < tic;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (!pret) return;
        var r = ReglagesVieVoiture.ParDefaut;
        if (dt > 0f)
        {
            Commandes(dt, r);
            Allumer(dt, r);
            pique = Mathf.Lerp(pique, Mathf.Clamp(-c.AccelerationAvant / 9.81f, -0.6f, 1f) * r.piqueAuFreinage, 1f - Mathf.Exp(-dt / 0.12f));
        }
        Montrer(r);
    }

    private void Allumer(float dt, ReglagesVieVoiture r)
    {
        bool brule = degats != null && degats.Fire != null && degats.Fire.HasCaughtFire && degats.Fire.Spread > 0.3f;
        bool signale = equipement != null && equipement.Signale, coup = equipement != null && equipement.Coup;
        bool contact = !brule && (equipement != null ? equipement.Contact : c.MoteurAllume);
        bool feux = Phares && contact || coup, ia = c.Voiture.AIControlled && !c.Voiture.HasDriver;
        // Arrêté dans la circulation, il garde le pied sur le frein
        bool stop = !brule && c.Conduite && (c.Frein > 0.05f || ia && Mathf.Abs(c.Vitesse) < 0.6f && c.Accelerateur < 0.02f);
        bool recul = contact && c.MoteurAllume && c.Rapport < 0;
        // Le démarreur prend presque tout le courant
        float courant = Time.time - demarre < r.dureeDeLaBaisse ? 1f - r.baisseAuDemarrage : 1f;
        float hesite = Hesiter(dt);
        foreach (var a in ampoules)
        {
            float voulu = !Actif ? 0f : a.decor switch
            {
                Decor.VitreRouge => stop ? 1.8f : feux ? 0.55f : 0f,
                // Le tableau de bord s'éclaire avec les phares ; de jour, une lueur
                Decor.Cadran => !contact ? 0f : feux ? 1f : 0.35f,
                Decor.Aiguille => !contact ? 0f : feux ? 1f : 0.7f,
                Decor.Ecran => contact ? (feux ? 1f : 0.8f) : 0f,
                _ => a.feu switch
                {
                    Feu.Croisement => feux ? 1f : 0f,
                    Feu.Position => feux ? 1f : 0f,
                    Feu.Stop => stop ? 1f : 0f,
                    Feu.Recul => recul ? 1f : 0f,
                    Feu.Clignotant => !brule && allumee && (Detresse || signale || Clignotant == a.cote) ? 1f : 0f,
                    _ => 0f,
                },
            } * courant;
            if (voulu > 0f && a.decor <= Decor.VitreRouge)
            {
                if (Mort(a)) voulu = 0f;
                else if (a.decor == Decor.Aucun && Grillee is { } g && g.feu == a.feu && g.cote == a.cote && g.avant == a.bout > 0 && a.bout != 0) voulu = 0f;
                else if (a.feu == Feu.Croisement && a.decor == Decor.Aucun && a.cote == Hesite) voulu *= hesite;
                // Un phare à peine plus faible que l'autre
                if (a.feu == Feu.Croisement && a.cote < 0 && (defaut != null || TryGetComponent(out defaut))) voulu *= defaut.PhareGauche;
            }
            // Une ampoule chauffe vite et refroidit plus lentement
            float n = a.niveau < 0f ? voulu : Mathf.MoveTowards(a.niveau, voulu, dt / (voulu > a.niveau ? r.tempsDAmpoule.x : r.tempsDAmpoule.y) * Mathf.Max(1f, voulu, a.niveau));
            if (n == a.niveau) continue;
            a.niveau = n;
            foreach (var (rendu, matiere) in a.surfaces)
            {
                if (rendu == null) continue;
                rendu.GetPropertyBlock(bloc, matiere);
                bloc.SetColor(Emission, a.couleur * n);
                rendu.SetPropertyBlock(bloc, matiere);
            }
            foreach (var v in vitres) v.aEcrire = true;
        }
    }

    // Fil arraché, ou phare cassé : plus de lumière
    private bool Mort(Ampoule a) => a.piece != null && (pieces != null && pieces.GetState(a.piece) == VehiclePartState.Detached || verres != null && verres.GetState("Glass_" + a.piece) == VehicleGlassState.Broken);

    // Deux ou trois éclats sur une bosse, puis il se reprend. Jamais plus de trois par seconde, pour les personnes sensibles
    private float Hesiter(float dt)
    {
        if (Hesite == 0) return 1f;
        const float periode = 0.38f;
        float t = Time.time - hesiteDepuis;
        if (t < eclats * periode) return Mathf.Repeat(t, periode) < 0.15f ? 0.12f : 1f;
        if (Time.time > prochaineHesitation && Mathf.Abs(c.Acceleration.y) > ReglagesVieVoiture.ParDefaut.bosse && Mathf.Abs(c.Vitesse) > 1f)
            (hesiteDepuis, eclats, prochaineHesitation) = (Time.time, Random.Range(2, 4), Time.time + Random.Range(3f, 9f));
        return 1f;
    }

    // ------------------------------------------------------------------
    // Ce qu'on voit
    // ------------------------------------------------------------------

    private void Montrer(ReglagesVieVoiture r)
    {
        if (c.Voiture.HasDriver) duJoueur = this;
        bool joueur = duJoueur == this;
        var cam = OeilDuJoueur.Camera;
        float loin = cam != null ? Vector3.Distance(cam.transform.position, transform.position) : 0f;
        bool visible = loin < r.porteeDesHalos.y;
        Matrix4x4 monde = h != null ? h.VersLeMonde : transform.localToWorldMatrix;
        Quaternion caisse = monde.rotation;
        float nuit = HalosFeux.Nuit, avantFort = 0f, arriereRouge = 0f, recul = 0f, orangeAvant = 0f, orangeArriere = 0f;
        Vector3 avant = Vector3.zero, arriere = Vector3.zero, reculOu = Vector3.zero, oAvant = Vector3.zero, oArriere = Vector3.zero;
        for (int i = 0; i < 2 && joueur; i++) Faisceau(i, monde, caisse, r);
        if (!joueur) foreach (var l in phares) if (l != null) l.enabled = false;
        // Halos et lumières partagées ne sont pas attachés à la voiture : ils se posent là où elle sera dessinée
        Matrix4x4 vue = monde;
        if (fluide != null) { vue = fluide.Decalage * monde; caisse = vue.rotation; }

        foreach (var a in ampoules)
        {
            if (a.decor != Decor.Aucun || a.niveau <= 0.003f || !visible) continue;
            foreach (var z in a.zones)
            {
                Vector3 p = vue.MultiplyPoint3x4(z.centre), vers = caisse * (z.avant ? Vector3.forward : Vector3.back);
                bool phare = a.feu == Feu.Croisement;
                var (teinte, rayon) = a.feu switch
                {
                    Feu.Croisement => (new Color(1f, 0.93f, 0.80f) * (PleinsPhares ? 7f : 4.5f), r.halos.x),
                    Feu.Stop => (new Color(1f, 0.04f, 0.025f) * 3f, r.halos.y),
                    Feu.Clignotant => (new Color(1f, 0.30f, 0.01f) * 1.7f, r.halos.y),
                    Feu.Recul => (new Color(1f, 0.97f, 0.9f) * 0.9f, r.halos.z),
                    _ => (new Color(1f, 0.05f, 0.03f) * 1.1f, r.halos.z),
                };
                // La nuit, la pupille s'ouvre : le halo grandit
                HalosFeux.Ajouter(p, phare ? Quaternion.AngleAxis(Plongee(r), caisse * Vector3.right) * vers : vers, teinte * (a.niveau * Mathf.Lerp(0.8f, 1f, nuit)), rayon * Mathf.Lerp(0.6f, 1f, nuit), phare ? 1f : 0f, c.Corps.linearVelocity);
                switch (a.feu)
                {
                    case Feu.Croisement: avantFort += a.niveau * 0.5f; avant += p * 0.5f; break;
                    case Feu.Position: arriereRouge += a.niveau * 0.5f * 0.25f; arriere += p * 0.25f; break;
                    case Feu.Stop: arriereRouge += a.niveau * 0.5f; arriere += p * 0.25f; break;
                    case Feu.Recul: recul += a.niveau * 0.5f; reculOu = p; break;
                    case Feu.Clignotant when z.avant: orangeAvant += a.niveau; oAvant = p; break;
                    case Feu.Clignotant: orangeArriere += a.niveau; oArriere = p; break;
                }
            }
        }
        if (visible) Demander(joueur, nuit, loin, vue, caisse, avantFort, arriereRouge, recul, orangeAvant, orangeArriere, oAvant, oArriere, r);
        foreach (var v in vitres) if (visible && v.aEcrire) Ecrire(v);
        Tableau(monde, loin, r);
    }

    // La conduite penche à peine la caisse : le reste d'une vraie plongée est ajouté au faisceau seulement
    private float Plongee(ReglagesVieVoiture r) => (PleinsPhares ? r.plongee.y : r.plongee.x) + pique;

    private void Demander(bool joueur, float nuit, float loin, Matrix4x4 monde, Quaternion caisse, float devant, float rouge, float recul, float oDevant, float oDerriere, Vector3 ouDevant, Vector3 ouDerriere, ReglagesVieVoiture r)
    {
        // De jour, ces petites lumières ne changeraient rien à l'image
        if (nuit < 0.05f && !ResonanceRue.Couvert) return;
        long cle = (long)GetEntityId().GetHashCode() * 8;
        float pres = 1f / (6f + loin);
        void Veut(int n, Vector3 ou, Quaternion sens, Color teinte, float force, float portee, float angle, float interet, Texture forme = null, bool ombre = false) =>
            HalosFeux.Demander(new HalosFeux.Demande { cle = cle + n, place = ou, sens = sens, couleur = teinte, force = force, portee = portee, angle = angle, interet = interet * pres, forme = forme, ombre = ombre });
        Bounds b = boite;
        // De pleins phares dans l'œil
        if (PleinsPhares && Phares && devant > 0f && loin < 80f && OeilDuJoueur.Camera != null)
        {
            Vector3 phare = monde.MultiplyPoint3x4(new Vector3(b.center.x, HauteurPhares, b.max.z + 0.05f)), versLui = (OeilDuJoueur.Camera.transform.position - phare).normalized;
            float face = Mathf.InverseLerp(0.9f, 0.995f, Vector3.Dot(caisse * Vector3.forward, versLui));
            if (face > 0f) RefletsDObjectif.Phare(phare, face * nuit);
        }
        if (!joueur && devant > 0f)
            Veut(1, monde.MultiplyPoint3x4(new Vector3(b.center.x, HauteurPhares, b.max.z + 0.05f)), caisse * Quaternion.Euler(Plongee(r), 0f, 0f), new Color(1f, 0.94f, 0.83f), r.puissanceDesPhares.x * 1.5f * devant, r.porteeDesPhares.x, r.ouvertureDesPhares, (Annonce(loin, monde, caisse) ? 60f : 6f) * devant, r.faisceaux[0], annonce);
        Vector3 derriere = monde.MultiplyPoint3x4(new Vector3(b.center.x, HauteurFeux - 0.12f, b.min.z - 0.1f));
        if (recul > 0f) Veut(2, derriere, caisse * Quaternion.Euler(28f, 180f, 0f), new Color(1f, 0.97f, 0.9f), 9f * recul, 7f, 120f, 5f * recul);
        else if (rouge > 0f) Veut(3, derriere, caisse * Quaternion.Euler(24f, 180f, 0f), new Color(1f, 0.07f, 0.04f), 1.5f * rouge, 5f, 150f, 2f * rouge + 0.4f);
        if (oDevant > 0f) Veut(4, ouDevant + caisse * Vector3.forward * 0.16f, Quaternion.identity, new Color(1f, 0.45f, 0.05f), 0.4f * Mathf.Min(1f, oDevant), 2.4f, 0f, 1.2f);
        if (oDerriere > 0f) Veut(5, ouDerriere - caisse * Vector3.forward * 0.16f, Quaternion.identity, new Color(1f, 0.45f, 0.05f), 0.4f * Mathf.Min(1f, oDerriere), 2.4f, 0f, 1.2f);
    }

    // Ses phares touchent un mur que la caméra voit : on verra la lumière avant la voiture (docs/LUMIERE.md, partie 6)
    private bool annonce; private float prochaineAnnonce;
    private bool Annonce(float loin, Matrix4x4 monde, Quaternion caisse)
    {
        if (Time.time < prochaineAnnonce) return annonce;
        prochaineAnnonce = Time.time + 0.2f + Mathf.Abs(GetEntityId().GetHashCode() % 7) * 0.01f;
        annonce = false;
        var cam = OeilDuJoueur.Camera;
        if (loin > 60f || cam == null) return false;
        Vector3 de = monde.MultiplyPoint3x4(new Vector3(boite.center.x, HauteurPhares, boite.max.z + 0.3f)), oeil = cam.transform.position;
        if (!Physics.Raycast(de, caisse * Vector3.forward, out var mur, 40f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(mur.normal.y) > 0.5f) return false;
        Vector3 vu = cam.WorldToViewportPoint(mur.point), ici = mur.point + mur.normal * 0.1f;
        if (vu.z <= 0f || vu.x < -0.05f || vu.x > 1.05f || vu.y < -0.05f || vu.y > 1.05f) return false;
        return annonce = !Physics.Linecast(ici, oeil + (ici - oeil).normalized * 4f, ~0, QueryTriggerInteraction.Ignore);
    }

    // Les deux phares du joueur : de vrais faisceaux, attachés à la caisse qu'on voit. Un seul porte des ombres
    private void Faisceau(int i, Matrix4x4 monde, Quaternion caisse, ReglagesVieVoiture r)
    {
        float n = Niveau(Feu.Croisement, i * 2 - 1, true);
        ref var l = ref phares[i];
        if (l == null)
        {
            if (n <= 0f) return;
            l = GestionnaireLampes.Prioritaire("Faisceau", transform);
            (l.type, l.color, l.shadows, l.shadowNearPlane) = (LightType.Spot, new Color(1f, 0.94f, 0.83f), i == 0 ? LightShadows.Hard : LightShadows.None, 0.3f);
        }
        l.enabled = n > 0.001f;
        if (!l.enabled) return;
        Vector3 ou = Vector3.zero;
        foreach (var a in ampoules) if (a.decor == Decor.Aucun && a.feu == Feu.Croisement && a.cote == i * 2 - 1) foreach (var z in a.zones) ou = z.centre;
        l.transform.SetPositionAndRotation(monde.MultiplyPoint3x4(ou + Vector3.forward * 0.12f), caisse * Quaternion.Euler(Plongee(r), 0f, 0f));
        (l.innerSpotAngle, l.spotAngle, l.range, l.cookie) = (r.ouvertureDesPhares * 0.95f, r.ouvertureDesPhares, PleinsPhares ? r.porteeDesPhares.y : r.porteeDesPhares.x, r.faisceaux[PleinsPhares ? 1 : 0]);
        l.intensity = n * (PleinsPhares ? r.puissanceDesPhares.y : r.puissanceDesPhares.x);
        if (HalosFeux.Nuit > 0.05f) ConesDeLumiere.Ajouter(l.transform.position, l.transform.rotation, 7f, 0.09f, 1.5f, l.color, 0.05f * n * HalosFeux.Nuit * ConesDeLumiere.Air, 3f);
    }

    // Le tableau de bord éclaire faiblement les mains et le menton du conducteur
    private void Tableau(Matrix4x4 monde, float loin, ReglagesVieVoiture r)
    {
        if (h == null || h.Fiche == null) return;
        float n = 0f;
        foreach (var a in ampoules) if (a.decor == Decor.Cadran) n = Mathf.Max(n, a.niveau);
        bool oui = Actif && Phares && n > 0.4f && loin < 9f && (HalosFeux.Nuit > 0.05f || ResonanceRue.Couvert);
        if (tableau == null)
        {
            if (!oui) return;
            tableau = new GameObject("Lueur du tableau de bord").AddComponent<Light>();
            tableau.transform.SetParent(transform, false);
            (tableau.type, tableau.color, tableau.range, tableau.shadows) = (LightType.Point, new Color(1f, 0.86f, 0.66f), 0.95f, LightShadows.None);
        }
        tableau.enabled = oui;
        if (!oui) return;
        tableau.transform.position = monde.MultiplyPoint3x4(h.Fiche.placeDesVoyants + new Vector3(0f, 0.04f, -0.17f));
        tableau.intensity = r.lueurDuTableau * n;
    }

    private void Ecrire(Vitre v)
    {
        v.aEcrire = false;
        if (v.source == null) return;
        float total = 0f;
        for (int i = 0; i < v.lampes.Count; i++)
        {
            var (a, _) = v.lampes[i];
            total += v.lampes[i].a.niveau;
            v.teintes[i] = a.couleur * Mathf.Max(0f, a.niveau);
        }
        bool oui = total > 0.003f;
        if (v.rendu == null)
        {
            if (!oui) return;
            var o = new GameObject("Lampes allumées") { layer = v.source.gameObject.layer };
            o.transform.SetParent(v.source.transform, false);
            v.copie = o.AddComponent<MeshFilter>();
            v.rendu = o.AddComponent<MeshRenderer>();
            v.rendu.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (matiereVitre == null) matiereVitre = new Material(Resources.Load<Shader>("Vitesse/LampeAllumee"));
            v.rendu.sharedMaterial = matiereVitre;
            var m = v.source.GetComponent<Renderer>().sharedMaterial;
            Texture t = m == null ? null : m.HasTexture("baseColorTexture") ? m.GetTexture("baseColorTexture") : m.HasTexture("_BaseMap") ? m.GetTexture("_BaseMap") : null;
            if (t != null) v.bloc.SetTexture("_Verre", t);
            v.bloc.SetMatrix("_VersVoiture", versVoiture[v.source]);
            v.bloc.SetFloat("_Nombre", v.lampes.Count);
            v.bloc.SetVectorArray("_Centre", v.centres);
            v.bloc.SetVectorArray("_Demi", v.demis);
        }
        v.rendu.enabled = oui;
        if (!oui) return;
        if (v.copie.sharedMesh != v.source.sharedMesh) v.copie.sharedMesh = v.source.sharedMesh; // tôle froissée : la lampe suit
        v.bloc.SetVectorArray("_Teinte", v.teintes);
        v.rendu.SetPropertyBlock(v.bloc);
    }

    // ------------------------------------------------------------------
    // Trouver les lampes du modèle
    // ------------------------------------------------------------------

    private readonly Dictionary<MeshFilter, Matrix4x4> versVoiture = new Dictionary<MeshFilter, Matrix4x4>();
    private Bounds boite;
    private float HauteurPhares => hauteurs.x > 0f ? hauteurs.x : 0.62f;
    private float HauteurFeux => hauteurs.y > 0f ? hauteurs.y : 0.75f;
    private Vector2 hauteurs;

    private Ampoule Lampe(Feu feu, Decor decor, int cote, int bout, string piece)
    {
        var a = ampoules.Find(x => x.feu == feu && x.decor == decor && x.cote == cote && x.bout == bout && x.piece == piece);
        if (a != null) return a;
        ampoules.Add(a = new Ampoule
        {
            feu = feu, decor = decor, cote = cote, bout = bout, piece = piece,
            couleur = decor switch
            {
                Decor.VitreRouge => new Color(0.55f, 0.018f, 0.014f), Decor.Aiguille => new Color(1f, 0.08f, 0.02f), Decor.Cadran => new Color(0.75f, 0.75f, 0.70f), Decor.Ecran => Color.white,
                _ => feu switch
                {
                    Feu.Croisement => new Color(1f, 0.93f, 0.80f) * 9f, Feu.Brouillard => new Color(1f, 0.93f, 0.80f) * 5f,
                    Feu.Position => new Color(1f, 0.06f, 0.03f) * 3f, Feu.Stop => new Color(1f, 0.08f, 0.04f) * 9f,
                    Feu.Recul => new Color(1f, 0.97f, 0.92f) * 2.6f, _ => new Color(1f, 0.42f, 0.04f) * 9f,
                },
            },
        });
        return a;
    }

    private void TrouverLesLampes()
    {
        foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
        {
            if (fiche != null && r.TryGetComponent(out MeshFilter f) && fiche.zones.Exists(z => z.vitre == r.name)) versVoiture[f] = transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null) continue;
                string n = m[i].name;
                Decor decor = n.Contains("LensRed") ? Decor.VitreRouge : n.Contains("GaugesRed") ? Decor.Aiguille : n.Contains("Light_Gauges") ? Decor.Cadran : n.EndsWith("_Panel") ? Decor.Ecran : Decor.Aucun;
                Feu? feu = decor == Decor.VitreRouge ? Feu.Position : decor != Decor.Aucun ? Feu.Croisement : n.Contains("Light_Head") ? Feu.Croisement : n.Contains("Light_Fog") ? Feu.Brouillard : n.Contains("Light_Tail") ? Feu.Position
                    : n.Contains("Light_Brake") ? Feu.Stop : n.Contains("Light_Indicator") ? Feu.Clignotant : (Feu?)null;
                if (feu == null) continue;
                Transform piece = r.transform;
                while (piece.parent != null && piece.parent != transform) piece = piece.parent;
                string nom = piece.name.Replace("Glass_", "");
                int cote = feu == Feu.Clignotant ? (n.EndsWith("_L") ? -1 : 1) : decor > Decor.VitreRouge ? 0 : piece.name.EndsWith("_L") ? -1 : piece.name.EndsWith("_R") ? 1 : 0;
                int bout = decor > Decor.VitreRouge ? 0 : nom.StartsWith("Head") || nom.StartsWith("Fog") ? 1 : nom.StartsWith("Tail") ? -1 : 0;
                Lampe(feu.Value, decor, cote, bout, nom).surfaces.Add((r, i));
            }
        }
    }

    private void PlacerLesZones()
    {
        boite = new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.6f, 1.2f, 4.2f));
        if (TryGetComponent(out BoxCollider b)) boite = new Bounds(b.center, b.size);
        if (fiche == null) return;
        foreach (var z in fiche.zones)
        {
            int bout = z.avant ? 1 : -1;
            // La lampe du modèle, ou une nouvelle, dessinée sur la vitre
            var a = ampoules.Find(x => x.decor == Decor.Aucun && x.feu == z.feu && x.cote == z.cote && x.bout == bout) ?? Lampe(z.feu, Decor.Aucun, z.cote, bout, PieceDe(z));
            a.zones.Add(z);
            if (z.feu == Feu.Croisement) hauteurs.x = z.centre.y;
            if (z.feu == Feu.Stop) hauteurs.y = z.centre.y;
            if (string.IsNullOrEmpty(z.vitre)) continue;
            foreach (var f in versVoiture.Keys)
            {
                if (f.name != z.vitre) continue;
                var v = vitres.Find(x => x.source == f);
                if (v == null) vitres.Add(v = new Vitre { source = f });
                if (v.lampes.Count == 12) continue;
                v.centres[v.lampes.Count] = z.centre;
                v.demis[v.lampes.Count] = z.demi;
                v.lampes.Add((a, z));
            }
        }
    }

    // Sur un modèle à pièces détachables : le bloc de feux de ce côté
    private string PieceDe(FicheFeux.Zone z) => pieces == null ? null : (z.avant ? "Headlight" : "Taillight") + (z.cote < 0 ? "_L" : "_R");
}
