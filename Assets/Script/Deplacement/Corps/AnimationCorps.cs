using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Donne au corps la pose qui correspond à ce que fait MoteurDeplacement, avec les animations du catalogue.
///  - les allures sont mélangées selon la vitesse, toutes sur la même foulée (le pied gauche se pose en même temps partout) ;
///  - les départs et les arrêts avancent avec la distance parcourue : les pieds ne glissent pas ;
///  - un geste (sauter, grimper...) remplace tout le reste avec Jouer ;
///  - d'une pose à l'autre, le corps garde son élan : jamais de saut visible.
/// N'écrit jamais la position du personnage. L'IK passe après.
/// </summary>
[DefaultExecutionOrder(40)] // en LateUpdate : après l'Animator, avant l'IK
[RequireComponent(typeof(MoteurDeplacement), typeof(Squelette))]
[DisallowMultipleComponent]
public class AnimationCorps : MonoBehaviour
{
    [Tooltip("Vide = Assets/Resources/Reglages/CatalogueAnimations.")]
    [SerializeField] private CatalogueAnimations catalogue;

    private class Piste
    {
        public Geste geste;
        public CatalogueAnimations.Mouvement mouvement;
        public AnimationClipPlayable lecture;
        public int entree;
        public float poids, voulu;
        public float part; // avance régulière du fondu ; poids en est la version douce au début et à la fin
        public float temps;
    }

    public CatalogueAnimations Catalogue => catalogue != null ? catalogue : CatalogueAnimations.ParDefaut;

    // --- État lu par l'IK ---
    /// <summary>Avancement de la foulée, de 0 à 1 (0 = le pied gauche se pose).</summary>
    public float Phase { get; private set; }
    /// <summary>Vitesse de lecture des pas (1 = celle de l'animation).</summary>
    public float Rythme { get; private set; } = 1f;
    /// <summary>Longueur des pas (1 = celle de l'animation).</summary>
    public float Foulee { get; private set; } = 1f;
    /// <summary>Durée d'une foulée de l'animation (deux pas), en secondes.</summary>
    public float DureeFoulee { get; private set; } = 1f;
    /// <summary>Vitesse d'origine du mélange d'animations en cours, en m/s.</summary>
    public float VitesseDesClips { get; private set; }
    /// <summary>Part des allures dans la pose (0 pendant un geste ou à l'arrêt).</summary>
    public float PartEnMarche { get; private set; }
    /// <summary>Longueur de marche à respecter (escalier), en mètres. 0 = aucune.</summary>
    public float LongueurDePasImposee { get; set; }
    /// <summary>Rotation du bassin par rapport au corps pour marcher de biais, en degrés.</summary>
    public float AngleDesJambes { get; private set; }

    /// <summary>Geste en cours, ou null (allures).</summary>
    public Geste? GesteEnCours => geste?.geste;
    public float TempsDuGeste { get => geste != null ? geste.temps : 0f; set { if (geste != null) geste.temps = value; } }
    public float DureeDuGeste => geste != null ? geste.mouvement.mesures.duree : 0f;
    public MesuresClip MesuresDuGeste => geste?.mouvement.mesures;
    /// <summary>0 = le script qui a lancé le geste avance lui-même le temps.</summary>
    public float VitesseDuGeste { get; set; } = 1f;
    /// <summary>Départ ou arrêt en cours (ils se superposent aux allures).</summary>
    public Geste? Transition => transition?.geste;

    /// <summary>Jambe malade : 0 gauche, 1 droite, -1 aucune. Ce pied reste moins longtemps au sol (voir Boite).</summary>
    public int JambeMalade { get; set; } = -1;
    /// <summary>Force de la boiterie, de 0 à 1. À 1, le pied malade porte 35 % du cycle au lieu de 50.</summary>
    public float Boite { get; set; }
    /// <summary>Le pas du moment est plus rapide (jambe malade) ou plus lent (bonne jambe) que la moyenne. 1 = pas de boiterie.</summary>
    public float FacteurDuPas { get; private set; } = 1f;
    private const float PartMalade = 0.35f;

    private float BoiterEnMarchant(float enMarche)
    {
        if (JambeMalade < 0 || Boite <= 0f || enMarche <= 0f) return 1f;
        // Phase 0 : le pied gauche se pose. Chaque pied porte seul la moitié du cycle qui suit sa pose
        float x = Mathf.Repeat(Phase - (JambeMalade == 0 ? 0f : 0.5f), 1f);
        float malade = Mathf.Clamp01(Mathf.InverseLerp(-0.04f, 0.04f, x)) * Mathf.InverseLerp(0.54f, 0.46f, x) + Mathf.InverseLerp(0.96f, 1.04f, x);
        return Mathf.Lerp(1f, Mathf.Lerp(0.5f / (1f - PartMalade), 0.5f / PartMalade, Mathf.SmoothStep(0f, 1f, malade)), Boite * enMarche);
    }

    /// <summary>Le geste est arrivé à la fin de son animation.</summary>
    public event Action<Geste> GesteFini;
    /// <summary>Un pied vient de se poser : 0 = gauche, 1 = droit.</summary>
    public event Action<int> PiedPose;

