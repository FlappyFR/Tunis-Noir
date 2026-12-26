using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// L'objet 3D d'une arme : posé au sol (il tombe et roule, le joueur le ramasse avec E) ou tenu en main.
/// Il porte les pièces mobiles, les effets et les emplacements pour les sons. Il ne décide de rien :
/// les règles du tir sont dans ArmeAFeu, les caractéristiques dans la FicheArme.
///
/// Mise en place : objet vide avec ce script, le modèle 3D en enfant, et la fiche de l'arme.
/// L'avant de l'objet (flèche bleue) est la direction du canon. « Ajuster Le Modele » remet un modèle quelconque
/// à sa taille réelle et dans le bon sens. Sans pièces mobiles renseignées, l'arme marche quand même, sans les animer.
/// </summary>
[DefaultExecutionOrder(110)] // après TenueArme
[RequireComponent(typeof(Rigidbody))]
public class ModeleArme : MonoBehaviour
{
    public enum Axe { PlusZ, MoinsZ, PlusX, MoinsX }

    [Tooltip("Fiche de l'arme.")]
    [SerializeField] private FicheArme fiche;
    [Tooltip("Coché : l'arme posée dans la scène a les munitions ci-dessous au lieu d'être neuve.")]
    [SerializeField] private bool munitionsParticulieres = false;
    [SerializeField] private EtatArme munitions = new EtatArme();

    [Header("Modèle")]
    [Tooltip("Le modèle 3D (vide = premier enfant).")]
    [FormerlySerializedAs("model")] [SerializeField] private Transform modele;
    [Tooltip("Remet le modèle à sa taille réelle et dans le bon sens au lancement. À décocher si le modèle est déjà juste.")]
    [FormerlySerializedAs("autoFitModel")] [SerializeField] private bool ajusterLeModele = true;
    [Tooltip("Longueur réelle de l'arme, en mètres.")]
    [FormerlySerializedAs("realLength")] [SerializeField] private float longueurReelle = 0.22f;
    [Tooltip("Dans quel sens pointe le canon dans le fichier 3D d'origine.")]
    [FormerlySerializedAs("modelBarrelAxis")] [SerializeField] private Axe axeDuCanon = Axe.MoinsZ;
    [Tooltip("Rotation d'origine du fichier 3D, si le modèle arrive couché ou debout (souvent 270, 0, 0 pour un .glb).")]
    [SerializeField] private Vector3 rotationDuFichier = Vector3.zero;
    [Tooltip("Bout du canon. Vide = placé automatiquement.")]
    [FormerlySerializedAs("muzzle")] [SerializeField] private Transform bouche;
    [Tooltip("Centre de la poignée, là où se met la paume. Vide = placé automatiquement.")]
    [FormerlySerializedAs("grip")] [SerializeField] private Transform poignee;
    [Tooltip("Correction de la position de l'arme dans la main, en mètres.")]
    [SerializeField] private Vector3 decalageDansLaMain = Vector3.zero;
    [Tooltip("Correction de la rotation de l'arme dans la main, en degrés.")]
    [SerializeField] private Vector3 rotationDansLaMain = Vector3.zero;

    [Header("Pièces mobiles (optionnel)")]
    [SerializeField] private Transform culasse;
    [Tooltip("Recul de la culasse, en mètres.")]
    [SerializeField] private float courseCulasse = 0.038f;
    [SerializeField] private Transform detente;
    [Tooltip("Rotation de la détente pressée, en degrés.")]
    [SerializeField] private float angleDetente = 14f;
    [SerializeField] private Transform chargeur;
    [Tooltip("Direction dans laquelle le chargeur sort, dans le repère de l'arme.")]
    [SerializeField] private Vector3 sortieDuChargeur = new Vector3(0f, -0.93f, -0.37f);
    [Tooltip("Balle visible en haut du chargeur (cachée quand il est vide).")]
    [SerializeField] private GameObject balleDuChargeur;
    [Tooltip("Endroit d'où sortent les douilles.")]
    [SerializeField] private Transform fenetreEjection;
    [Tooltip("Douille éjectée : un petit objet avec un maillage (la physique est ajoutée toute seule).")]
    [SerializeField] private GameObject douille;

