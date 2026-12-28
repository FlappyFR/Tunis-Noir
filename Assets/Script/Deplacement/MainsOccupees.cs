using UnityEngine;

/// <summary>
/// Les mains dans les poches, au téléphone, avec un café (docs/DEPLACEMENT.md, partie 13). À l'arrêt depuis longtemps, il met parfois les mains dans les poches tout seul.
/// Dès qu'il court, saute, sort une arme ou fait un autre geste, ses mains se libèrent.
/// </summary>
[DefaultExecutionOrder(57)] // avant MainsIK
[RequireComponent(typeof(MainsIK), typeof(Squelette), typeof(MoteurDeplacement))]
[DisallowMultipleComponent]
public class MainsOccupees : MonoBehaviour
{
    public enum Occupation { Aucune, Poches, Telephone, Cafe }

    [Tooltip("Il met les mains dans les poches après ce temps sans bouger, en secondes (au hasard entre les deux).")] [SerializeField] private Vector2 avantLesPoches = new Vector2(18f, 32f);
    [Tooltip("Plus vite que cela, il sort les mains de ses poches.")] [SerializeField] private float vitesseMaximum = 2.2f;

    public Occupation Actuelle { get; private set; }
    /// <summary>Les mains sont dans les poches parce qu'il attend, pas parce qu'on l'a demandé.</summary>
    public bool DeLuiMeme { get; private set; }

    private MainsIK mains;
    private Squelette corps;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private InventaireArmes inventaire;
    private Equilibre equilibre;
    private AnimationCorps animations;
    private Nage nage;
    private Sante sante;
    private GameObject objet;
    private float arretDepuis, seuil;

    private void Awake()
    {
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        animations = GetComponent<AnimationCorps>();
        seuil = Random.Range(avantLesPoches.x, avantLesPoches.y);
    }

    private void Start()
    {
        if (!TryGetComponent<ObjetTenu>(out _)) gameObject.AddComponent<ObjetTenu>();
        inventaire = GetComponent<InventaireArmes>();
        equilibre = GetComponent<Equilibre>();
        nage = GetComponent<Nage>();
        sante = GetComponent<Sante>();
    }

    private void OnDisable() => Liberer();

    /// <summary>Occupe les mains. Refusé si elles servent déjà (arme, geste). prefab : l'objet tenu ; vide = un objet simple.</summary>
    public bool Occuper(Occupation o, GameObject prefab = null)
    {
        Liberer();
        if (o == Occupation.Aucune) return true;
        if (!Libre || !corps.Valide) return false;
        Actuelle = o;
        if (o != Occupation.Poches) Tenir(prefab);
        return true;
    }

    public void Liberer()
    {
        Actuelle = Occupation.Aucune;
        DeLuiMeme = false;
        if (objet != null) Destroy(objet);
        objet = null;
    }

    private Parapluie parapluie;
    private bool Libre => !((parapluie != null || TryGetComponent(out parapluie)) && parapluie.EnMain) && moteur.enabled && !moteur.Pilote && moteur.AuSol && !moteur.EstAccroupi && etats.Corps == null && etats.Haut == null && etats.HautLibre && moteur.VitesseSol < vitesseMaximum && moteur.FaceVers == Vector3.zero
                          && (inventaire == null || (inventaire.CaseEnMain == 0 && inventaire.CaseVoulue == 0)) && (nage == null || nage.Profondeur < 0.8f) && (equilibre == null || equilibre.Vide == Vector3.zero);

    private void Update()
    {
        if (Actuelle != Occupation.Aucune)
        {
            if (!Libre || (DeLuiMeme && sante != null && sante.SegmentsNonVides <= 1)) Liberer();
            return;
        }
        bool attend = Libre && moteur.VitesseSol < 0.02f && animations.AttenteEnCours == Geste.Attente && (sante == null || sante.SegmentsNonVides > 1);
        arretDepuis = attend || (Libre && moteur.VitesseSol < 0.02f) ? arretDepuis + Time.deltaTime : 0f;
        if (!attend || arretDepuis < seuil) return;
        arretDepuis = 0f;
        seuil = Random.Range(avantLesPoches.x, avantLesPoches.y);
        if (Occuper(Occupation.Poches)) DeLuiMeme = true;
    }

    private void LateUpdate()
    {
        if (Actuelle == Occupation.Aucune || !corps.Valide || !corps.Animator.enabled) return;
        switch (Actuelle)
        {
            case Occupation.Poches:
                for (int c = 0; c < 2; c++)
                {
                    float s = c == 0 ? -1f : 1f;
                    mains.Reserver(c);
                    // La paume glisse contre la cuisse, les doigts vers le bas : la main disparaît à moitié dans la poche
                    mains.PoserSurLeCorps(c, corps.Bassin, new Vector3(0.137f * s, -0.075f, 0.055f), new Vector3(0.93f * s, 0.1f, 0.34f), new Vector3(-0.16f * s, -1f, 0.16f), 1f, 0.55f);
                }
                break;
            case Occupation.Telephone:
                mains.Reserver(1);
                mains.PoserSurLeCorps(1, corps.Tete, new Vector3(0.098f, 0.035f, 0.02f), new Vector3(1f, 0f, 0.12f), new Vector3(0f, 1f, -0.28f), 1f, 0.5f);
                break;
            case Occupation.Cafe:
                mains.Reserver(1);
                // L'avant-bras à l'horizontale ; le gobelet reste droit
                Vector3 p = corps.Bras[1].haut.position + transform.forward * 0.27f - transform.right * 0.02f + Vector3.down * 0.27f;
                mains.Poser(1, p, transform.right, transform.forward * 0.9f - transform.right * 0.42f, 1f, 0.45f, Doigts.Pommeau);
                break;
        }
    }

    /// <summary>Appelé par ObjetTenu, une fois la main en place.</summary>
    internal void PlacerLObjet()
    {
        if (objet == null || !corps.Valide) return;
        var main = corps.Bras[1].bas;
        var doigts = corps.Doigts[1];
        Vector3 vers = main.rotation * doigts.Repere * Vector3.forward, pouce = main.rotation * doigts.Repere * Vector3.up, paume = Vector3.Cross(vers, pouce);
        if (Vector3.Dot(paume, Actuelle == Occupation.Telephone ? -transform.right : -transform.right) < 0f) paume = -paume;
        objet.SetActive(mains.Mains[1].Poids > 0.35f);
        objet.transform.SetPositionAndRotation(main.position + vers * 0.095f + paume * (Actuelle == Occupation.Cafe ? 0.045f : 0.022f), Actuelle == Occupation.Cafe ? Quaternion.LookRotation(transform.forward) : Quaternion.LookRotation(paume, vers));
    }

    private void Tenir(GameObject prefab)
    {
        if (prefab != null) { objet = Instantiate(prefab); return; }
        objet = GameObject.CreatePrimitive(Actuelle == Occupation.Cafe ? PrimitiveType.Cylinder : PrimitiveType.Cube);
        objet.name = Actuelle == Occupation.Cafe ? "Café" : "Téléphone";
        Destroy(objet.GetComponent<Collider>());
        objet.transform.localScale = Actuelle == Occupation.Cafe ? new Vector3(0.075f, 0.048f, 0.075f) : new Vector3(0.071f, 0.146f, 0.008f);
        objet.GetComponent<Renderer>().material.color = Actuelle == Occupation.Cafe ? new Color(0.86f, 0.83f, 0.77f) : new Color(0.03f, 0.03f, 0.035f);
    }
}
