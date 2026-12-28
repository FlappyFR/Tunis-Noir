using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// La caméra à pied (« CameraPied » de docs/DEPLACEMENT.md). Elle tourne autour d'un point près de l'épaule, attaché au corps
/// et non à la tête, change de distance selon ce que fait le personnage et ne traverse jamais un mur.
/// Toutes les valeurs sont dans Assets/Resources/Reglages/ReglagesCamera.
///
/// À placer sur la Main Camera (qui ne doit PAS être enfant du personnage). Elle peut partager la caméra avec CarCamera :
/// PlayerVehicleInteraction active l'une ou l'autre selon que le personnage est à pied ou en voiture.
///
/// Souris : le curseur est capturé au lancement. Échap le libère, un clic le recapture.
///   T (flèche gauche à la manette) change d'épaule  |  clic molette maintenu (flèche du haut) regarder autour sans tourner le corps.
/// </summary>
[RequireComponent(typeof(Camera))]
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private ThirdPersonController target;
    /// <summary>Le personnage suivi.</summary>
    public ThirdPersonController Cible { get => target; set => target = value; }
    [Tooltip("Réglages utilisés. Vide = Assets/Resources/Reglages/ReglagesCamera.")]
    [SerializeField] private ReglagesCamera reglages;
    [Tooltip("Couches qui bloquent la caméra.")]
    [SerializeField] private LayerMask collisionLayers = ~0;

    public ReglagesCamera Reglages => reglages != null ? reglages : ReglagesCamera.ParDefaut;

    /// <summary>Mis à vrai par CommandesArmes pendant la visée.</summary>
    public bool IsAiming { get; set; }
    /// <summary>L'arme est levée sans viser (au jugé).</summary>
    public bool ArmeLevee { get; set; }
    /// <summary>Temps pour passer en vue de visée : le même que pour lever l'arme, en secondes.</summary>
    public float DureeVisee { get; set; } = 0.21f;
    /// <summary>Vrai : la souris et le stick ne tournent plus la caméra (roue des armes ouverte).</summary>
    public bool RegardBloque { get; set; }
    /// <summary>Recul des armes : la visée monte à chaque tir puis redescend (calculé par BloomEtRecul).</summary>
    public BloomEtRecul Recul { get; set; }
    /// <summary>Situation demandée par un geste (couvert, suspendu, nage). null = selon l'allure.</summary>
    public SituationCamera? SituationImposee { get; set; }
    /// <summary>À couvert : côté libre du mur (1 = droite, -1 = gauche). 0 = le joueur choisit.</summary>
    public int EpauleImposee { get; set; }
    /// <summary>À couvert : hauteur du point suivi, selon le mur. 0 = celle des réglages.</summary>
    public float HauteurImposee { get; set; }

    public SituationCamera Situation { get; private set; }
    /// <summary>Le joueur regarde autour de lui : le corps ne doit pas se tourner vers la caméra.</summary>
    public bool RegardLibre { get; private set; }
    /// <summary>Direction qui compte pour marcher et se tourner : la caméra, sauf pendant qu'on regarde autour.</summary>
    public float YawDuCorps => RegardLibre || retourLibre > 0f ? yawAvantLibre : yaw;
    public float Yaw => yaw;
    public float Pitch => pitch;
    /// <summary>Distance réelle au point suivi, en mètres.</summary>
    public float Distance => distance;
    public bool DansUneRuelle { get; private set; }
    /// <summary>Épaule en ce moment, de -1 (gauche) à 1 (droite).</summary>
    public float Epaule => epaule;
    /// <summary>Dernière fois que le joueur a tourné la caméra lui-même.</summary>
    public float DernierMouvement { get; private set; } = float.NegativeInfinity;

    private Camera cam;
    private MoteurDeplacement moteur;
    private Suspension suspension;
    private bool murDevant, contourne;
    private Vector3 normaleDuMur;
    private float vitesseMur;
    private static readonly RaycastHit[] touches = new RaycastHit[32]; // réutilisé : pas d'allocation à chaque image
    private float yaw, pitch;
    private bool initialized;
    private float viseeProgression;      // 0 = vue normale, 1 = vue de visée
    private ReglagesCamera.Ligne vue, vitesseVue;
    private float distance, placeLibreDepuis;
    private Vector3 suivi, vitesseSuivi;
    private float epaule = 1f, vitesseEpaule, epauleLibreDepuis;
    private int epauleChoisie = 1;
    /// <summary>Épaule choisie par le joueur.</summary>
    public bool EpauleDroite => epauleChoisie > 0;
    private float ruelle, vitesseRuelle;
    private float elevation, vitesseElevation, reception, tempsReception, forceReception, pasSprint, balancement;
    private float yawAvantLibre, pitchAvantLibre, retourLibre, debutCourse;

    private InputAction souris, stick, changerEpaule, regarderAutour, regarderAutourManette;
    private float flecheTenue;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        souris = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta");
        stick = new InputAction("LookGamepad", InputActionType.Value, "<Gamepad>/rightStick");
        changerEpaule = new InputAction("ChangerEpaule", InputActionType.Button);
        changerEpaule.AddBinding("<Keyboard>/t");
        changerEpaule.AddBinding("<Gamepad>/dpad/left"); // la flèche du bas sert déjà à poser un bandage
        regarderAutour = new InputAction("RegarderAutour", InputActionType.Button, "<Mouse>/middleButton");
        regarderAutourManette = new InputAction("RegarderAutourManette", InputActionType.Button, "<Gamepad>/dpad/up");
    }

    private void OnEnable()
    {
        souris.Enable();
        stick.Enable();
        changerEpaule.Enable();
        regarderAutour.Enable();
        regarderAutourManette.Enable();
        GameCursor.SetLocked(true);
        initialized = false; // se replace derrière le personnage (par exemple en sortant d'une voiture)
    }

    private void OnDisable()
    {
        souris.Disable();
        stick.Disable();
        changerEpaule.Disable();
        regarderAutour.Disable();
        regarderAutourManette.Disable();
        RegardLibre = false;
        if (moteur != null) moteur.Reception -= SurReception;
        moteur = null;
        if (target != null && target.TryGetComponent<Transparence>(out var t)) t.Imposer(1f);
    }

    private void OnDestroy()
    {
        souris.Dispose();
        stick.Dispose();
        changerEpaule.Dispose();
        regarderAutour.Dispose();
        regarderAutourManette.Dispose();
    }

    private void Start()
    {
        // On entend le jeu depuis cette caméra : Unity n'accepte qu'une seule « oreille » à la fois.
        // La caméra de voiture séparée garde la sienne : elle n'est jamais allumée en même temps.
        if (TryGetComponent<AudioListener>(out var oreille))
            foreach (var autre in FindObjectsByType<AudioListener>(FindObjectsInactive.Exclude))
                if (autre != oreille && !autre.TryGetComponent<CarCamera>(out _)) autre.enabled = false;

        // Cible glissée depuis le dossier Project (un prefab) au lieu de la scène : elle ne bouge jamais
        if (target != null && !target.gameObject.scene.IsValid())
        {
            Debug.LogWarning("ThirdPersonCamera : la cible est un prefab du dossier Project, pas le personnage de la scène. " +
                             "Le personnage de la scène est utilisé à la place.", this);
            target = null;
        }

        // Plusieurs personnages : on suit celui qui est actif et pas imbriqué dans un autre
        if (target == null)
        {
            foreach (var candidate in FindObjectsByType<ThirdPersonController>(FindObjectsInactive.Exclude))
            {
                if (candidate.GetComponentsInParent<ThirdPersonController>(true).Length == 1)
                {
                    target = candidate;
                    break;
                }
            }
        }

        if (target == null)
        {
            target = FindAnyObjectByType<ThirdPersonController>();
            if (target == null)
            {
                Debug.LogError("ThirdPersonCamera : aucun personnage assigné.", this);
                enabled = false;
                return;
            }
        }

        if (transform.IsChildOf(target.transform))
        {
            Debug.LogWarning("ThirdPersonCamera : la caméra ne doit pas être enfant du personnage. Elle est détachée automatiquement.", this);
            transform.SetParent(null, true);
        }
    }

    private void Initialize()
    {
        // On part derrière le personnage
        yaw = target.transform.eulerAngles.y;
        pitch = 10f;
        if (moteur == null)
        {
            moteur = target.Moteur;
            moteur.Reception += SurReception;
        }
        Situation = ChoisirSituation();
        vue = Reglages.De(Situation);
        vitesseVue = default;
        distance = vue.distance;
        suivi = target.CameraFollowPoint;
        vitesseSuivi = Vector3.zero;
        epaule = epauleChoisie;
        elevation = reception = ruelle = retourLibre = viseeProgression = 0f;
        initialized = true;
    }

    /// <summary>Tourne la caméra d'un coup dans cette direction, en degrés (pitch positif = vers le bas).</summary>
    public void Orienter(float nouveauYaw, float nouveauPitch)
    {
        if (!initialized && target != null) Initialize();
        yaw = nouveauYaw;
        pitch = Mathf.Clamp(nouveauPitch, -Reglages.limiteHaut, Reglages.limiteBas);
        RegardLibre = false;
        retourLibre = 0f;
    }

    /// <summary>La caméra tourne doucement jusqu'à cette direction. À appeler à chaque image ; renvoie vrai une fois arrivée.</summary>
    public bool TournerVers(float voulu, float duree)
    {
        float ecart = Mathf.DeltaAngle(yaw, voulu);
        yaw += ecart * (1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, duree)));
        return Mathf.Abs(ecart) < 2f;
    }

    private void Update()
    {
        GameCursor.HandleInput();
        if (changerEpaule.WasPressedThisFrame() && !CommandesTelephone.Garde(changerEpaule) && !SalutDuJoueur.Garde(changerEpaule) && !ParapluieDuJoueur.Garde(changerEpaule) || ParapluieDuJoueur.AppuiCourt && SalutDuJoueur.ArmeSortie) epauleChoisie = -epauleChoisie;
    }

    private void SurReception(float hauteur)
    {
        forceReception = Mathf.Min(Reglages.receptionMaximum, Reglages.receptionParMetre * hauteur);
        tempsReception = 0f;
    }

    // ------------------------------------------------------------------
    // Boucle
    // ------------------------------------------------------------------

    private void LateUpdate()
    {
        if (target == null) return;
        if (!initialized) Initialize();
        float dt = Time.deltaTime;

        Tourner(dt);
        ChoisirLaVue(dt);
        ViePropre(dt);
        Placer(dt);
    }

    // La rotation répond tout de suite, sans aucun lissage
    private void Tourner(float dt)
    {
        var r = Reglages;
        viseeProgression = Mathf.MoveTowards(viseeProgression, IsAiming ? 1f : 0f, dt / Mathf.Max(0.01f, DureeVisee));
        float sensibilite = Mathf.Lerp(1f, ReglagesCamera.SensibiliteVisee(r.enVisee.champ, r.marche.champ), viseeProgression);

        Vector2 regard = Vector2.zero;
        if (Cursor.lockState == CursorLockMode.Locked && !CommandesTelephone.PrendLaSouris)
            regard = souris.ReadValue<Vector2>() * (r.sensibiliteSouris * sensibilite); // la souris donne déjà un déplacement : jamais multiplié par la durée de l'image
        Vector2 pousse = stick.ReadValue<Vector2>();
        float force = Mathf.InverseLerp(r.zoneMorte, 1f, pousse.magnitude);
        if (force > 0f)
            regard += Vector2.Scale(pousse.normalized * Mathf.Pow(force, r.exposantStick), r.vitesseStick) * (sensibilite * dt);
        if (r.inverserVertical) regard.y = -regard.y;
        if (RegardBloque || GameCursor.SourisLibre) regard = Vector2.zero;
        if (regard.sqrMagnitude > 0.0001f) DernierMouvement = Time.time;

        RegarderAutour(dt);

        Vector2 recul = Vector2.zero; // x = haut, y = droite, en degrés
        if (Recul != null)
        {
            regard = Recul.Compenser(regard); // ce que le joueur corrige lui-même ne redescendra pas deux fois
            recul = Recul.Recul;
        }
        yaw += regard.x;
        pitch = Mathf.Clamp(pitch - regard.y, -r.limiteHaut, r.limiteBas);
        SeRecentrer(dt);
        QuitterLeMur(dt);
        transform.rotation = Quaternion.Euler(Mathf.Clamp(pitch - recul.x, -r.limiteHaut, r.limiteBas), yaw + recul.y, 0f);
    }

    // Tant que la touche est tenue, la caméra tourne seule. Relâchée, elle revient où elle était.
    private void RegarderAutour(float dt)
    {
        // Flèche du haut : un appui court montre la barre de vie, un appui long regarde autour
        flecheTenue = regarderAutourManette.IsPressed() && !CommandesTelephone.Actif ? flecheTenue + dt : 0f;
        bool tenu = (regarderAutour.IsPressed() && !CommandesTelephone.Actif || flecheTenue > 0.2f) && !IsAiming && !RegardBloque;
        if (tenu && !RegardLibre && retourLibre <= 0f)
        {
            yawAvantLibre = yaw;
            pitchAvantLibre = pitch;
        }
        else if (!tenu && RegardLibre)
        {
            yaw = yawAvantLibre + Mathf.DeltaAngle(yawAvantLibre, yaw);
            retourLibre = 0.35f;
        }
        RegardLibre = tenu;
        if (tenu) retourLibre = 0f;
        if (retourLibre <= 0f) return;
        float part = 1f - Mathf.Exp(-14f * dt);
        yaw = Mathf.Lerp(yaw, yawAvantLibre, part);
        pitch = Mathf.Lerp(pitch, pitchAvantLibre, part);
        retourLibre -= dt;
        if (retourLibre <= 0f) (yaw, pitch) = (yawAvantLibre, pitchAvantLibre);
    }

    /// <summary>Le personnage est collé à un mur qui regarde vers « normale » : la caméra reste du côté libre. À redemander à chaque image.</summary>
    public void ResterDevant(Vector3 normale) => (murDevant, normaleDuMur) = (true, normale);

    // Suspendu ou à l'échelle : la caméra passe du côté du vide, sinon elle finirait dans le bâtiment. Dans ce demi-cercle, le joueur la tourne librement.
    private void QuitterLeMur(float dt)
    {
        if (!murDevant) { vitesseMur = 0f; contourne = false; return; }
        murDevant = false;
        float ecart = Mathf.DeltaAngle(yaw, Quaternion.LookRotation(-normaleDuMur).eulerAngles.y);
        if (Mathf.Abs(ecart) > 75f) contourne = true;
        // Une fois partie, elle va jusque derrière lui, sauf si le joueur la reprend en main
        if (Mathf.Abs(ecart) < 15f || (Mathf.Abs(ecart) < 75f && Time.time - DernierMouvement < 0.2f)) contourne = false;
        if (!contourne) { vitesseMur = 0f; return; }
        float trop = Mathf.Abs(ecart) - 12f;
        vitesseMur = Mathf.MoveTowards(vitesseMur, Mathf.Min(260f, trop * 6f + 20f), 900f * dt);
        yaw += Mathf.Sign(ecart) * Mathf.Min(trop, vitesseMur * dt);
    }

    // À la manette seulement : en courant sans toucher au stick droit, la caméra revient doucement derrière le personnage
    private void SeRecentrer(float dt)
    {
        var r = Reglages;
        if (!target.IsRunning) debutCourse = Time.time;
        float attendu = Time.time - Mathf.Max(DernierMouvement, debutCourse) - r.attenteRecentrage;
        if (attendu < 0f || !CommandesJoueur.ALaManette || IsAiming || ArmeLevee || RegardLibre || retourLibre > 0f) return;
        float ecart = Mathf.DeltaAngle(yaw, target.transform.eulerAngles.y);
        if (Mathf.Abs(ecart) > 150f) return; // il court vers la caméra : elle ne fait pas le tour
        float vitesse = Mathf.Min(r.vitesseRecentrage, Mathf.Abs(ecart) * 2.5f) * Mathf.Clamp01(attendu / 0.5f);
        yaw += Mathf.Sign(ecart) * Mathf.Min(Mathf.Abs(ecart), vitesse * dt);
    }

    private SituationCamera ChoisirSituation()
    {
        if (SituationImposee.HasValue) return SituationImposee.Value;
        if (suspension == null) suspension = target.GetComponent<Suspension>();
        if (suspension != null && suspension.EnCours) return SituationCamera.Suspendu;
        if (ArmeLevee) return moteur.EstAccroupi ? SituationCamera.Accroupi : SituationCamera.AuJuge;
        if (moteur.EstAccroupi) return SituationCamera.Accroupi;
        if (!moteur.AuSol) return Situation == SituationCamera.Suspendu ? SituationCamera.Trot : Situation;
        return moteur.Allure switch
        {
            Allure.Sprint => SituationCamera.Sprint,
            Allure.Trot => SituationCamera.Trot,
            _ => SituationCamera.Marche,
        };
    }

    private void ChoisirLaVue(float dt)
    {
        var r = Reglages;
        Situation = ChoisirSituation();
        var voulue = r.De(Situation);
        if (HauteurImposee > 0f) voulue.hauteur = HauteurImposee;

        // Ruelle : plus près et presque au centre. Mesurée en avance, pour que ce soit fini en y entrant
        DansUneRuelle = LargeurLibre() < r.largeurRuelle;
        ruelle = Mathf.SmoothDamp(ruelle, DansUneRuelle ? 1f : 0f, ref vitesseRuelle, 0.12f, float.PositiveInfinity, dt);
        if (Situation != SituationCamera.ACouvert)
        {
            voulue.distance = Mathf.Lerp(voulue.distance, Mathf.Min(voulue.distance, r.distanceRuelle), ruelle);
            voulue.decalage = Mathf.Lerp(voulue.decalage, Mathf.Min(voulue.decalage, r.decalageRuelle), ruelle);
        }
        if (!moteur.AuSol && moteur.enabled && moteur.VitesseVerticale < -6f) voulue.champ = Mathf.Lerp(voulue.champ, r.champChute, r.mouvements);

        // Ressort sans rebond : arrive en 0,4 s en s'éloignant, 0,2 s en se rapprochant
        float duree = (voulue.distance > vue.distance ? r.dureeEloigner : r.dureeRapprocher) * 0.42f;
        vue.distance = Mathf.SmoothDamp(vue.distance, voulue.distance, ref vitesseVue.distance, duree, float.PositiveInfinity, dt);
        vue.hauteur = Mathf.SmoothDamp(vue.hauteur, voulue.hauteur, ref vitesseVue.hauteur, duree, float.PositiveInfinity, dt);
        vue.decalage = Mathf.SmoothDamp(vue.decalage, voulue.decalage, ref vitesseVue.decalage, duree, float.PositiveInfinity, dt);
        vue.champ = Mathf.SmoothDamp(vue.champ, voulue.champ, ref vitesseVue.champ, duree, float.PositiveInfinity, dt);
    }

    // Largeur entre les murs, ici et 2 m plus loin : la plus petite des deux
    private float LargeurLibre()
    {
        Vector3 ici = target.CameraFollowPoint + Vector3.up * 1.2f;
        Vector3 sens = moteur.VitesseSol > 0.3f ? moteur.Vitesse.normalized : target.transform.forward;
        float largeur = Largeur(ici, sens);
        float avance = Reglages.avanceRuelle;
        if (moteur.VitesseSol > 0.3f && !Physics.Raycast(ici, sens, avance, collisionLayers, QueryTriggerInteraction.Ignore))
            largeur = Mathf.Min(largeur, Largeur(ici + sens * avance, sens));
        return largeur;
    }

    private float Largeur(Vector3 point, Vector3 sens)
    {
        Vector3 cote = Vector3.Cross(Vector3.up, sens).normalized;
        float max = Reglages.largeurRuelle;
        return Mur(point, cote, max) + Mur(point, -cote, max);
    }

    private float Mur(Vector3 point, Vector3 cote, float max) =>
        Obstacle(point, 0.05f, cote, max, out float d, null) ? d + 0.05f : max;

    // ------------------------------------------------------------------
    // Petits mouvements
    // ------------------------------------------------------------------

    private void ViePropre(float dt)
    {
        var r = Reglages;
        // Réception : descend d'un coup, puis remonte
        reception = 0f;
        if (forceReception > 0f)
        {
            tempsReception += dt;
            float t = tempsReception / Mathf.Max(0.05f, r.dureeReception);
            if (t >= 1f) forceReception = 0f;
            else reception = -forceReception * (t < 0.25f ? Mathf.SmoothStep(0f, 1f, t / 0.25f) : Mathf.SmoothStep(1f, 0f, (t - 0.25f) / 0.75f));
        }
        // Sprint : léger balancement au rythme des pas (deux pas par foulée)
        float force = moteur.Allure == Allure.Sprint && moteur.AuSol ? Mathf.Clamp01(moteur.VitesseSol / moteur.Reglages.sprint.vitesse) : 0f;
        pasSprint += dt * Mathf.PI * 2f * 1.55f;
        balancement = Mathf.Lerp(balancement, force, 1f - Mathf.Exp(-8f * dt));
        // Au bord du vide, en marchant : elle s'élève pour montrer le bas
        bool bord = moteur.AuSol && (moteur.Allure == Allure.Marche || moteur.Allure == Allure.Immobile) && !moteur.EstAccroupi && moteur.enabled && VideProche();
        elevation = Mathf.SmoothDamp(elevation, bord ? r.elevationBord : 0f, ref vitesseElevation, 0.2f, float.PositiveInfinity, dt);
    }

    private bool VideProche()
    {
        Vector3 pieds = target.transform.position + Vector3.up * 0.4f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 d = Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward;
            if (moteur.Rayon(pieds, d, 1f, out _)) continue; // un mur, pas un vide
            if (!moteur.Rayon(pieds + d, Vector3.down, 1.9f, out _)) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Position
    // ------------------------------------------------------------------

    private void Placer(float dt)
    {
        var r = Reglages;
        bool auSol = target.CameraFollowOverride != null;
        Vector3 cible = target.CameraFollowPoint;
        if ((cible - suivi).sqrMagnitude > 9f) { suivi = cible; vitesseSuivi = Vector3.zero; } // téléportation
        float lisse = auSol ? r.retardCorpsAuSol : r.retardHorizontal, lisseV = auSol ? r.retardCorpsAuSol : r.retardVertical;
        if (Situation == SituationCamera.SousLEau) { lisse *= 1.7f; lisseV *= 1.7f; } // un peu plus lente sous l'eau
        suivi.x = Mathf.SmoothDamp(suivi.x, cible.x, ref vitesseSuivi.x, lisse, float.PositiveInfinity, dt);
        suivi.z = Mathf.SmoothDamp(suivi.z, cible.z, ref vitesseSuivi.z, lisse, float.PositiveInfinity, dt);
        suivi.y = Mathf.SmoothDamp(suivi.y, cible.y, ref vitesseSuivi.y, lisseV, float.PositiveInfinity, dt);
        if (!auSol) suivi.y = Mathf.Clamp(suivi.y, cible.y - 0.6f, cible.y + 0.6f); // une longue chute ne la laisse pas derrière

        // La vue de visée se mélange avec la progression de l'arme, pas avec un ressort
        float visee = Mathf.SmoothStep(0f, 1f, viseeProgression);
        var but = r.enVisee;
        if (moteur.EstAccroupi) but.hauteur = r.accroupi.hauteur + 0.05f;
        if (HauteurImposee > 0f) but.hauteur = HauteurImposee;
        var v = ReglagesCamera.Ligne.Melange(vue, but, visee);

        float vie = r.mouvements;
        Quaternion rotation = transform.rotation;
        Vector3 droite = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 corps = cible + Vector3.up * Mathf.Min(v.hauteur, Mathf.Max(0.3f, target.CurrentHeight - r.rayon - 0.02f));
        Vector3 tete = suivi + Vector3.up * v.hauteur;
        // Du vrai corps au point suivi (qui a un peu de retard) : le chemin doit être libre
        tete = Avancer(corps, tete, r.rayon);

        ChoisirEpaule(tete, droite, v.decalage, dt);
        Vector3 pivot = Avancer(tete, tete + droite * (epaule * v.decalage), r.rayon);

        Vector3 arriere = -(rotation * Vector3.forward);
        float libre = Obstacle(pivot, r.rayon, arriere, v.distance, out float d, tete) ? d : v.distance;
        if (libre < distance)
        {
            distance = libre; // un mur : elle se rapproche immédiatement
            if (libre < v.distance - 0.02f) placeLibreDepuis = 0f;
        }
        else
        {
            placeLibreDepuis += dt;
            // Changement de vue normal, ou recul après un mur : dans ce cas elle attend, pour ne pas faire l'accordéon devant des poteaux
            bool gene = distance < v.distance - 0.25f;
            if (!gene) distance = Mathf.MoveTowards(distance, libre, Mathf.Max(r.vitesseRecul, 12f * (libre - distance)) * dt);
            else if (placeLibreDepuis >= r.attenteAvantRecul)
                distance = Mathf.MoveTowards(distance, Mathf.Max(distance, PlaceBientot(pivot, arriere, libre)), r.vitesseRecul * dt);
        }

        Vector3 extras = Vector3.up * ((elevation + reception) * vie)
                         + (Vector3.up * (Mathf.Sin(pasSprint * 2f) * r.balancement) + rotation * Vector3.right * (Mathf.Sin(pasSprint) * r.balancement * 0.6f)) * (balancement * vie);
        Vector3 position = pivot + arriere * distance;
        transform.position = HorsDeLaSurface(Avancer(position, position + extras, 0.1f), dt);

        cam.fieldOfView = v.champ;
        Effacer(Vector3.Distance(transform.position, corps));
    }

    private Nage nage;
    private float decalageEau;

    // La surface de l'eau ne coupe jamais l'image en deux : la caméra est nettement au-dessus, ou nettement en dessous
    private Vector3 HorsDeLaSurface(Vector3 p, float dt)
    {
        const float marge = 0.16f;
        if (nage == null && !target.TryGetComponent(out nage)) return p;
        var eau = ZoneEau.Au(p, 5f); // cherchée d'assez haut : il peut être sous l'eau et elle encore loin au-dessus
        float voulu = 0f;
        if (eau != null)
        {
            bool dessous = nage.TeteSousLEau && target.CameraFollowOverride == null;
            voulu = dessous ? Mathf.Min(0f, eau.Surface - marge - p.y) : Mathf.Max(0f, eau.Surface + marge - p.y);
        }
        // Sortir la tête de l'eau fait passer la caméra de l'autre côté en deux ou trois images
        decalageEau = Mathf.MoveTowards(decalageEau, voulu, Mathf.Clamp(Mathf.Abs(voulu - decalageEau) * 14f, 1.5f, 12f) * dt);
        if (Mathf.Abs(decalageEau) < 0.0005f) return p;
        Vector3 q = Avancer(p, p + Vector3.up * decalageEau, 0.1f);
        if (eau != null && Mathf.Abs(q.y - eau.Surface) < 0.07f) q.y = eau.Surface + (voulu >= 0f ? 0.07f : -0.07f);
        return q;
    }

    // Place qu'il y aura pendant la seconde qui vient, si le personnage continue tout droit : un autre poteau arrive peut-être
    private float PlaceBientot(Vector3 pivot, Vector3 arriere, float libre)
    {
        if (moteur.VitesseSol < 0.3f) return libre;
        for (int i = 1; i <= 5; i++)
            if (Obstacle(pivot + moteur.Vitesse * (i * 0.25f), Reglages.rayon, arriere, libre, out float d, null)) libre = d;
        return libre;
    }

    // Avance de a vers b et s'arrête juste avant un mur
    private Vector3 Avancer(Vector3 a, Vector3 b, float rayon)
    {
        Vector3 trajet = b - a;
        float longueur = trajet.magnitude;
        if (longueur < 0.0001f) return b;
        return Obstacle(a, rayon, trajet / longueur, longueur, out float d, null) ? a + trajet / longueur * Mathf.Max(0f, d - 0.02f) : b;
    }

    // Mur du côté de l'épaule : la caméra change de côté toute seule, et ne revient qu'après une seconde de place libre
    private void ChoisirEpaule(Vector3 tete, Vector3 droite, float decalage, float dt)
    {
        var r = Reglages;
        int voulue = EpauleImposee != 0 ? EpauleImposee : epauleChoisie;
        if (EpauleImposee == 0 && decalage > 0.2f)
        {
            float besoin = decalage + 0.1f;
            bool gene = Obstacle(tete, r.rayon, droite * voulue, besoin, out _, null)
                        || Obstacle(tete + droite * (voulue * decalage * 0.9f), r.rayon * 0.9f, -(transform.rotation * Vector3.forward), 0.6f, out _, null);
            bool autreLibre = !Obstacle(tete, r.rayon, droite * -voulue, besoin, out _, null);
            if (gene && autreLibre) epauleLibreDepuis = 0f;
            else epauleLibreDepuis += dt;
            if (epauleLibreDepuis < r.attenteEpaule) voulue = -voulue;
        }
        else epauleLibreDepuis = float.PositiveInfinity;
        epaule = Mathf.SmoothDamp(epaule, voulue, ref vitesseEpaule, r.dureeEpaule * 0.3f, float.PositiveInfinity, dt);
    }

    // Premier vrai mur. Les passants et les petits objets ne bloquent pas la caméra : ils deviennent transparents.
    private bool Obstacle(Vector3 origine, float rayon, Vector3 direction, float longueur, out float libre, Vector3? devant)
    {
        int n = Physics.SphereCastNonAlloc(origine, rayon, direction, touches, longueur, collisionLayers, QueryTriggerInteraction.Ignore);
        libre = longueur;
        bool bloque = false;
        for (int i = 0; i < n; i++)
        {
            var h = touches[i];
            if (h.collider.transform.IsChildOf(target.transform)) continue;
            if (Negligeable(h.collider, out var racine))
            {
                if (devant.HasValue && racine != null && h.distance > 0f && h.distance < distance) Transparence.De(racine).Demander(0.25f);
                continue;
            }
            if (h.distance <= 0f || h.distance >= libre) continue;
            libre = h.distance;
            bloque = true;
        }
        return bloque;
    }

    private static bool Negligeable(Collider c, out GameObject racine)
    {
        var vivant = c.GetComponentInParent<ICibleVivante>() as Component;
        if (vivant != null) { racine = vivant.gameObject; return true; }
        racine = c.gameObject;
        if (c is TerrainCollider) return false;
        Vector3 t = c.bounds.size;
        float grand = Mathf.Max(t.x, t.y, t.z), petit = Mathf.Min(t.x, t.y, t.z), milieu = t.x + t.y + t.z - grand - petit;
        return grand < 0.7f || milieu < 0.07f; // petit objet, ou fil
    }

    // Trop près, le personnage s'efface au lieu de remplir l'écran
    private void Effacer(float ecart)
    {
        float opacite = Mathf.InverseLerp(Reglages.finTransparence, Reglages.debutTransparence, ecart);
        if (opacite >= 1f && !target.TryGetComponent<Transparence>(out _)) return;
        Transparence.De(target.gameObject).Imposer(opacite);
    }
}