    [Header("Sons (vide = muet). Chaque son varie un peu tout seul à chaque fois)")]
    [SerializeField] private SonVarie sonTir = new SonVarie { variation = 0.03f };
    [Tooltip("Chargeur vide : bruit sec.")]
    [SerializeField] private SonVarie sonVide = new SonVarie { volume = 0.5f };
    [Tooltip("La balle ne part pas : l'arme vient de s'enrayer. Vide = le même que chargeur vide.")]
    [SerializeField] private SonVarie sonEnrayage = new SonVarie { volume = 0.5f };
    [Tooltip("Culasse tirée puis relâchée, pour débloquer l'arme.")]
    [SerializeField] private SonVarie sonDeblocage = new SonVarie { volume = 0.6f };
    [SerializeField] private SonVarie sonChargeurRetire = new SonVarie { volume = 0.5f };
    [SerializeField] private SonVarie sonChargeurInsere = new SonVarie { volume = 0.6f };
    [Tooltip("Culasse qui claque en avant, à la fin d'une recharge à vide.")]
    [SerializeField] private SonVarie sonCulasse = new SonVarie { volume = 0.6f };
    [SerializeField] private SonVarie sonLever = new SonVarie { volume = 0.25f, variation = 0.1f };
    [SerializeField] private SonVarie sonBaisser = new SonVarie { volume = 0.18f, variation = 0.1f };
    [SerializeField] private SonVarie sonSortir = new SonVarie { volume = 0.45f, variation = 0.08f };
    [SerializeField] private SonVarie sonRanger = new SonVarie { volume = 0.4f, variation = 0.08f };
    [SerializeField] private SonVarie sonDouille = new SonVarie { volume = 0.35f, variation = 0.1f };

    private static readonly List<ModeleArme> auSol = new List<ModeleArme>();
    /// <summary>Armes posées dans le monde (ramassables).</summary>
    public static IReadOnlyList<ModeleArme> AuSol => auSol;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => auSol.Clear(); // le projet ne recharge pas les scripts en entrant en Play

    public FicheArme Fiche => fiche;
    public string Nom => fiche != null ? fiche.Nom : name;
    /// <summary>Balles et enrayage de cette arme : la même donnée au sol, en main ou rangée.</summary>
    public EtatArme Etat { get { return etat ??= EtatDeDepart(); } }
    public bool EstTenue { get; private set; }
    public Transform Bouche { get { Preparer(); return bouche; } }
    public Transform Poignee { get { Preparer(); return poignee; } }
    public Vector3 DecalageDansLaMain => decalageDansLaMain;
    public Quaternion RotationDansLaMain => Quaternion.Euler(rotationDansLaMain);
    public Transform Chargeur => chargeur;
    public Vector3 SortieDuChargeur => sortieDuChargeur.normalized;
    public bool ACulasse => culasse != null;
    /// <summary>Culasse tenue en arrière par la main (0 à 1), pour l'armer.</summary>
    public float CulasseTiree { get; set; }
    /// <summary>Doigt sur la détente (0 à 1).</summary>
    public float DetentePressee { get; set; }
    /// <summary>Vrai pendant une recharge, entre le chargeur retiré et le chargeur inséré.</summary>
    public bool ChargeurRetire { get; private set; }

    private EtatArme etat;
    private bool prete;
    private Rigidbody corps;
    private Collider[] collisions;
    private Light eclair;
    private float finEclair, tempsCulasse = 10f;
    private Vector3 culasseAuRepos, chargeurAuRepos;
    private Quaternion detenteAuRepos, chargeurRotation;
    private Transform chargeurParent;
    private Vector3 dernierePosition, vitesse;

    private void Awake() => Preparer();

    private EtatArme EtatDeDepart() =>
        munitionsParticulieres ? new EtatArme(munitions.balles, munitions.reserve, munitions.enrayee)
        : fiche != null ? EtatArme.Neuf(fiche) : new EtatArme();

