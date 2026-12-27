using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// La version agrandie, en bas à droite : exactement la même image que sur l'objet dans la main. Elle monte quand l'écran s'allume et redescend quand il se range.
/// </summary>
[DefaultExecutionOrder(-22)] // après EcranTelephone
[DisallowMultipleComponent]
public class VueAgrandie : MonoBehaviour
{
    private const float L = 540f, H = 1170f, Bord = 15f, Coque = 9f;

    private Telephone telephone;
    private EcranTelephone ecran;
    private RectTransform racine;
    private CanvasGroup groupe;
    private Image coque;
    private float montee, roule;

    /// <summary>L'image montrée (essais).</summary>
    public Texture Montree { get; private set; }
    /// <summary>0 = cachée, 1 = en place.</summary>
    public float Montee => montee;
    /// <summary>Hauteur, en part de l'écran du joueur.</summary>
    public float Hauteur => racine == null ? 0f : racine.sizeDelta.y * racine.localScale.y / 1080f;
    /// <summary>Le joueur ne veut pas la voir (lampe allumée, jeu en photo).</summary>
    public bool Cachee { get; set; }

    private void Start()
    {
        telephone = GetComponent<Telephone>();
        ecran = GetComponent<EcranTelephone>();
        racine = InterfaceJeu.Cadre("Téléphone agrandi", InterfaceJeu.Racine, new Vector2(1f, 0f), Vector2.zero, new Vector2(L + 2f * (Bord + Coque), H + 2f * (Bord + Coque)));
        groupe = racine.gameObject.AddComponent<CanvasGroup>();
        groupe.interactable = groupe.blocksRaycasts = false;
        Vector2 milieu = new Vector2(0.5f, 0.5f);
        InterfaceJeu.Rectangle("Ombre", racine, milieu, new Vector2(8f, -16f), new Vector2(L + 90f, H + 90f), new Color(0f, 0f, 0f, 0.28f)).sprite = ThemeTelephone.Arrondi(120);
        coque = InterfaceJeu.Rectangle("Coque", racine, milieu, Vector2.zero, new Vector2(L + 2f * (Bord + Coque), H + 2f * (Bord + Coque)), Color.grey);
        coque.sprite = ThemeTelephone.Arrondi(98);
        var noir = InterfaceJeu.Rectangle("Bord", racine, milieu, Vector2.zero, new Vector2(L + 2f * Bord, H + 2f * Bord), Color.black);
        noir.sprite = ThemeTelephone.Arrondi(90);
        foreach (Transform t in racine) if (t.TryGetComponent<Image>(out var i)) i.type = Image.Type.Sliced;
        var image = InterfaceJeu.Cadre("Image", racine, milieu, Vector2.zero, new Vector2(L, H)).gameObject.AddComponent<RawImage>();
        image.texture = Montree = ecran.Image;
        image.material = ReglagesTelephone.ParDefaut.imageOpaque;
        image.raycastTarget = false;
        var objectif = InterfaceJeu.Rectangle("Objectif", racine, milieu, new Vector2(0f, H * 0.5f - 38f), new Vector2(28f, 28f), Color.black);
        objectif.sprite = InterfaceJeu.Rond;
        racine.gameObject.SetActive(false);
    }

    private void OnDestroy() { if (racine != null) Destroy(racine.gameObject); }

    private void LateUpdate()
    {
        bool voir = telephone.Ouvert && telephone.EcranAllume && !Cachee;
        montee = Mathf.MoveTowards(montee, voir ? 1f : 0f, Time.unscaledDeltaTime / (voir ? 0.16f : 0.12f));
        if (racine.gameObject.activeSelf != montee > 0f) racine.gameObject.SetActive(montee > 0f);
        if (montee <= 0f) return;
        var r = EtatTelephone.Actuel.reglages;
        // En roulant, elle laisse voir la route
        roule = Mathf.MoveTowards(roule, telephone.AuVolant.Roule ? 1f : 0f, Time.unscaledDeltaTime / 0.3f);
        float echelle = Mathf.Clamp(r.taille, 50, 80) * 0.01f * 1080f / racine.sizeDelta.y * Mathf.Lerp(1f, ReglagesTelephone.ParDefaut.agrandiEnRoulant, Mathf.SmoothStep(0f, 1f, roule)), k = 1f - Mathf.Pow(1f - montee, 3f);
        racine.localScale = Vector3.one * echelle;
        racine.anchoredPosition = new Vector2(-46f, Mathf.Lerp(-racine.sizeDelta.y * echelle * 0.55f, 40f, k));
        groupe.alpha = Mathf.Clamp01(montee * 1.8f);
        coque.color = ThemeTelephone.Coques[Mathf.Clamp(r.coque, 0, ThemeTelephone.Coques.Length - 1)].couleur;
    }
}
