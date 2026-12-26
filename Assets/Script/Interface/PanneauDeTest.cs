using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Panneau de test, touche F1 : valeurs exactes de la santé et de l'arme, avec des boutons.
/// C'est le seul endroit où des chiffres de vie apparaissent. Pendant qu'il est ouvert, la souris est libre
/// (on peut se déplacer, pas tirer). À retirer du personnage pour la version finale du jeu.
/// </summary>
[RequireComponent(typeof(Sante))]
[DisallowMultipleComponent]
public class PanneauDeTest : MonoBehaviour
{
    private Sante sante;
    private SoinsJoueur soins;
    private ArmeAFeu arme;
    private PostureTir posture;
    private BloomEtRecul bloom;
    private EffetsSante effets;
    private BarreDeVie barre;
    private InputAction ouvrir;
    private RectTransform racine;
    private Text texte;
    private EventSystem evenements;
    private bool evenementsCrees;
    private float prochaineEcriture;

    public bool Ouvert { get; private set; }

    private void Awake()
    {
        sante = GetComponent<Sante>();
        ouvrir = new InputAction("PanneauDeTest", InputActionType.Button, "<Keyboard>/f1");
    }

    private void Start()
    {
        soins = GetComponent<SoinsJoueur>();
        arme = GetComponent<ArmeAFeu>();
        posture = GetComponent<PostureTir>();
        bloom = GetComponent<BloomEtRecul>();
        effets = GetComponent<EffetsSante>();
        barre = GetComponent<BarreDeVie>();
    }

    private void OnEnable() => ouvrir.Enable();
    private void OnDisable()
    {
        ouvrir.Disable();
        Basculer(false);
    }
    private void OnDestroy()
    {
        ouvrir.Dispose();
        if (racine != null) Destroy(racine.gameObject);
        if (evenementsCrees && evenements != null) Destroy(evenements.gameObject);
    }

    public void Basculer(bool vrai)
    {
        if (Ouvert == vrai) return;
        Ouvert = vrai;
        if (vrai && racine == null) Construire();
        if (racine != null) racine.gameObject.SetActive(vrai);
        GameCursor.SourisLibre = vrai;
        prochaineEcriture = 0f;
    }

    private void Update()
    {
        if (ouvrir.WasPressedThisFrame()) Basculer(!Ouvert);
        if (!Ouvert || Time.unscaledTime < prochaineEcriture) return;
        prochaineEcriture = Time.unscaledTime + 0.1f; // dix fois par seconde suffisent pour lire
        Ecrire();
    }

    private void Ecrire()
    {
        var t = new System.Text.StringBuilder();
        t.AppendLine("<b>SANTÉ</b>");
        t.AppendLine($"Points de vie : <b>{sante.PointsDeVie:0.00}</b> / {sante.Maximum:0}");
        t.AppendLine($"Plafond : {sante.Plafond:0.##}     Segments : {sante.SegmentsNonVides} / {sante.NombreDeSegments}");
        t.AppendLine("Remplissage : " + (sante.EstHorsDeCombat ? "hors de combat" : sante.SeRemplitEnCeMoment ? "en cours"
            : sante.PointsDeVie >= sante.Plafond ? "au plafond" : $"dans {sante.TempsAvantRemplissage:0.0} s"));
        string bandage = sante.PoseUnBandage ? $"pose {sante.ProgressionBandage * 100f:0} %" : soins != null ? $"{soins.Bandages} restant(s)" : "-";
        t.AppendLine($"Bandage : {bandage}     Critique : {(sante.EstCritique ? "oui" : "non")}");
        t.AppendLine();
        t.AppendLine("<b>ARME</b>");
        if (arme == null || !arme.AUneArme) t.AppendLine("Mains nues\n\n\n");
        else
        {
            string p = posture.Actuelle switch { Posture.AuRepos => "au repos", Posture.AuJuge => "au jugé", _ => "en visée" };
            t.AppendLine($"{arme.Fiche.Nom} : {arme.Etat.balles} / {arme.Etat.reserve}{(arme.Etat.enrayee ? "  ENRAYÉE" : "")}");
            t.AppendLine($"Posture : {p}   ({posture.Mouvement})   vitesse {posture.MultiplicateurVitesse * 100f:0.0} %");
            t.AppendLine($"Bloom : {bloom.BloomActuel:0.000}°   recul : {bloom.Recul.x:0.00}°");
            t.AppendLine($"Repos dans : {Mathf.Max(0f, posture.Reglages.reposSansTirer - posture.TempsSansTirer):0.0} s" +
                         $"  (en marchant {Mathf.Max(0f, posture.Reglages.reposEnMarchant - posture.TempsDeMarche):0.0} s)");
        }
        var tir = arme != null ? arme.DernierTir : default;
        if (tir.moment > 0)
        {
            string cible = tir.touche == null ? "perdue" : tir.sante != null ? $"{tir.sante.name}, {(tir.zone == ZoneTouchee.Tete ? "tête" : "corps")}" : tir.touche.name;
            t.AppendLine($"Dernière balle : {cible} à {tir.distance:0.0} m" +
                         (tir.sante != null ? $"\n   {tir.degats:0.00} de dégâts, il lui reste {tir.sante.PointsDeVie:0.00}" : ""));
        }
        texte.text = t.ToString();
    }