    private void Preparer()
    {
        if (prete) return;
        prete = true;
        corps = GetComponent<Rigidbody>();
        if (modele == null && transform.childCount > 0) modele = transform.GetChild(0);
        if (ajusterLeModele) AjusterLeModele();

        collisions = GetComponentsInChildren<Collider>();
        if (collisions.Length == 0)
        {
            // Une boîte à la taille de l'arme, pour qu'elle tombe et roule au sol
            var boite = gameObject.AddComponent<BoxCollider>();
            if (BoiteDuModele(out Bounds b)) { boite.center = b.center; boite.size = b.size; }
            collisions = new Collider[] { boite };
        }

        corps.mass = Mathf.Max(corps.mass, 0.9f);
        corps.interpolation = RigidbodyInterpolation.Interpolate;
        corps.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        PlacerLesPoints();
        if (culasse != null) culasseAuRepos = culasse.localPosition;
        if (detente != null) detenteAuRepos = detente.localRotation;
        if (chargeur != null)
        {
            chargeurParent = chargeur.parent;
            chargeurAuRepos = chargeur.localPosition;
            chargeurRotation = chargeur.localRotation;
        }
        if (fiche == null) Debug.LogWarning($"ModeleArme ({name}) : il manque la fiche de l'arme.", this);
    }

    private void OnEnable() { if (!EstTenue && !auSol.Contains(this)) auSol.Add(this); }
    private void OnDisable()
    {
        auSol.Remove(this);
        if (eclair != null) eclair.enabled = false;
        RemettreLeChargeur();
        CulasseTiree = 0f;
        DetentePressee = 0f;
        tempsCulasse = 10f;
    }

    // Après TenueArme, qui place l'arme et décide de la culasse et de la détente
    private void LateUpdate()
    {
        if (eclair != null && eclair.enabled && Time.time >= finEclair) eclair.enabled = false;
        AnimerLesPieces(Time.deltaTime);
        if (Time.deltaTime > 0f)
        {
            vitesse = (transform.position - dernierePosition) / Time.deltaTime;
            dernierePosition = transform.position;
        }
    }

    // ------------------------------------------------------------------
    // Pièces mobiles
    // ------------------------------------------------------------------

    private void AnimerLesPieces(float dt)
    {
        if (culasse != null)
        {
            // Un cycle réel : environ 0,02 s pour reculer, 0,04 s pour revenir
            tempsCulasse += dt;
            float cycle = tempsCulasse < 0.02f ? 1f : Mathf.Clamp01(1f - (tempsCulasse - 0.02f) / 0.04f);
            // Chargeur vide : la culasse reste ouverte, comme sur une vraie arme. Enrayée : elle ne se ferme pas tout à fait
            float bloquee = Etat.balles <= 0 && !ChargeurInsereEnAttente ? 0.85f : Etat.enrayee ? 0.3f : 0f;
            float recul = Mathf.Max(cycle, Mathf.Max(CulasseTiree, bloquee));
            culasse.localPosition = culasseAuRepos + culasse.parent.InverseTransformVector(-transform.forward * (courseCulasse * recul));
        }
        if (detente != null)
            detente.localRotation = Quaternion.AngleAxis(angleDetente * DetentePressee, Vector3.right) * detenteAuRepos;
        if (balleDuChargeur != null)
        {
            bool visible = Etat.balles > 0 || ChargeurRetire;
            if (balleDuChargeur.activeSelf != visible) balleDuChargeur.SetActive(visible);
        }
    }

    /// <summary>Pendant une recharge à vide : la culasse a déjà été relâchée sur le chargeur neuf.</summary>
    public bool ChargeurInsereEnAttente { get; set; }

    /// <summary>Le chargeur sort de l'arme et tombe au sol ; un autre viendra dans la main gauche.</summary>
    public void RetirerLeChargeur()
    {
        Jouer(sonChargeurRetire);
        if (chargeur == null || ChargeurRetire) return;
        ChargeurRetire = true;
        EffetsDeTir.LaisserTomber(chargeur.gameObject, chargeur.position, chargeur.rotation,
                                  transform.TransformDirection(SortieDuChargeur) * 0.8f + vitesse);
        chargeur.gameObject.SetActive(false);
    }

    /// <summary>Montre le chargeur neuf, tenu à cet endroit (dans la main gauche).</summary>
    public void TenirLeChargeur(Vector3 position, Quaternion rotation)
    {
        if (chargeur == null || !ChargeurRetire) return;
        if (!chargeur.gameObject.activeSelf) chargeur.gameObject.SetActive(true);
        chargeur.SetPositionAndRotation(position, rotation);
    }

