using System;
using UnityEngine;

/// <summary>
/// Sauter, tomber et se réceptionner (docs/DEPLACEMENT.md, partie 3).
/// L'animation est calée sur le vol réel : le personnage prévoit où et quand il va toucher le sol et prépare ses jambes.
/// </summary>
[DefaultExecutionOrder(-7)] // après les commandes, avant le moteur
[RequireComponent(typeof(MoteurDeplacement), typeof(GestionnaireEtats))]
[DisallowMultipleComponent]
public class Saut : MonoBehaviour
{
    [Tooltip("Plus vite que cela, il saute d'un pied sur l'autre. Sinon, à pieds joints.")] [SerializeField] private float vitesseSautCouru = 1.9f;


    // Moment de l'animation « ReceptionLourde » où la main droite arrive au sol
    private const float mainAuSol = 0.52f;

    /// <summary>Un saut vient de partir.</summary>
    public event Action Decolle;
    /// <summary>Retour au sol : hauteur de chute et dégâts reçus.</summary>
    public event Action<float, float> Atterri;

    /// <summary>En l'air après un saut (faux pendant une simple chute).</summary>
    public bool EnSaut => aSaute && !moteur.AuSol;
    public bool Flechit => etat.EnCours && !decolle;
    /// <summary>Temps restant avant de toucher le sol, en secondes.</summary>
    public float TempsAvantLeSol { get; private set; }
    public float SouffleAuDepart { get; private set; }
    /// <summary>Part des dégâts de chute gardée : un peu d'eau amortit. 1 = tout.</summary>
    public float PartDesDegats { get; set; } = 1f;
    /// <summary>Part de la hauteur de saut normale : dans l'eau, il saute moins haut. 1 = tout.</summary>
    public float FacteurHauteur { get; set; } = 1f;
    public float PremierAppui { get; private set; } = float.NegativeInfinity;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private Sante sante;
    private SautAgressif agressif;
    private MainsIK mains;
    private Nage nage;
    private Etat etat, reception;
    private float demandeA = float.NegativeInfinity, quitteA, debutFlexion;
    private bool aSaute, decolle, receptionSouple, coureur;
    private Geste gesteSaut;
    private float tDecollage, tFin, cheminFait;

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        mains = GetComponent<MainsIK>();
        etat = new Etat("Saut", Priorites.EnLAir) { PrendLeHaut = true, Melange = 0.1f, VerrouillerLesPieds = true, Debut = Flechir };
        reception = new Etat("Réception", Priorites.Geste) { VerrouillerLesPieds = true, PiloteLeCorps = true, IK = new Poids(1f, 0.6f, 0f, 0f), Fin = _ => { mains.ToutLacher(); corps.FinirLeGeste(0.25f); } };
    }

    private void Start() => nage = GetComponent<Nage>(); // ajouté après celui-ci

    /// <summary>Un autre geste prend le corps (il attrape un bord) : ce n'est plus un saut.</summary>
    public void Oublier()
    {
        aSaute = receptionSouple = false;
        demandeA = float.NegativeInfinity;
        etats.Terminer(etat);
    }

    /// <summary>Le saut agressif se présente (il est ajouté après celui-ci).</summary>
    public void Lier(SautAgressif s) => agressif = s;

    private void OnEnable()
    {
        moteur.Reception += SurReception;
        moteur.QuitteLeSol += SurDepart;
    }

    private void OnDisable()
    {
        moteur.Reception -= SurReception;
        moteur.QuitteLeSol -= SurDepart;
    }

    // ------------------------------------------------------------------
    // Demander
    // ------------------------------------------------------------------

    /// <summary>Appui sur la touche de saut (ou décision d'un PNJ).</summary>
    public void Demander()
    {
        if (moteur.EstAccroupi && moteur.AuSol) // accroupi : il se redresse, sans sauter
        {
            moteur.AccroupiVoulu = false;
            return;
        }
        if (etat.EnCours && agressif != null && Time.time - PremierAppui <= agressif.DelaiDoubleAppui)
        {
            agressif.Demander();
            return;
        }
        demandeA = Time.time;
        Essayer();
    }

    private void Essayer()
    {
        if (!moteur.enabled || moteur.Glisse) return;
        float tolerance = moteur.Reglages.toleranceSaut;
        bool bordQuitte = !moteur.AuSol && !aSaute && Time.time - quitteA <= tolerance;
        if (!moteur.AuSol && !bordQuitte) return;
        if (!etats.Demander(etat)) return;
        demandeA = float.NegativeInfinity;
        if (bordQuitte) Decoller(); // déjà en l'air : pas le temps de fléchir
    }

    private void Flechir()
    {
        PremierAppui = debutFlexion = Time.time;
        SouffleAuDepart = moteur.Souffle.Valeur;
        decolle = false;
        receptionSouple = false;
        Vector3 v = moteur.Vitesse;
        coureur = v.magnitude > vitesseSautCouru && Vector3.Angle(v, transform.forward) < 45f;
        // Le pied d'appel est celui qui sera au sol au moment de décoller
        gesteSaut = !coureur ? Geste.SautDepart : AppuiDroit() ? Geste.SautCourseD : Geste.SautCourseG;
        Vol(gesteSaut, out tDecollage, out tFin);
        corps.Jouer(gesteSaut, coureur ? 0.12f : 0.09f, 0f, Mathf.Max(0f, tDecollage - 0.12f));
    }

    private bool AppuiDroit()
    {
        float g = corps.PoidsPied(0), d = corps.PoidsPied(1);
        return Mathf.Abs(g - d) > 0.3f ? d > g : corps.TempsAvantPose(1) < corps.TempsAvantPose(0);
    }

    private void Decoller()
    {
        decolle = aSaute = true;
        var r = moteur.Reglages;
        moteur.Souffle.Changer(r.souffleSaut);
        moteur.ImposerVitesse(moteur.Vitesse, Mathf.Sqrt(2f * r.gravite * r.hauteurSaut * FacteurHauteur));
        quitteA = Time.time;
        Decolle?.Invoke();
        if (agressif != null) agressif.SurDecollage();
    }

    private void SurDepart()
    {
        quitteA = Time.time;
        receptionSouple = false;
    }

    // ------------------------------------------------------------------
    // Chaque image
    // ------------------------------------------------------------------

    private void Update()
    {
        if (!moteur.enabled) { aSaute = false; return; }
        if (Time.time - demandeA <= moteur.Reglages.toleranceSaut) Essayer();

        if (Flechit)
        {
            float t = Time.time - debutFlexion, duree = moteur.Reglages.flexionAvantSaut;
            if (!moteur.AuSol || t >= duree - 0.0001f) Decoller();
            else if (corps.GesteEnCours == gesteSaut) corps.TempsDuGeste = Mathf.Lerp(Mathf.Max(0f, tDecollage - 0.12f), tDecollage, t / duree);
            return;
        }
        if (reception.EnCours)
        {
            // Il avance avec les pas de l'animation
            float z = corps.MesuresDuGeste != null ? corps.MesuresDuGeste.Chemin(corps.TempsDuGeste).z : 0f;
            if (!moteur.AvancerAuSol(transform.forward * (z - cheminFait))) etats.Terminer(reception);
            cheminFait = z;
            return;
        }
        if (moteur.AuSol)
        {
            aSaute = false;
            if (etat.EnCours) etats.Terminer(etat);
            // Réception souple : marcher l'interrompt tout de suite
            if (receptionSouple && (corps.GesteEnCours != Geste.ReceptionSouple || corps.TempsDuGeste >= corps.DureeDuGeste - 0.02f || moteur.DirectionVoulue.sqrMagnitude > 0.01f))
            {
                receptionSouple = false;
                if (corps.GesteEnCours == Geste.ReceptionSouple) corps.FinirLeGeste(moteur.DirectionVoulue.sqrMagnitude > 0.01f ? 0.18f : 0.35f);
            }
            return;
        }
        if (!moteur.Pilote && (etats.Corps == null || etats.Corps == etat || (agressif != null && agressif.EnVol))) AnimerLeVol();
    }

    // ------------------------------------------------------------------
    // En l'air
    // ------------------------------------------------------------------

    private void AnimerLeVol()
    {
        float ecoule = Time.time - quitteA;
        TempsAvantLeSol = moteur.PrevoirReception(out Vector3 sol) ? moteur.TempsPrevu : 3f;
        float total = ecoule + TempsAvantLeSol;
        if (agressif != null && agressif.EnVol && agressif.Plonge)
        {
            Suivre(Geste.VolAllonge, 0.14f, agressif.PartDuVol(TempsAvantLeSol) * Duree(Geste.VolAllonge));
            return;
        }
        // Une marche ou un trottoir : la pose de course suffit
        if (!aSaute && total < 0.35f && corps.GesteEnCours == null) return;
        // Il va tomber dans l'eau : le corps se tend, les pieds en avant
        if (nage != null && nage.TombeDansLEau && !(aSaute && ecoule < 0.3f))
        {
            if (corps.GesteEnCours != Geste.SautPieds) corps.Jouer(Geste.SautPieds, 0.25f);
            else if (corps.TempsDuGeste > 0.34f) corps.VitesseDuGeste = 0f;
            return;
        }

        const float preparation = 0.26f, foulee = 0.16f;
        bool lourde = moteur.HauteurDeDepart - sol.y >= moteur.Reglages.chuteSansDegat, roule = Roule(moteur.HauteurDeDepart - sol.y, sol);
        bool rapide = !lourde && !roule && moteur.VitesseSol > vitesseSautCouru;
        if (rapide && TempsAvantLeSol <= foulee) PoserLaFoulee();
        else if (aSaute && total < 0.95f) Suivre(gesteSaut, 0.12f, Mathf.Lerp(tDecollage, tFin, ecoule / total * (coureur ? 1f : 0.95f)));
        else if (TempsAvantLeSol > preparation)
        {
            if (aSaute && ecoule < 0.34f) Suivre(gesteSaut, 0.12f, Mathf.Lerp(tDecollage, tFin, 0.5f * ecoule / 0.34f));
            else if (corps.GesteEnCours != Geste.SautEnLair) corps.Jouer(Geste.SautEnLair, 0.3f);
        }
        else
        {
            // Les jambes cherchent le sol
            float p = 1f - TempsAvantLeSol / preparation;
            float chute = moteur.HauteurDeDepart - sol.y;
            // La roulade ne commence qu'au contact : en l'air, ce sont toujours les pieds qui arrivent en premier
            if (!rapide)
            {
                // Haut ou très haut : les jambes sont presque tendues au moment du contact, elles plient ensuite
                var g = chute >= 1f ? Geste.ReceptionFlechie : Geste.ReceptionSouple;
                Suivre(g, 0.2f, Contact(g) * p);
            }
        }
    }

    // Assez haut pour devoir amortir, et la place de rouler devant lui
    private bool Roule(float hauteur, Vector3 pieds) => hauteur >= moteur.Reglages.chuteRoulade && hauteur < moteur.Reglages.chuteEffondrement && agressif != null && agressif.PeutRouler(pieds);

    // En courant, il retombe sur un pied, déjà dans la foulée qui suit
    private void PoserLaFoulee()
    {
        var g = moteur.VitesseSol > moteur.Reglages.trot.vitesse * 1.3f ? Geste.Sprint : Geste.Trot;
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null) return;
        if (corps.GesteEnCours != Geste.Sprint && corps.GesteEnCours != Geste.Trot) piedDeReception = gesteSaut == Geste.SautCourseG ? 1 : 0;
        Suivre(corps.GesteEnCours == Geste.Sprint || corps.GesteEnCours == Geste.Trot ? corps.GesteEnCours.Value : g, 0.15f,
               Mathf.Repeat((m.phase + piedDeReception * 0.5f) * m.duree - TempsAvantLeSol, m.duree));
    }
    private int piedDeReception;

    private void Suivre(Geste g, float melange, float temps)
    {
        if (corps.GesteEnCours != g) corps.Jouer(g, melange, 0f, temps);
        else { corps.VitesseDuGeste = 0f; corps.TempsDuGeste = temps; }
    }

    private float Duree(Geste g) => corps.Catalogue.De(g)?.mesures.duree ?? 0.5f;

    // Moments où les deux pieds quittent le sol, puis où le premier le touche, d'après les appuis mesurés
    private void Vol(Geste g, out float decollage, out float fin)
    {
        decollage = 0f; fin = 0.5f;
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null) return;
        fin = m.duree;
        bool pose = false, vole = false;
        for (float t = 0f; t <= m.duree; t += 1f / 120f)
        {
            bool sol = m.poidsPiedGauche.Evaluate(t) > 0.5f || m.poidsPiedDroit.Evaluate(t) > 0.5f;
            if (sol && !vole) pose = true;
            else if (!sol && pose && !vole) { vole = true; decollage = t; }
            else if (sol && vole && t > decollage + 0.15f) { fin = t; return; }
        }
    }

    // Moment où une réception touche le sol
    private float Contact(Geste g)
    {
        var m = corps.Catalogue.De(g)?.mesures;
        if (m == null) return 0f;
        for (float t = 0f; t <= m.duree; t += 1f / 120f) if (m.poidsPiedGauche.Evaluate(t) > 0.5f || m.poidsPiedDroit.Evaluate(t) > 0.5f) return t;
        return 0f;
    }

    // ------------------------------------------------------------------
    // Réception
    // ------------------------------------------------------------------

    private void SurReception(float hauteur)
    {
        if (agressif != null && agressif.EnVol) { agressif.Atterrir(hauteur); return; }
        if (moteur.Pilote) // un geste commencé en l'air touche le sol : il continue
        {
            aSaute = false;
            if (hauteur >= moteur.Reglages.chuteEffondrement) SEffondrer(hauteur); else Blesser(hauteur, 1f);
            return;
        }
        Atterrir(hauteur, true);
    }

    /// <summary>Réception normale. roulade : une chute de plus de 2,5 m se finit en roulade, s'il a la place.</summary>
    public void Atterrir(float hauteur, bool roulade)
    {
        var r = moteur.Reglages;
        bool saut = aSaute;
        aSaute = false;
        etats.Terminer(etat);
        if (hauteur >= r.chuteEffondrement) { SEffondrer(hauteur); return; }
        if (roulade && Roule(hauteur, transform.position) && agressif.Rouler(Geste.Roulade, hauteur)) return;

        float degats = Blesser(hauteur, 1f);
        // Un saut demandé juste avant de toucher le sol part tout de suite
        if (hauteur < 1f && Time.time - demandeA <= r.toleranceSaut) { corps.FinirLeGeste(0.1f); Atterri?.Invoke(hauteur, degats); Essayer(); return; }

        if (hauteur >= r.chuteSansDegat)
        {
            moteur.ImposerVitesse(Vector3.zero);
            Receptionner(Geste.ReceptionLourde, 1f, 0.72f);
            mains.FixerAuSol(1, Mathf.Max(0f, mainAuSol - Contact(Geste.ReceptionLourde)), 0.5f, 0.12f);
        }
        else if (moteur.VitesseSol > 1f)
        {
            // En mouvement : la course continue, les jambes amortissent
            if (corps.GesteEnCours != null)
            {
                bool foulee = corps.GesteEnCours == Geste.Trot || corps.GesteEnCours == Geste.Sprint;
                corps.FinirLeGeste(foulee ? 0.1f : 0.18f);
                corps.CalerLaPhase(foulee ? piedDeReception * 0.5f : 0f);
            }
            corps.Amortir(Mathf.Lerp(0.05f, 0.3f, Mathf.InverseLerp(0.25f, 3f, hauteur)), Mathf.Lerp(0.3f, 0.6f, hauteur / 3f));
            if (hauteur >= 1f) moteur.ImposerVitesse(moteur.Vitesse * Mathf.Lerp(0.75f, 0.45f, (hauteur - 1f) / 2f));
        }
        else if (hauteur >= 1f) Receptionner(Geste.ReceptionFlechie, 1.15f, 0.4f);
        else if (saut || hauteur > 0.45f)
        {
            receptionSouple = corps.Jouer(Geste.ReceptionSouple, corps.GesteEnCours == Geste.ReceptionSouple ? 0.05f : 0.1f, 1f, Contact(Geste.ReceptionSouple));
        }
        else if (corps.GesteEnCours != null) corps.FinirLeGeste(0.2f);
        Atterri?.Invoke(hauteur, degats);
    }

    private void Receptionner(Geste g, float vitesse, float engagee)
    {
        float debut = Contact(g);
        reception.Duree = (Duree(g) - debut) / vitesse;
        reception.PartEngagee = engagee;
        reception.FinAutomatique = true;
        reception.PrendLeHaut = g == Geste.ReceptionLourde;
        var m = corps.Catalogue.De(g)?.mesures;
        cheminFait = m != null ? m.Chemin(debut).z : 0f;
        if (etats.Demander(reception)) corps.Jouer(g, corps.GesteEnCours == g ? 0.05f : 0.14f, vitesse, debut);
        else corps.FinirLeGeste(0.2f);
    }

    /// <summary>Applique les dégâts d'une chute de cette hauteur, multipliés par « part ».</summary>
    public float Blesser(float hauteur, float part)
    {
        float degats = moteur.Reglages.DegatsDeChute(hauteur) * part * PartDesDegats;
        if (degats <= 0f) return 0f;
        if (sante == null) sante = GetComponent<Sante>();
        if (sante != null) sante.RecevoirDegats(degats);
        return degats;
    }

    /// <summary>Trop haut : le corps s'effondre, avec les dégâts complets.</summary>
    public void SEffondrer(float hauteur)
    {
        var corpsMou = GetComponent<PlayerRagdoll>();
        // Chaque os garde sa vitesse de chute : aucune poussée en plus
        if (corpsMou != null && corpsMou.KnockDown(Vector3.zero, 1f, 1f)) corpsMou.IgnorerLesChocs(1f);
        else corps.FinirLeGeste(0.2f);
        float degats = Blesser(hauteur, 1f);
        Atterri?.Invoke(hauteur, degats);
    }
}