    private void Construire()
    {
        // Les boutons ont besoin d'un EventSystem ; on en crée un seulement si la scène n'en a pas
        evenements = EventSystem.current != null ? EventSystem.current : FindAnyObjectByType<EventSystem>();
        if (evenements == null)
        {
            evenements = new GameObject("EventSystem (panneau de test)").AddComponent<EventSystem>();
            evenements.gameObject.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            evenementsCrees = true;
        }
        if (!InterfaceJeu.Canvas.TryGetComponent<GraphicRaycaster>(out _)) InterfaceJeu.Canvas.gameObject.AddComponent<GraphicRaycaster>();

        var haut = new Vector2(0f, 1f);
        var fond = InterfaceJeu.Rectangle("Panneau de test", InterfaceJeu.Racine, haut, new Vector2(32f, -32f), new Vector2(470f, 590f), new Color(0.05f, 0.05f, 0.055f, 0.86f));
        racine = fond.rectTransform;
        texte = InterfaceJeu.Texte("Valeurs", racine, haut, new Vector2(20f, -16f), new Vector2(430f, 340f), 19, TextAnchor.UpperLeft, new Color(0.95f, 0.93f, 0.89f));

        string[] noms = { "Perdre 10", "Perdre 18,49", "Perdre 100", "Poser un bandage", "Pharmacie (+50)", "Infirmier (tout)",
                          "Tout remettre à neuf", "Munitions pleines", "Secousse et bords", "Barre toujours visible" };
        UnityEngine.Events.UnityAction[] actions =
        {
            () => sante.RecevoirDegats(10f),
            () => sante.RecevoirDegats(18.49f),
            () => sante.RecevoirDegats(100f),
            () => { if (soins != null) soins.PoserUnBandage(); else sante.PoserUnBandage(); },
            () => sante.SoignerPharmacie(),
            () => sante.SoignerInfirmier(),
            () => { sante.RemettreANeuf(); if (soins != null) soins.Bandages = 3; },
            () => { if (arme != null) arme.RemplirLesMunitions(); },
            () => { if (effets != null) effets.SecoussesActives = !effets.SecoussesActives; },
            () => { if (barre != null) barre.ToujoursVisible = !barre.ToujoursVisible; },
        };
        for (int i = 0; i < noms.Length; i++)
        {
            var position = new Vector2(20f + (i % 2) * 220f, -364f - (i / 2) * 43f);
            var image = InterfaceJeu.Rectangle(noms[i], racine, haut, position, new Vector2(210f, 36f), new Color(0.22f, 0.22f, 0.23f, 1f));
            image.raycastTarget = true;
            var bouton = image.gameObject.AddComponent<Button>();
            var couleurs = bouton.colors;
            couleurs.highlightedColor = new Color(1.5f, 1.4f, 1.2f, 1f);
            couleurs.colorMultiplier = 1.4f;
            bouton.colors = couleurs;
            var navigation = bouton.navigation;
            navigation.mode = Navigation.Mode.None; // Espace ou Entrée ne doivent pas rejouer le dernier bouton
            bouton.navigation = navigation;
            bouton.onClick.AddListener(actions[i]);
            var nom = InterfaceJeu.Texte("Texte", image.transform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 32f), 17, TextAnchor.MiddleCenter, Color.white);
            nom.text = noms[i];
        }
    }
}