    public void CacherLeChargeur()
    {
        if (chargeur != null && ChargeurRetire && chargeur.gameObject.activeSelf) chargeur.gameObject.SetActive(false);
    }

    /// <summary>Le chargeur est poussé à fond dans la poignée.</summary>
    public void InsererLeChargeur()
    {
        Jouer(sonChargeurInsere);
        RemettreLeChargeur();
    }

    /// <summary>Recharge ou déblocage abandonné ou terminé : toutes les pièces reprennent leur place.</summary>
    public void AnnulerLaManipulation()
    {
        CulasseTiree = 0f;
        RemettreLeChargeur();
    }

    private void RemettreLeChargeur()
    {
        ChargeurRetire = false;
        ChargeurInsereEnAttente = false;
        if (chargeur == null) return;
        chargeur.SetLocalPositionAndRotation(chargeurAuRepos, chargeurRotation);
        if (!chargeur.gameObject.activeSelf) chargeur.gameObject.SetActive(true);
    }

    /// <summary>Position et rotation du chargeur quand il est dans la poignée.</summary>
    public void PlaceDuChargeur(out Vector3 position, out Quaternion rotation)
    {
        if (chargeurParent == null)
        {
            position = Poignee.position;
            rotation = transform.rotation;
            return;
        }
        position = chargeurParent.TransformPoint(chargeurAuRepos);
        rotation = chargeurParent.rotation * chargeurRotation;
    }

    // ------------------------------------------------------------------
    // Effets et sons
    // ------------------------------------------------------------------

    /// <summary>Un coup part : éclair, un peu de fumée, culasse, douille, son.</summary>
    public void JouerTir()
    {
        Preparer();
        tempsCulasse = 0f;
        if (eclair == null)
        {
            eclair = new GameObject("Éclair").AddComponent<Light>();
            eclair.transform.SetParent(bouche, false);
            eclair.type = LightType.Point;
            eclair.range = 3.5f;
            eclair.color = new Color(1f, 0.72f, 0.38f);
            eclair.shadows = LightShadows.None;
        }
        eclair.intensity = Random.Range(0.6f, 1.1f);
        eclair.enabled = true;
        finEclair = Time.time + 0.035f;
        EffetsDeTir.Flamme(bouche.position, bouche.forward, vitesse);
        EjecterUneDouille();
        SonsDuJeu.Jouer(sonTir, bouche.position, 7f, fiche != null ? Mathf.Max(10f, fiche.BruitDuTir) : 150f);
    }

    public void EjecterUneDouille()
    {
        if (douille == null || fenetreEjection == null) return;
        // Vers la droite et un peu en arrière, jamais deux fois pareil
        Vector3 v = transform.right * Random.Range(1.6f, 2.6f) + transform.up * Random.Range(1.2f, 2f) - transform.forward * Random.Range(0.2f, 0.9f);
        EffetsDeTir.Douille(douille, fenetreEjection.position, transform.rotation, v + vitesse, sonDouille);
    }

    public void JouerVide() => Jouer(sonVide);
    public void JouerEnrayage() => Jouer(sonEnrayage.fichiers.Length > 0 ? sonEnrayage : sonVide);
    public void JouerDeblocage() => Jouer(sonDeblocage);
    public void JouerCulasse() => Jouer(sonCulasse);
    public void JouerLever() => Jouer(sonLever);
    public void JouerBaisser() => Jouer(sonBaisser);
    public void JouerSortir() => Jouer(sonSortir);
    public void JouerRanger() => Jouer(sonRanger);

    // Les manipulations ne s'entendent que de près et suivent l'arme
    private void Jouer(SonVarie son) => SonsDuJeu.Jouer(son, transform.position, 2f, 20f, 1f, transform);

    // ------------------------------------------------------------------
    // Ramassée / lâchée
    // ------------------------------------------------------------------

    /// <summary>L'arme rejoint l'inventaire : plus de physique, elle suit la main. etatPorte : ses balles, partagées avec l'inventaire.</summary>
    public void Prendre(Transform porteur, EtatArme etatPorte)
    {
        Preparer();
        etat = etatPorte;
        EstTenue = true;
        auSol.Remove(this);
        corps.isKinematic = true;
        corps.detectCollisions = false;
        corps.interpolation = RigidbodyInterpolation.None; // sinon la physique la ramène en arrière entre deux images
        foreach (var c in collisions) c.enabled = false;
        transform.SetParent(porteur, true); // garde sa taille réelle, quelle que soit l'échelle des os
        dernierePosition = transform.position;
    }

