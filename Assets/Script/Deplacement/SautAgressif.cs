using UnityEngine;

/// <summary>
/// Deuxième appui sur saut en plein sprint : le corps plonge vers l'avant, roule sur l'épaule et reprend sa course (docs/DEPLACEMENT.md, partie 3).
/// Sert aussi à la roulade automatique qui amortit une chute de plus de 2,5 m.
/// </summary>
[DefaultExecutionOrder(-6)] // juste après Saut
[RequireComponent(typeof(Saut))]
[DisallowMultipleComponent]
public class SautAgressif : MonoBehaviour
{
    [Header("Conditions")]
    [Tooltip("Temps maximal entre les deux appuis, en secondes.")] [SerializeField] private float delaiDoubleAppui = 0.3f;
    [SerializeField] private float vitesseMinimum = 5.5f, souffleMinimum = 20f;
    [Tooltip("Délai avant d'en refaire un, en secondes.")] [SerializeField] private float repos = 1f;
    [Header("Vol")]
    [SerializeField] private float vitesseVol = 7f;
    [Tooltip("Correction de la direction pendant le vol, en degrés.")] [SerializeField] private float correctionEnVol = 15f;
    [Header("Roulade")]
    [SerializeField] private float distance = 3.2f;
    [SerializeField] private float duree = 0.55f, vitesseSortie = 5.5f, hauteurDuCorps = 1f;
    [Tooltip("Correction de la direction à la sortie, en degrés.")] [SerializeField] private float correctionSortie = 30f;
    [Tooltip("Roulade automatique après une chute.")] [SerializeField] private float distanceChute = 4.7f, dureeChute = 0.95f, vitesseSortieChute = 4.6f;
    [Tooltip("En sortant d'une voiture : il file sur le flanc avec la vitesse de la voiture.")] [SerializeField] private float dureeDehors = 0.84f;
    [Tooltip("En sortant d'une voiture : temps de ralentissement après la roulade, au pas puis à 30 km/h, en secondes.")] [SerializeField] private Vector2 elanDehors = new Vector2(0.9f, 2.2f);
    [Tooltip("La même, tombé sans élan : plus courte et moins vive.")] [SerializeField] private float distanceSansElan = 2.1f, vitesseSortieSansElan = 2.8f;
    [Tooltip("Un obstacle plus haut que cela est percuté de l'épaule. Plus bas, il s'appuie dessus.")] [SerializeField] private float obstacleBas = 1.1f;

    public float DelaiDoubleAppui => delaiDoubleAppui;
    public float ObstacleBas => obstacleBas;
    public bool EnVol => vol.EnCours;
    public bool EnRoulade => roulade.EnCours;
    /// <summary>Il plonge vraiment. Faux = pas assez de place pour rouler : il se reçoit sur ses pieds.</summary>
    public bool Plonge { get; private set; }
    /// <summary>Distance parcourue par la dernière roulade, en mètres.</summary>
    public float DistanceRoulee { get; private set; }

    private Saut saut;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private AnimationCorps corps;
    private MainsIK mains;
    private Etat vol, roulade, appui, trebuche;
    private Vector3 direction, directionInitiale;
    private bool voulu;
    private float finDuDernier = float.NegativeInfinity, debutVol, vitesseEntree, distanceVoulue, dureeVoulue, sortie, yawSortie;
    private Vector3 bord, normaleObstacle;
    private float vitesseRecul, elan;