    private MoteurDeplacement moteur;
    private Squelette corps;
    private PlayableGraph graphe;
    private AnimationMixerPlayable melangeur;
    private readonly Dictionary<Geste, Piste> pistes = new Dictionary<Geste, Piste>();
    private readonly List<Piste> liste = new List<Piste>();
    private Piste geste, transition;
    private bool transitionDepart;
    private float distanceTransition, distanceArret, tempsArret;
    private Geste attente = Geste.Attente;
    private Geste direction = Geste.ViseeAvant;
    private readonly bool[] pose = { true, true };
    private Allure allureAvant;
    private float angleLisse, vitesseAngle, vitesseAvant;
    private bool court;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        corps = GetComponent<Squelette>();
    }

    private void OnEnable()
    {
        if (!corps.Valide || Catalogue == null) { enabled = false; return; }
        var animator = corps.Animator;
        animator.runtimeAnimatorController = null; // le catalogue remplace l'Animator Controller
        animator.applyRootMotion = false;
        graphe = PlayableGraph.Create("AnimationCorps " + name);
        graphe.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        melangeur = AnimationMixerPlayable.Create(graphe, 0);
        AnimationPlayableOutput.Create(graphe, "Corps", animator).SetSourcePlayable(melangeur);
        var debout = Prendre(Geste.Attente);
        debout.part = debout.poids = 1f;
        Appliquer();
        graphe.Play();
        Catalogue.Modifie += Rebrancher;
        PreparerInertie();
    }

    private void OnDisable()
    {
        if (Catalogue != null) Catalogue.Modifie -= Rebrancher;
        if (graphe.IsValid()) graphe.Destroy();
        pistes.Clear();
        liste.Clear();
        geste = transition = null;
    }

    // Le catalogue a changé pendant le jeu : la nouvelle animation prend la place de l'ancienne
    private void Rebrancher(Geste g)
    {
        if (!pistes.TryGetValue(g, out var p)) return;
        var m = Catalogue.De(g);
        if (m == null) return;
        Melanger(0.25f);
        melangeur.DisconnectInput(p.entree);
        p.lecture.Destroy();
        p.mouvement = m;
        p.lecture = Lecture(m.clip);
        graphe.Connect(p.lecture, 0, melangeur, p.entree);
    }

    private AnimationClipPlayable Lecture(AnimationClip clip)
    {
        var l = AnimationClipPlayable.Create(graphe, clip);
        l.SetApplyFootIK(false);
        l.SetApplyPlayableIK(false);
        l.SetSpeed(0d); // c'est ce script qui avance le temps
        return l;
    }

    private Piste Prendre(Geste g)
    {
        if (pistes.TryGetValue(g, out var p)) return p;
        var m = Catalogue.De(g);
        if (m == null) return null;
        p = new Piste { geste = g, mouvement = m, lecture = Lecture(m.clip), entree = melangeur.GetInputCount() };
        melangeur.SetInputCount(p.entree + 1);
        graphe.Connect(p.lecture, 0, melangeur, p.entree);
        pistes[g] = p;
        liste.Add(p);
        return p;
    }

    // ------------------------------------------------------------------
    // Gestes
    // ------------------------------------------------------------------

    /// <summary>Joue un geste de tout le corps. melange : durée du raccord avec la pose actuelle. Faux si le geste n'a pas d'animation.</summary>
    public bool Jouer(Geste g, float melange = 0.15f, float vitesse = 1f, float debut = 0f)
    {
        if (!isActiveAndEnabled) return false;
        var p = Prendre(g);
        if (p == null) return false;
        Melanger(melange);
        geste = p;
        transition = null;
        p.temps = debut;
        VitesseDuGeste = vitesse;
        return true;
    }

    /// <summary>Fin du geste : retour aux allures.</summary>
    public void FinirLeGeste(float melange = 0.2f)
    {
        if (geste == null) return;
        Melanger(melange);
        geste = null;
        allureAvant = moteur.Allure;
    }

    /// <summary>La foulée reprend à ce moment (à la sortie d'une roulade, par exemple).</summary>
    public void CalerLaPhase(float phase) => Phase = Mathf.Repeat(phase, 1f);

    /// <summary>Réception en mouvement : les jambes plient puis se redressent, le buste part en avant.</summary>
    public void Amortir(float profondeur, float duree) => (amortiProfondeur, amortiDuree, amortiTemps) = (profondeur, Mathf.Max(0.1f, duree), 0f);
    private float amortiProfondeur, amortiDuree = 1f, amortiTemps = 99f;
    /// <summary>Descente du bassin en ce moment, en mètres (ajoutée par PiedsIK, les pieds restent au sol).</summary>
    public float Amorti
    {
        get
        {
            float t = amortiTemps / amortiDuree;
            if (t >= 1f) return 0f;
            return amortiProfondeur * (t < 0.32f ? Mathf.Sin(t / 0.32f * Mathf.PI * 0.5f) : Mathf.SmoothStep(1f, 0f, (t - 0.32f) / 0.68f));
        }
    }

    /// <summary>Le corps entier prend l'inclinaison du sol (roulade, corps couché). À redemander à chaque image.</summary>
    public void InclinerAvecLeSol(float poids) => inclinaisonVoulue = poids;
    private float inclinaisonVoulue;
    private Quaternion inclinaisonDuSol = Quaternion.identity;

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        float dt = Time.deltaTime;
        amortiTemps += dt;
        if (!corps.Animator.enabled || dt <= 0f) return;
        foreach (var p in liste) p.voulu = 0f;
        AngleDesJambes = 0f;
        SuivreLAttente(); // avant d'appliquer les poids : le raccord compare la vraie nouvelle pose

        if (geste != null)
        {
            float fin = geste.mouvement.mesures.duree;
            bool avant = geste.temps < fin;
            geste.temps += dt * VitesseDuGeste;
            if (geste.mouvement.mesures.boucle) geste.temps = Mathf.Repeat(geste.temps, fin);
            foreach (var p in liste) p.part = p.poids = p == geste ? 1f : 0f;
            PartEnMarche = 0f;
            Rythme = Foulee = FacteurDuPas = 1f;
            var g = geste;
            Appliquer();
            if (avant && !geste.mouvement.mesures.boucle && geste.temps >= fin) GesteFini?.Invoke(g.geste);
        }
        else
        {
            Allures(dt);
            float total = 0f;
            foreach (var p in liste)
            {
                p.part = Mathf.MoveTowards(p.part, p.voulu, dt / Fondu);
                p.poids = p.part * p.part * (3f - 2f * p.part);
                total += p.poids;
            }
            if (total > 0.0001f) foreach (var p in liste) p.poids /= total;
            Appliquer();
        }
        Pieds();
        vitesseAvant = moteur.VitesseSol;
        allureAvant = moteur.Allure;
    }

    private void Appliquer()
    {
        poseAJour = true;
        foreach (var p in liste)
        {
            melangeur.SetInputWeight(p.entree, p.poids);
            if (p.poids <= 0f) continue;
            float d = p.mouvement.mesures.duree;
            p.lecture.SetTime(p.mouvement.mesures.boucle ? Mathf.Repeat(p.temps, d) : Mathf.Clamp(p.temps, 0f, d - 0.0001f));
        }
    }

    private float Fondu => Mathf.Max(0.05f, moteur.Reglages.fonduDesAllures);

    private void Vouloir(Geste g, float poids)
    {
        if (poids <= 0.0001f) return;
        var p = Prendre(g);
        if (p != null) p.voulu += poids;
    }

    private float VitesseDe(Geste g, float defaut)
    {
        var m = Catalogue.De(g);
        return m != null && m.mesures.vitesse > 0.05f ? m.mesures.vitesse : defaut;
    }

    private void Allures(float dt)
    {
        float v = moteur.VitesseSol;
        if (!moteur.AuSol)
        {
            // Une petite marche ou le début d'une chute : la pose reste figée, le saut a ses propres gestes
            foreach (var p in liste) p.voulu = p.part;
            return;
        }
        if (DepartOuArret(dt, v)) return;

        bool accroupi = moteur.EstAccroupi, deCote = moteur.FaceVers != Vector3.zero;
        float sens = 1f, angle = 0f;
        if (deCote && v > 0.15f)
        {
            angle = Vector3.SignedAngle(transform.forward, moteur.Vitesse, Vector3.up);
            if (accroupi)
            {
                if (Mathf.Abs(angle) > 100f) { angle -= Mathf.Sign(angle) * 180f; sens = -1f; } // à reculons : la marche accroupie est jouée à l'envers
                angle = Mathf.Clamp(angle, -50f, 50f);
            }
            else
            {
                // La direction la plus proche parmi huit ; le reste (22° au plus) se fait avec le bassin
                float actuel = Orientation(direction);
                if (Mathf.Abs(Mathf.DeltaAngle(actuel, angle)) > 27f) direction = Huit[Mathf.RoundToInt(Mathf.Repeat(angle, 360f) / 45f) % 8];
                angle = Mathf.DeltaAngle(Orientation(direction), angle);
            }
        }
        angleLisse = Mathf.SmoothDampAngle(angleLisse, v > 0.15f ? angle : 0f, ref vitesseAngle, 0.09f, 1500f, dt);
        AngleDesJambes = angleLisse;

        // Vitesse et durée d'origine des boucles utilisées, avec leurs poids
        float vRef, dRef;
        if (accroupi)
        {
            float lent = VitesseDe(Geste.AccroupiMarche, 1f), rapide = VitesseDe(Geste.AccroupiRapide, 2f);
            float r = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.25f, 1.9f, v));
            Vouloir(Geste.AccroupiMarche, 1f - r);
            Vouloir(Geste.AccroupiRapide, r);
            vRef = Mathf.Lerp(lent, rapide, r);
        }
        else if (deCote)
        {
            Vouloir(direction, 1f);
            vRef = VitesseDe(direction, 1f);
        }
        else
        {
            float marche = VitesseDe(Geste.Marche, 1.4f), trot = VitesseDe(Geste.Trot, 3.6f), sprint = VitesseDe(Geste.Sprint, 5.5f);
            // Dans un escalier on court lentement : c'est l'allure voulue qui choisit l'animation, plus la vitesse
            float choix = LongueurDePasImposee > 0.05f && moteur.Allure == Allure.Trot ? trot : LongueurDePasImposee > 0.05f && moteur.Allure == Allure.Sprint ? trot * 1.35f : v;
            // On marche ou on court, jamais entre les deux : le passage se fait d'un coup vers 2 m/s, avec un raccord
            if (choix > marche * 1.55f) court = true; else if (choix < marche * 1.35f) court = false;
            float t = court ? 1f : 0f, s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(trot * 1.25f, trot * 1.5f, choix));
            Vouloir(Geste.Marche, 1f - t);
            Vouloir(Geste.Trot, t * (1f - s));
            Vouloir(Geste.Sprint, t * s);
            vRef = Mathf.Lerp(marche, Mathf.Lerp(trot, sprint, s), t);
        }

        // Le mélange réel (les poids changent en douceur) donne la vraie vitesse de référence
        float somme = 0f, sv = 0f, sd = 0f;
        foreach (var p in liste)
        {
            if (p.mouvement.mesures.vitesse <= 0.05f || !p.mouvement.mesures.boucle) continue;
            somme += p.poids; sv += p.poids * p.mouvement.mesures.vitesse; sd += p.poids * p.mouvement.mesures.duree;
        }
        if (somme > 0.05f) { vRef = sv / somme; dRef = sd / somme; }
        else { dRef = 1f; foreach (var p in liste) if (p.voulu > 0.5f) dRef = p.mouvement.mesures.duree; }

        // Trop lent pour l'animation la plus lente : on mélange avec la pose immobile
        float facteurMin = Mathf.Pow(0.8f, 1f / 0.35f);
        float enMarche = v < 0.04f ? 0f : Mathf.Clamp01(v / (vRef * facteurMin));
        foreach (var p in liste) p.voulu *= enMarche;
        Vouloir(accroupi ? Geste.Accroupi : attente, 1f - enMarche);
        PartEnMarche = Mathf.MoveTowards(PartEnMarche, enMarche, dt / Fondu);

        // Accélérer allonge surtout les pas, et un peu leur rythme
        float facteur = enMarche > 0f ? v / (vRef * enMarche) : 1f;
        float rythme = Mathf.Clamp(Mathf.Pow(facteur, 0.35f), 0.8f, 1.2f), foulee = facteur / rythme;
        if (LongueurDePasImposee > 0.05f)
        {
            // Escalier : une marche par pas, ou deux en courant
            enMarche = v < 0.04f ? 0f : 1f;
            facteur = v / vRef;
            foulee = LongueurDePasImposee / (vRef * dRef * 0.5f);
            rythme = facteur / foulee;
        }
        else if (enMarche >= 1f)
        {
            // Pas raccourcis de 1 % par degré en montée, 0,7 % en descente
            float court = 1f - Mathf.Clamp(moteur.Pente > 0f ? moteur.Pente * 0.01f : -moteur.Pente * 0.007f, 0f, 0.35f);
            foulee *= court;
            rythme /= court;
        }
        // La longueur des pas ne change jamais d'un coup : le rythme compense
        float lisse = PartEnMarche < 0.2f ? foulee : Mathf.MoveTowards(Foulee, foulee, 2.5f * dt);
        lisse = Mathf.Clamp(lisse, 0.35f, 1.35f);
        rythme = Mathf.Clamp(rythme * foulee / lisse, 0.4f, 2f);
        Rythme = rythme;
        Foulee = lisse;
        VitesseDesClips = vRef;
        DureeFoulee = dRef;
        FacteurDuPas = BoiterEnMarchant(enMarche);
        if (enMarche > 0f) Phase = Mathf.Repeat(Phase + sens * rythme * FacteurDuPas / dRef * dt, 1f);
        foreach (var p in liste)
        {
            var m = p.mouvement.mesures;
            if (m.boucle && m.vitesse > 0.05f) p.temps = Mathf.Repeat(Phase + m.phase, 1f) * m.duree;
            else p.temps += dt;
        }
    }

    private static readonly Geste[] Huit = { Geste.ViseeAvant, Geste.ViseeAvantDroite, Geste.ViseeDroite, Geste.ViseeArriereDroite, Geste.ViseeArriere, Geste.ViseeArriereGauche, Geste.ViseeGauche, Geste.ViseeAvantGauche };
    private static float Orientation(Geste g) => (g - Geste.ViseeAvant) * 45f;

    // ------------------------------------------------------------------
    // Premier et dernier pas
    // ------------------------------------------------------------------

    private bool DepartOuArret(float dt, float v)
    {
        var allure = moteur.Allure;
        bool possible = !moteur.EstAccroupi && moteur.FaceVers == Vector3.zero;
        if (!possible) { if (transition != null) { Melanger(0.15f); transition = null; } return false; }

        if (allure != Allure.Immobile && allureAvant == Allure.Immobile && v < 0.8f && Mathf.Abs(moteur.Rotation) < 250f)
        {
            var g = Prendre(allure == Allure.Marche ? Geste.DepartMarche : Geste.DepartTrot);
            if (g != null) { Commencer(g, true, 0.2f); g.temps = DebutDuMouvement(g.mouvement.mesures); distanceTransition = 0f; }
        }
        else if (allure == Allure.Immobile && allureAvant != Allure.Immobile && vitesseAvant > 0.9f)
        {
            var g = Prendre(vitesseAvant > 5f ? Geste.ArretSprint : vitesseAvant > 2f ? Geste.ArretTrot : Geste.ArretMarche);
            if (g != null)
            {
                distanceArret = moteur.DistanceDArret;
                Commencer(g, false, 0.26f);
                g.temps = TempsAvantArret(g.mouvement.mesures, distanceArret, 0f);
                tempsArret = 0f;
            }
        }
        if (transition == null) return false;

        var m = transition.mouvement.mesures;
        if (transitionDepart)
        {
            if (allure == Allure.Immobile || v < 0.02f && distanceTransition > 0.05f) { Melanger(0.15f); transition = null; return false; }
            distanceTransition += v * dt;
            // L'animation avance de la même distance que le corps
            float depart = m.z.Evaluate(DebutDuMouvement(m)), t = transition.temps;
            while (t < m.duree && m.z.Evaluate(t) - depart < distanceTransition) t += 1f / 120f;
            transition.temps = Mathf.Max(transition.temps + dt * 0.6f, t);
            if (transition.temps >= m.duree - 0.02f || Mathf.Abs(moteur.Rotation) > 260f)
            {
                CalerLaPhase(PhaseA(m, Mathf.Min(transition.temps, m.duree)));
                Melanger(0.2f);
                transition = null;
                return false;
            }
        }
        else
        {
            if (allure != Allure.Immobile) { Melanger(0.2f); transition = null; return false; }
            tempsArret += dt;
            if (v > 0.05f) transition.temps = Mathf.Max(transition.temps, TempsAvantArret(m, moteur.DistanceDArret, transition.temps));
            else transition.temps += dt;
            if (transition.temps >= m.duree - 0.05f) { Melanger(0.45f); transition = null; return false; }
        }
        PartEnMarche = 0f;
        Rythme = Foulee = FacteurDuPas = 1f;
        transition.voulu = 1f;
        foreach (var p in liste) p.part = p.poids = p == transition ? 1f : 0f;
        return true;
    }

    private void Commencer(Piste p, bool depart, float melange)
    {
        Melanger(melange);
        transition = p;
        transitionDepart = depart;
    }

    // Les premières images d'un départ sont presque immobiles : on commence quand le corps bouge vraiment
    private static float DebutDuMouvement(MesuresClip m)
    {
        float t = 0f;
        while (t < m.duree * 0.5f && Mathf.Abs(m.z.Evaluate(t)) < 0.02f) t += 1f / 60f;
        return t;
    }

    private static float TempsAvantArret(MesuresClip m, float reste, float depuis)
    {
        float fin = m.z.Evaluate(m.duree), t = depuis;
        while (t < m.duree && fin - m.z.Evaluate(t) > reste) t += 1f / 120f;
        return Mathf.Min(t, m.duree);
    }

    // Où en est la foulée à ce moment d'un départ : temps depuis la dernière pose du pied gauche
    private float PhaseA(MesuresClip m, float t)
    {
        float d = DureeFoulee > 0.1f ? DureeFoulee : 0.8f;
        for (float x = t; x > 0f; x -= 1f / 120f)
            if (m.poidsPiedGauche.Evaluate(x) >= 0.95f && m.poidsPiedGauche.Evaluate(x - 1f / 60f) < 0.95f) return Mathf.Clamp01((t - x) / d);
        return m.tempsAvantPoseGauche.Evaluate(t) < 0.5f ? 1f - m.tempsAvantPoseGauche.Evaluate(t) / d : 0f;
    }

    // ------------------------------------------------------------------
    // Pieds
    // ------------------------------------------------------------------

    /// <summary>1 = le pied est posé, 0 = il est levé, d'après les animations en cours.</summary>
    public float PoidsPied(int cote)
    {
        float s = 0f, total = 0f;
        foreach (var p in liste)
        {
            if (p.poids <= 0.001f) continue;
            var m = p.mouvement.mesures;
            s += p.poids * (cote == 0 ? m.poidsPiedGauche : m.poidsPiedDroit).Evaluate(p.temps);
            total += p.poids;
        }
        return total > 0f ? s / total : 1f;
    }

    /// <summary>Secondes avant que le pied se pose, au rythme actuel.</summary>
    public float TempsAvantPose(int cote)
    {
        float s = 0f, total = 0f;
        foreach (var p in liste)
        {
            var m = p.mouvement.mesures;
            if (p.poids <= 0.05f || (m.vitesse <= 0.05f && p != transition && p != geste)) continue;
            s += p.poids * (cote == 0 ? m.tempsAvantPoseGauche : m.tempsAvantPoseDroit).Evaluate(p.temps);
            total += p.poids;
        }
        return total > 0f ? s / total / Mathf.Max(0.3f, Rythme) : 0f;
    }

    /// <summary>Place de la jambe par rapport au personnage au moment où le pied se posera.</summary>
    public PoseDuPied PlaceALaPose(int cote)
    {
        var s = new PoseDuPied();
        float total = 0f;
        foreach (var p in liste)
        {
            var m = p.mouvement.mesures;
            if (p.poids <= 0.05f || m.vitesse <= 0.05f) continue;
            var q = cote == 0 ? m.poseGauche : m.poseDroite;
            s.cheville += q.cheville * p.poids; s.milieu += q.milieu * p.poids; s.hanche += q.hanche * p.poids;
            total += p.poids;
        }
        if (total > 0f) { s.cheville /= total; s.milieu /= total; s.hanche /= total; }
        return s;
    }

    private void Pieds()
    {
        for (int c = 0; c < 2; c++)
        {
            bool maintenant = PoidsPied(c) > 0.6f;
            if (maintenant && !pose[c] && moteur.AuSol && (PartEnMarche > 0.3f || transition != null || geste != null)) PiedPose?.Invoke(c);
            if (maintenant != pose[c] && (maintenant || PoidsPied(c) < 0.4f)) pose[c] = maintenant;
        }
    }

    // ------------------------------------------------------------------
    // Raccords : le corps garde son élan d'une pose à l'autre
    // ------------------------------------------------------------------

    private Transform[] os;
    private Quaternion[] derniere, avantDerniere;
    private Vector3 bassinDernier, bassinAvantDernier;
    private struct Elan { public Vector3 axe; public float x0, v0, duree; }
    private Elan[] elans;
    private Elan elanBassin;
    private bool guide;
    private readonly Vector3[] boutDepart = new Vector3[4], boutVoulu = new Vector3[4]; // bras gauche, bras droit, jambe gauche, jambe droite
    private readonly (Vector3 ligne, Vector3 cote)[] pliDepart = new (Vector3, Vector3)[4], pliVoulu = new (Vector3, Vector3)[4];
    private float dureeDuGuide;
    private Squelette.Membre Membre(int m) => m < 2 ? corps.Bras[m] : corps.Jambes[m - 2];
    private Vector3 Bout(int m) => Membre(m).bas.position - Membre(m).haut.position;
    private Vector3[] etirement, place; // la physique écarte un peu les articulations : cet écart s'efface aussi en douceur
    private bool etire;

    private float dureeEtirement, tempsEtirement;
    private float melangeDemande = -1f, tempsElan = 99f, dureeRaccord = 0.02f, dtAvant = 1f / 60f;
    private bool aUneHistoire;

    /// <summary>Part qui reste du raccord en cours : 1 = encore l'ancienne pose, 0 = la nouvelle.</summary>
    public float ResteDuRaccord { get; private set; }

    /// <summary>Ce qu'il fait à l'arrêt : l'attente normale, ou une variante en cours.</summary>
    public Geste AttenteEnCours => attente;

    /// <summary>Une variante d'attente (changer d'appui, regarder autour...), jouée une fois. Elle s'arrête dès qu'il bouge. Faux s'il n'est pas immobile.</summary>
    public bool JouerAttente(Geste g, float melange = 0.5f)
    {
        if (geste != null || transition != null || PartEnMarche > 0f || moteur.EstAccroupi) return false;
        var p = Prendre(g);
        if (p == null) return false;
        Melanger(melange);
        p.temps = 0f;
        foreach (var q in liste) q.part = q.poids = q == p ? 1f : 0f; // le raccord se charge du passage d'une pose à l'autre
        attente = g;
        return true;
    }

    /// <summary>Revient à l'attente normale.</summary>
    public void FinirLAttente(float melange = 0.35f)
    {
        if (attente == Geste.Attente) return;
        var p = Prendre(Geste.Attente);
        if (geste == null && transition == null && PartEnMarche <= 0f)
        {
            Melanger(melange);
            foreach (var q in liste) q.part = q.poids = q == p ? 1f : 0f;
        }
        attente = Geste.Attente;
    }

    private void SuivreLAttente()
    {
        if (attente == Geste.Attente) return;
        if (PartEnMarche > 0.6f || geste != null || transition != null || moteur.EstAccroupi) { attente = Geste.Attente; return; }
        var p = Prendre(attente);
        if (p == null) { attente = Geste.Attente; return; }
        if (!p.mouvement.mesures.boucle && p.temps > p.mouvement.mesures.duree - 0.45f) FinirLAttente(0.6f);
    }

    /// <summary>Le prochain changement de pose sera raccordé en « duree » secondes.</summary>
    public void Melanger(float duree) => (melangeDemande, poseAJour) = (Mathf.Max(melangeDemande, duree), false);

    // Un geste demandé après le calcul de l'image (une balle, un pivot) n'est dans les os qu'à l'image suivante :
    // le raccord l'attend. Sinon il compare l'ancienne pose à elle-même, et le corps saute d'un coup à la nouvelle.
    private bool poseAJour;

    /// <summary>
    /// Raccorde avec la pose actuelle des os, quelle que soit son origine (corps au sol après une chute).
    /// guider : les mains et les pieds vont droit vers leur nouvelle place, au lieu de décrire un grand cercle. Plus elle est loin, plus c'est long.
    /// normaleDuSol : le corps est couché sur ce sol (voir InclinerAvecLeSol).
    /// </summary>
    public void MelangerDepuisLaPose(float duree, bool guider = false, Vector3 normaleDuSol = default)
    {

        inclinaisonDuSol = normaleDuSol == Vector3.zero ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, normaleDuSol);
        Quaternion aPlat = Quaternion.Inverse(inclinaisonDuSol);
        corps.Bassin.SetPositionAndRotation(transform.position + aPlat * (corps.Bassin.position - transform.position), aPlat * corps.Bassin.rotation);
        guide = guider;
        for (int m = 0; m < 4; m++) (boutDepart[m], pliDepart[m]) = (Bout(m), Squelette.Direction(Membre(m)));

        for (int i = 0; i < os.Length; i++) { derniere[i] = avantDerniere[i] = os[i].localRotation; etirement[i] = os[i].localPosition; }
        etire = true;
        bassinDernier = bassinAvantDernier = transform.InverseTransformPoint(corps.Bassin.position);
        aUneHistoire = true;
        melangeDemande = duree;
        poseAJour = false;
    }

    private void PreparerInertie()
    {
        var l = new List<Transform>();
        for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
        {
            var t = corps.Animator.GetBoneTransform((HumanBodyBones)i);
            if (t != null) l.Add(t);
        }
        os = l.ToArray();
        dureeDuGuide = 0f;
        derniere = new Quaternion[os.Length];
        avantDerniere = new Quaternion[os.Length];
        elans = new Elan[os.Length];
        etirement = new Vector3[os.Length];
        place = new Vector3[os.Length];
        dureeEtirement = 0f;
        aUneHistoire = false;
        tempsElan = 99f;
    }

    private void LateUpdate()
    {
        if (!corps.Animator.enabled) { aUneHistoire = false; return; }
        float dt = Time.deltaTime;
        if (melangeDemande > 0f && !poseAJour && etire)
        {
            // Il repart d'une pose qui ne vient pas d'une animation : il la garde encore une image
            for (int i = 0; i < os.Length; i++) { os[i].localRotation = derniere[i]; os[i].localPosition = etirement[i]; }
            corps.Bassin.position = transform.TransformPoint(bassinDernier);
            Pencher();
            return;
        }
        if (melangeDemande > 0f && poseAJour && aUneHistoire && dt > 0f)
        {
            dureeDuGuide = 0f;
            if (guide)
            {
                float loin = 0f;
                for (int m = 0; m < 4; m++) loin = Mathf.Max(loin, Vector3.Distance(boutDepart[m], Bout(m)));
                melangeDemande = dureeDuGuide = Mathf.Clamp(loin / 2.1f, melangeDemande, 0.55f);
            }
            guide = false;
            for (int i = 0; i < os.Length; i++) elans[i] = Preparer(derniere[i], avantDerniere[i], os[i].localRotation, melangeDemande);
            Vector3 b = transform.InverseTransformPoint(corps.Bassin.position), ecart = bassinDernier - b;
            float x0 = ecart.magnitude;
            Vector3 axe = x0 > 1e-5f ? ecart / x0 : Vector3.up;
            elanBassin = Calculer(axe, x0, Vector3.Dot(bassinDernier - bassinAvantDernier, axe) / dtAvant, melangeDemande);
            tempsElan = 0f;
            dureeRaccord = Mathf.Max(0.02f, melangeDemande);
            if (etire)
            {
                for (int i = 0; i < os.Length; i++) { place[i] = os[i].localPosition; etirement[i] -= place[i]; }
                dureeEtirement = melangeDemande;
                tempsEtirement = 0f;
            }
            etire = false;
        }
        if (dureeEtirement > 0f)
        {
            float reste = Mathf.SmoothStep(1f, 0f, tempsEtirement / dureeEtirement);
            for (int i = 0; i < os.Length; i++) if (os[i] != corps.Bassin) os[i].localPosition = place[i] + etirement[i] * reste;
            if (tempsEtirement >= dureeEtirement) dureeEtirement = 0f;
            tempsEtirement += dt;
        }
        if (poseAJour) melangeDemande = -1f;
        if (dureeDuGuide > 0f) for (int m = 0; m < 4; m++) (boutVoulu[m], pliVoulu[m]) = (Bout(m), Squelette.Direction(Membre(m)));
        ResteDuRaccord = 0f;
        if (tempsElan < 1.5f)
        {
            tempsElan += dt;
            ResteDuRaccord = Reste(new Elan { x0 = 1f, duree = dureeRaccord }, tempsElan);
            for (int i = 0; i < os.Length; i++)
            {
                float x = Reste(elans[i], tempsElan);
                if (x != 0f) os[i].localRotation = Quaternion.AngleAxis(x, elans[i].axe) * os[i].localRotation;
            }
            float y = Reste(elanBassin, tempsElan);
            if (y != 0f) corps.Bassin.position += transform.TransformVector(elanBassin.axe * y);
        }
        if (dureeDuGuide > 0f)
        {
            float t = tempsElan / dureeDuGuide, g = Mathf.SmoothStep(0f, 1f, t);
            for (int m = 0; m < 4; m++)
            {
                Quaternion fin = Membre(m).bas.rotation;
                // Autour de l'épaule ou de la hanche : une main qui part de derrière la tête ne traverse pas l'épaule
                Squelette.Amener(Membre(m), Membre(m).haut.position + Vector3.Slerp(boutDepart[m], boutVoulu[m], g), pliDepart[m], pliVoulu[m], g);
                Membre(m).bas.rotation = fin;
            }
            if (t >= 1f) dureeDuGuide = 0f;
        }
        for (int i = 0; i < os.Length; i++) { avantDerniere[i] = derniere[i]; derniere[i] = os[i].localRotation; }
        bassinAvantDernier = bassinDernier;
        bassinDernier = transform.InverseTransformPoint(corps.Bassin.position);
        if (!aUneHistoire) { Array.Copy(derniere, avantDerniere, os.Length); bassinAvantDernier = bassinDernier; }
        aUneHistoire = true;
        if (dt > 0f) dtAvant = dt;

        Pencher();
    }

    private Elan Preparer(Quaternion avant, Quaternion avantAvant, Quaternion nouvelle, float duree)
    {
        Quaternion ecart = avant * Quaternion.Inverse(nouvelle);
        if (ecart.w < 0f) ecart = new Quaternion(-ecart.x, -ecart.y, -ecart.z, -ecart.w);
        ecart.ToAngleAxis(out float angle, out Vector3 axe);
        if (angle > 180f) angle -= 360f;
        if (Mathf.Abs(angle) < 0.01f || float.IsInfinity(axe.x)) return default;
        Quaternion mouvement = avant * Quaternion.Inverse(avantAvant);
        if (mouvement.w < 0f) mouvement = new Quaternion(-mouvement.x, -mouvement.y, -mouvement.z, -mouvement.w);

        float vitesse = 2f * Mathf.Rad2Deg * Vector3.Dot(new Vector3(mouvement.x, mouvement.y, mouvement.z), axe) / dtAvant;
        return Calculer(angle < 0f ? -axe : axe, Mathf.Abs(angle), angle < 0f ? -vitesse : vitesse, duree);
    }

    private static Elan Calculer(Vector3 axe, float x0, float v0, float duree)
    {
        v0 = Mathf.Min(v0, 0f); // l'écart ne grandit jamais
        if (v0 < 0f) duree = Mathf.Min(duree, -5f * x0 / v0);
        return new Elan { axe = axe, x0 = x0, v0 = v0, duree = Mathf.Max(duree, 0.02f) };
    }

    // Écart restant : part avec la vitesse du geste précédent et s'éteint en douceur (polynôme de degré 5)
    private static float Reste(in Elan e, float t)
    {
        if (e.x0 == 0f || t >= e.duree) return 0f;
        float t1 = e.duree, a0 = Mathf.Max(0f, (-8f * e.v0 * t1 - 20f * e.x0) / (t1 * t1));
        float t12 = t1 * t1, t13 = t12 * t1;
        float a = -(a0 * t12 + 6f * e.v0 * t1 + 12f * e.x0) / (2f * t13 * t12);
        float b = (3f * a0 * t12 + 16f * e.v0 * t1 + 30f * e.x0) / (2f * t12 * t12);
        float c = -(3f * a0 * t12 + 12f * e.v0 * t1 + 20f * e.x0) / (2f * t13);
        return ((((a * t + b) * t + c) * t + a0 * 0.5f) * t + e.v0) * t + e.x0;
    }

    // ------------------------------------------------------------------
    // Inclinaison dans les virages, bassin tourné vers la marche de biais
    // ------------------------------------------------------------------

    private float penche, vitessePenche;

    private void Pencher()
    {
        bool marche = geste == null && moteur.AuSol && moteur.enabled;
        penche = Mathf.SmoothDamp(penche, marche ? moteur.Inclinaison : 0f, ref vitessePenche, 0.12f, float.PositiveInfinity, Mathf.Max(Time.deltaTime, 0.0001f));
        if (Mathf.Abs(penche) > 0.05f)
        {
            Quaternion r = Quaternion.AngleAxis(-penche, transform.forward);
            corps.Bassin.SetPositionAndRotation(transform.position + r * (corps.Bassin.position - transform.position), r * corps.Bassin.rotation);
        }
        Quaternion pente = inclinaisonVoulue > 0f && moteur.AuSol ? Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, moteur.NormaleDuSol), inclinaisonVoulue) : Quaternion.identity;
        inclinaisonDuSol = Quaternion.Slerp(inclinaisonDuSol, pente, 1f - Mathf.Exp(-18f * Time.deltaTime));
        inclinaisonVoulue = 0f;
        if (Quaternion.Angle(inclinaisonDuSol, Quaternion.identity) > 0.2f)
            corps.Bassin.SetPositionAndRotation(transform.position + inclinaisonDuSol * (corps.Bassin.position - transform.position), inclinaisonDuSol * corps.Bassin.rotation);
        float amorti = Amorti;
        if (amorti > 0.001f)
            foreach (var o in corps.Colonne) o.rotation = Quaternion.AngleAxis(amorti * 85f / corps.Colonne.Length, transform.right) * o.rotation;
        if (Mathf.Abs(AngleDesJambes) > 0.1f)
        {
            corps.Bassin.rotation = Quaternion.AngleAxis(AngleDesJambes, Vector3.up) * corps.Bassin.rotation;
            foreach (var o in corps.Colonne) o.rotation = Quaternion.AngleAxis(-AngleDesJambes / corps.Colonne.Length, Vector3.up) * o.rotation;
        }
    }
}