    /// <summary>L'arme est lâchée : elle retombe avec la physique, avec ses balles.</summary>
    public void Lacher(Vector3 position, Vector3 lancer)
    {
        EstTenue = false;
        transform.SetParent(null, true);
        gameObject.SetActive(true);
        transform.position = position;
        foreach (var c in collisions) c.enabled = true;
        corps.isKinematic = false;
        corps.detectCollisions = true;
        corps.interpolation = RigidbodyInterpolation.Interpolate;
        corps.linearVelocity = lancer;
        corps.angularVelocity = Random.insideUnitSphere * 5f;
        if (!auSol.Contains(this)) auSol.Add(this);
    }

    // ------------------------------------------------------------------
    // Modèle : taille réelle, sens du canon, points automatiques
    // ------------------------------------------------------------------

    [ContextMenu("Ajuster le modèle (taille et sens du canon)")]
    private void AjusterDansLEditeur()
    {
        if (modele == null && transform.childCount > 0) modele = transform.GetChild(0);
#if UNITY_EDITOR
        if (modele != null) UnityEditor.Undo.RecordObject(modele, "Ajuster le modèle");
#endif
        AjusterLeModele();
    }

    // Toujours le même résultat, qu'on l'applique une ou plusieurs fois (rotation et échelle absolues)
    private void AjusterLeModele()
    {
        if (modele == null) return;

        Quaternion rotation = axeDuCanon switch
        {
            Axe.MoinsZ => Quaternion.Euler(0f, 180f, 0f),
            Axe.PlusX => Quaternion.Euler(0f, -90f, 0f),
            Axe.MoinsX => Quaternion.Euler(0f, 90f, 0f),
            _ => Quaternion.identity,
        } * Quaternion.Euler(rotationDuFichier);
        modele.SetLocalPositionAndRotation(Vector3.zero, rotation);
        modele.localScale = Vector3.one;

        if (!BoiteDuModele(out Bounds boite)) return;
        float plusLong = Mathf.Max(boite.size.x, Mathf.Max(boite.size.y, boite.size.z));
        if (plusLong <= 0f) return;

        float facteur = longueurReelle / plusLong;
        modele.localScale = Vector3.one * facteur;
        modele.localPosition = -boite.center * facteur; // l'arme centrée sur son objet racine
    }

    private void PlacerLesPoints()
    {
        if (bouche != null && poignee != null) return;
        if (!BoiteDuModele(out Bounds b)) b = new Bounds(Vector3.zero, new Vector3(0.04f, 0.14f, longueurReelle));

        if (bouche == null)
        {
            // Bout du canon : tout à l'avant, dans la partie haute (la culasse)
            bouche = new GameObject("Bouche (auto)").transform;
            bouche.SetParent(transform, false);
            bouche.localPosition = new Vector3(b.center.x, b.max.y - b.size.y * 0.2f, b.max.z);
        }
        if (poignee == null)
        {
            // Poignée : à l'arrière, sous la culasse
            poignee = new GameObject("Poignée (auto)").transform;
            poignee.SetParent(transform, false);
            poignee.localPosition = new Vector3(b.center.x, b.min.y + b.size.y * 0.45f, b.min.z + b.size.z * 0.2f);
        }
    }

    // Boîte englobant tous les maillages, dans le repère de l'objet racine
    private bool BoiteDuModele(out Bounds boite)
    {
        boite = default;
        bool trouve = false;
        foreach (var filtre in GetComponentsInChildren<MeshFilter>())
        {
            var maillage = filtre.sharedMesh;
            if (maillage == null) continue;
            Vector3 min = maillage.bounds.min, max = maillage.bounds.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 coin = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
                Vector3 local = transform.InverseTransformPoint(filtre.transform.TransformPoint(coin));
                if (!trouve) { boite = new Bounds(local, Vector3.zero); trouve = true; }
                else boite.Encapsulate(local);
            }
        }
        return trouve;
    }
}