    private void Awake()
    {
        saut = GetComponent<Saut>();
        saut.Lier(this);
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        corps = GetComponent<AnimationCorps>();
        mains = GetComponent<MainsIK>();
        var sansPieds = new Poids(0f, 0f, 0f, 0f);
        vol = new Etat("Saut agressif", Priorites.Geste) { Duree = 1.5f, PartEngagee = 1f, PrendLeHaut = true, DelaiDuHaut = 0.15f, IK = sansPieds, Fin = _ => moteur.FacteurControleEnLair = 1f };
        roulade = new Etat("Roulade", Priorites.Geste) { PartEngagee = 1f, PiloteLeCorps = true, PrendLeHaut = true, DelaiDuHaut = 0.15f, IK = sansPieds, Fin = FinirLaRoulade };
        appui = new Etat("Appui sur l'obstacle", Priorites.Geste) { Duree = 0.75f, FinAutomatique = true, PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0.3f, 1f, 0f), Fin = _ => corps.FinirLeGeste(0.25f) };
        trebuche = new Etat("Trébuchement", Priorites.Choc) { Duree = 0.5f, FinAutomatique = true, PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0.6f, 0.2f, 0f, 0f), Fin = _ => corps.FinirLeGeste(0.3f) };
    }

    private void OnDisable() => voulu = false;

    /// <summary>Deuxième appui. Sans effet si les conditions ne sont pas réunies : le saut normal continue.</summary>
    public void Demander()
    {
        if (moteur.VitesseSol < vitesseMinimum || saut.SouffleAuDepart < souffleMinimum || Time.time - finDuDernier < repos) return;
        if (saut.Flechit) { voulu = true; return; } // il n'a pas encore décollé
        Plonger();
    }

    /// <summary>Il attrape un bord en plein vol : pas de roulade.</summary>
    public void Annuler()
    {
        voulu = false;
        if (!vol.EnCours) return;
        etats.Terminer(vol);
        finDuDernier = Time.time;
    }

    /// <summary>Le saut vient de quitter le sol.</summary>
    public void SurDecollage()
    {
        if (voulu) Plonger();
        voulu = false;
    }

    private void Plonger()
    {
        if (!etats.Demander(vol)) return;
        directionInitiale = direction = moteur.Vitesse.normalized;
        moteur.Souffle.Changer(moteur.Reglages.souffleSautAgressif - moteur.Reglages.souffleSaut);
        moteur.FacteurControleEnLair = 0f;
        moteur.ImposerVitesse(direction * vitesseVol, moteur.VitesseVerticale);
        debutVol = Time.time;
        Plonge = true;
    }

    /// <summary>Avancement du plongeon, de 0 à 1.</summary>
    public float PartDuVol(float reste)
    {
        float t = Time.time - debutVol;
        return Mathf.Clamp01(t / Mathf.Max(0.1f, t + reste));
    }

    private void Update()
    {
        if (vol.EnCours) Voler();
        else if (roulade.EnCours) AvancerLaRoulade();
        else if (appui.EnCours) SAppuyer();
        else if (trebuche.EnCours) moteur.AvancerAuSol(normaleObstacle * (vitesseRecul * Mathf.Pow(1f - trebuche.Progression, 2f) * Time.deltaTime));
    }

    private void Voler()
    {
        // Un mur en plein vol
        if (Time.time > debutVol && moteur.MurTouche != Vector3.zero && moteur.VitesseSol < vitesseVol * 0.6f)
        {
            Vector3 mur = moteur.MurTouche, point = moteur.PointDuMur;
            etats.Terminer(vol);
            finDuDernier = Time.time;
            Heurter(mur, point, 0f);
            return;
        }
        // Un peu de direction, jamais plus de 15 degrés
        if (moteur.DirectionVoulue.sqrMagnitude > 0.01f)
        {
            float ecart = Mathf.Clamp(Vector3.SignedAngle(directionInitiale, moteur.DirectionVoulue, Vector3.up), -correctionEnVol, correctionEnVol);
            direction = Vector3.RotateTowards(direction, Quaternion.AngleAxis(ecart, Vector3.up) * directionInitiale, 60f * Mathf.Deg2Rad * Time.deltaTime, 0f);
        }
        moteur.ImposerVitesse(direction * Mathf.Max(vitesseVol * 0.5f, moteur.VitesseSol), moteur.VitesseVerticale);
        transform.rotation = Quaternion.LookRotation(direction);
        // Assez de place pour rouler ? Décidé tant qu'il peut encore ramener ses jambes
        if (saut.TempsAvantLeSol > 0.18f && moteur.PrevoirReception(out Vector3 sol)) Plonge = PlaceLibre(sol, direction, distance, out _) >= distance;
    }

    /// <summary>Retour au sol pendant le saut agressif (appelé par Saut).</summary>
    public void Atterrir(float hauteur)
    {
        etats.Terminer(vol);
        finDuDernier = Time.time;
        if (hauteur >= moteur.Reglages.chuteEffondrement) { saut.SEffondrer(hauteur); return; }
        float libre = PlaceLibre(transform.position, direction, distance, out RaycastHit obstacle);
        if (libre >= distance && Plonge && Rouler(Geste.RouladeReprise, hauteur)) return;
        if (libre < 1.1f && obstacle.collider != null)
        {
            saut.Blesser(hauteur, 1f);
            Heurter(obstacle.normal, obstacle.point, libre);
            return;
        }
        saut.Atterrir(Mathf.Max(1.6f, hauteur), false); // pas la place : jambes fléchies
    }

    // Obstacle bas : il s'arrête en appui dessus. Haut : il le percute de l'épaule.
    private void Heurter(Vector3 normale, Vector3 point, float reste)
    {
        normaleObstacle = new Vector3(normale.x, 0f, normale.z).normalized;
        if (normaleObstacle == Vector3.zero) normaleObstacle = -direction;
        float sol = moteur.PrevoirReception(out Vector3 pieds) && !moteur.AuSol ? pieds.y : transform.position.y;
        // Hauteur de l'obstacle, mesurée depuis le dessus
        if (moteur.Rayon(new Vector3(point.x, sol + 1.9f, point.z) - normaleObstacle * 0.12f, Vector3.down, 1.8f, out var dessus)
            && dessus.point.y - sol <= obstacleBas && dessus.normal.y > 0.7f)
        {
            bord = new Vector3(point.x, dessus.point.y, point.z);
            moteur.ImposerVitesse(Vector3.zero, Mathf.Min(0f, moteur.VitesseVerticale));
            if (etats.Demander(appui)) { vitesseEntree = Mathf.Max(0f, reste - 0.05f); corps.Jouer(Geste.ReceptionSouple, 0.14f, 0.55f, 0.12f); return; }
        }
        Percuter(normaleObstacle);
    }

    // Distance libre devant, à hauteur de roulade
    private float PlaceLibre(Vector3 pieds, Vector3 sens, float longueur, out RaycastHit obstacle)
    {
        float r = moteur.Corps.radius * 0.9f;
        Vector3 bas = pieds + Vector3.up * (moteur.Reglages.marcheMaximum + r + 0.05f), haut = pieds + Vector3.up * Mathf.Max(moteur.Reglages.marcheMaximum + r + 0.05f, hauteurDuCorps - r);
        return moteur.Capsule(bas, haut, r, sens, longueur + 0.35f, out obstacle) ? obstacle.distance : longueur + 0.35f;
    }

    // ------------------------------------------------------------------
    // La roulade
    // ------------------------------------------------------------------

    // Sens et longueur de la roulade qui amortit une chute : dans l'élan s'il avance, droit devant lui sinon
    private Vector3 SensDeChute => moteur.VitesseSol > 0.5f && Vector3.Angle(moteur.Vitesse, transform.forward) < 60f ? moteur.Vitesse.normalized : transform.forward;
    private float PartDElan => Mathf.InverseLerp(1f, 5f, moteur.VitesseSol);
    private float LongueurDeChute => Mathf.Lerp(distanceSansElan, distanceChute, PartDElan);

    /// <summary>A-t-il la place d'amortir une chute en roulant, s'il se reçoit ici ? Rien devant lui, et du sol jusqu'au bout.</summary>
    public bool PeutRouler(Vector3 pieds)
    {
        Vector3 sens = SensDeChute;
        float loin = LongueurDeChute;
        if (PlaceLibre(pieds, sens, loin, out _) < loin) return false;
        for (int i = 1; i <= 3; i++)
            if (!moteur.Rayon(pieds + sens * (loin * i / 3f) + Vector3.up * 1f, Vector3.down, 2.5f, out _)) return false; // un toit étroit, un balcon : il reste sur ses pieds
        return true;
    }

    /// <summary>Roule vers l'avant. Faux s'il n'y a pas la place.</summary>
    public bool Rouler(Geste geste, float hauteur)
    {
        bool reprise = geste == Geste.RouladeReprise;
        if (!reprise && !PeutRouler(transform.position)) return false;
        direction = reprise ? (moteur.VitesseSol > 0.5f ? moteur.Vitesse.normalized : transform.forward) : SensDeChute;
        vitesseEntree = moteur.VitesseSol;
        distanceVoulue = reprise ? distance : LongueurDeChute;
        dureeVoulue = roulade.Duree = reprise ? duree : dureeChute;
        elan = moteur.Reglages.elanApresRoulade;
        sortie = reprise ? vitesseSortie : Mathf.Lerp(vitesseSortieSansElan, vitesseSortieChute, PartDElan);
        if (!etats.Demander(roulade)) return false;
        saut.Blesser(hauteur, 0.5f);
        DistanceRoulee = 0f;
        yawSortie = 0f;
        // Après un plongeon, les mains sont déjà devant. Après une chute, les pieds touchent d'abord, puis il bascule sur les mains.
        corps.Jouer(geste, 0.1f, 1f, 0f);
        float mainsA = reprise ? 0f : 0.36f;
        moteur.ChangerHauteur(hauteurDuCorps);
        mains.FixerAuSol(0, mainsA, reprise ? 0.09f : 0.14f, 0.05f);
        mains.FixerAuSol(1, mainsA + 0.02f, reprise ? 0.09f : 0.14f, 0.05f);
        return true;
    }

    /// <summary>Il se reçoit en roulade en sortant d'une voiture qui roule : plus elle va vite, plus il roule loin.</summary>
    public bool RoulerDehors(Vector3 vitesse)
    {
        direction = Vector3.ProjectOnPlane(vitesse, Vector3.up).normalized;
        float v = Vector3.ProjectOnPlane(vitesse, Vector3.up).magnitude;
        if (v < 0.5f || PlaceLibre(transform.position, direction, distance, out _) < Mathf.Min(distance, 1.2f + v * 0.35f)) return false;
        vitesseEntree = v;
        dureeVoulue = roulade.Duree = dureeDehors;
        sortie = Mathf.Clamp(v * 0.65f, 1.2f, 5.5f);
        elan = Mathf.Lerp(elanDehors.x, elanDehors.y, Mathf.InverseLerp(1.5f, 8.3f, v)); // plus la voiture allait vite, plus il fait de pas
        distanceVoulue = Mathf.Max(1.8f, (v * 0.5f + sortie * 0.5f) * dureeVoulue); // l'élan de la voiture
        if (!etats.Demander(roulade)) return false;
        DistanceRoulee = 0f;
        yawSortie = 0f;
        corps.Jouer(Geste.RouladeTorpille, 0.14f, 1f, 0.08f);
        moteur.ChangerHauteur(hauteurDuCorps);
        mains.FixerAuSol(0, 0f, 0.14f, 0.05f);
        mains.FixerAuSol(1, 0.02f, 0.14f, 0.05f);
        return true;
    }

    private float Parcouru(float u)
    {
        float moyenne = distanceVoulue / dureeVoulue, n1 = (vitesseEntree - sortie) / (moyenne - sortie);
        if (moyenne <= sortie + 0.01f || n1 < 1f) return distanceVoulue * u; // réglages impossibles : vitesse constante
        return dureeVoulue * (sortie * u + (vitesseEntree - sortie) * (1f - Mathf.Pow(1f - u, n1)) / n1);
    }

    private void AvancerLaRoulade()
    {
        float u = Mathf.Clamp01(roulade.Temps / dureeVoulue), avant = Mathf.Clamp01((roulade.Temps - Time.deltaTime) / dureeVoulue);
        // À la sortie, il peut repartir jusqu'à 30 degrés sur le côté
        if (u > 0.55f && moteur.DirectionVoulue.sqrMagnitude > 0.01f)
        {
            float ecart = Mathf.Clamp(Vector3.SignedAngle(direction, moteur.DirectionVoulue, Vector3.up), -correctionSortie, correctionSortie);
            yawSortie = Mathf.MoveTowards(yawSortie, ecart, 160f * Time.deltaTime);
        }
        Vector3 sens = Quaternion.AngleAxis(yawSortie, Vector3.up) * direction;
        transform.rotation = Quaternion.LookRotation(sens);
        corps.InclinerAvecLeSol(1f - Mathf.InverseLerp(0.6f, 1f, u));
        Vector3 depart = transform.position;
        bool auSol = moteur.AvancerAuSol(sens * (Parcouru(u) - Parcouru(avant)));
        DistanceRoulee += Vector3.ProjectOnPlane(transform.position - depart, Vector3.up).magnitude;
        if (u >= 0.9999f || !auSol) etats.Terminer(roulade);
        else if (moteur.MurTouche != Vector3.zero && u > 0.15f && Vector3.Dot(moteur.MurTouche, sens) < -0.6f)
        {
            Vector3 mur = moteur.MurTouche, point = moteur.PointDuMur;
            etats.Terminer(roulade);
            Heurter(mur, point, 0f);
        }
    }

    private void FinirLaRoulade(bool interrompue)
    {
        finDuDernier = Time.time;
        mains.ToutLacher();
        if (!moteur.PlaceDebout()) moteur.AccroupiVoulu = true;
        if (interrompue) { corps.FinirLeGeste(0.15f); return; }
        moteur.ImposerVitesse(transform.forward * sortie, moteur.VitesseVerticale);
        moteur.GarderLElan(elan);
        // Il sort sur le pied gauche et reprend sa course pendant que le buste finit de se redresser
        corps.FinirLeGeste(0.3f);
        corps.CalerLaPhase(0.02f);
    }

    // ------------------------------------------------------------------
    // Obstacle à la réception
    // ------------------------------------------------------------------

    private void SAppuyer()
    {
        // Il s'arrête contre l'obstacle, les deux mains dessus
        float t = appui.Temps, reste = vitesseEntree;
        float pas = Mathf.Min(reste, Mathf.Lerp(5f, 0.5f, t / 0.25f) * Time.deltaTime);
        vitesseEntree -= pas;
        moteur.AvancerAuSol(-normaleObstacle * pas);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-normaleObstacle), 400f * Time.deltaTime);
        if (appui.Progression > 0.75f) return;
        Vector3 droite = Vector3.Cross(Vector3.up, -normaleObstacle);
        Vector3 milieu = bord + droite * Vector3.Dot(transform.position - bord, droite) - normaleObstacle * 0.1f;
        for (int c = 0; c < 2; c++) mains.Poser(c, milieu + droite * (c == 0 ? -0.2f : 0.2f), Vector3.up, -normaleObstacle, 1f, 0.1f);
    }

    /// <summary>Choc de l'épaule contre un mur : il recule en titubant.</summary>
    public void Percuter(Vector3 mur)
    {
        normaleObstacle = new Vector3(mur.x, 0f, mur.z).normalized;
        moteur.ImposerVitesse(Vector3.zero, Mathf.Min(0f, moteur.VitesseVerticale));
        if (!etats.Demander(trebuche)) { corps.FinirLeGeste(0.2f); return; }
        vitesseRecul = 2.2f;
        corps.Jouer(Geste.TrebucherArriere, 0.1f, 1.6f, 0.1f);
    }
}
