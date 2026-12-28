using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Prendre un petit objet : la main va le chercher, il suit la main, puis il est rangé. Au sol comme au fond de l'eau.
/// Un PNJ appelle Demander. La touche est celle des armes (E, triangle) : les deux ne se gênent pas, chacun a ses objets.
/// </summary>
[DefaultExecutionOrder(57)] // avec les autres contacts des mains, avant MainsIK
[RequireComponent(typeof(MainsIK), typeof(Squelette))]
[DisallowMultipleComponent]
public class Ramasser : MonoBehaviour
{
    [Tooltip("Distance entre l'épaule et l'objet, en mètres.")] [SerializeField] private float portee = 1.15f;
    [SerializeField] private float aller = 0.32f, retour = 0.4f;

    /// <summary>L'objet est rangé.</summary>
    public event Action<ObjetARamasser> Pris;
    public bool EnCours { get; private set; }
    public int Nombre { get; private set; }

    private MainsIK mains;
    private Squelette corps;
    private Nage nage;
    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private Regard regard;
    private ThirdPersonController personnage;
    private InputAction touche;
    private ObjetARamasser objet;
    private int cote;
    private float debut;
    private bool tenu;

    private void Awake()
    {
        mains = GetComponent<MainsIK>();
        corps = GetComponent<Squelette>();
        nage = GetComponent<Nage>();
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        regard = GetComponent<Regard>();
        personnage = GetComponent<ThirdPersonController>();
        touche = new InputAction("Ramasser un objet", InputActionType.Button);
        touche.AddBinding("<Keyboard>/e");
        touche.AddBinding("<Gamepad>/buttonNorth");
    }

    private void OnEnable() => touche.Enable();
    private void OnDisable() { touche.Disable(); Finir(); }
    private void OnDestroy() => touche.Dispose();

    /// <summary>Un objet est à portée de main : la touche E le prend.</summary>
    public bool APortee => corps.Valide && !EnCours && ObjetARamasser.Proche((corps.Bras[0].haut.position + corps.Bras[1].haut.position) * 0.5f, portee) != null || corps.Valide && !EnCours && ParTerre() != null;

    // Au sol, juste devant ses pieds : trop bas pour le bras seul
    private bool AuxPieds(ObjetARamasser o) { Vector3 d = o.transform.position - transform.position; return d.y is > -0.3f and < 0.6f && new Vector2(d.x, d.z).magnitude < 0.95f; }
    private ObjetARamasser ParTerre() { var o = ObjetARamasser.Proche(transform.position, 1.1f); return o != null && AuxPieds(o) ? o : null; }
    private GesteSocial dos;

    /// <summary>Prend l'objet le plus proche, s'il y en a un à portée de main.</summary>
    public bool Demander()
    {
        if (EnCours || !corps.Valide || !moteur.enabled) return false;
        bool dansLEau = nage != null && nage.EnCours;
        if (!dansLEau && (etats.Corps != null || !etats.HautLibre)) return false;
        Vector3 buste = (corps.Bras[0].haut.position + corps.Bras[1].haut.position) * 0.5f;
        var o = ObjetARamasser.Proche(buste, portee + 0.25f);
        if (o == null && !dansLEau) o = ParTerre();
        if (o == null) return false;
        cote = Vector3.Dot(o.transform.position - buste, transform.right) >= 0f ? 1 : 0;
        bool bas = !dansLEau && AuxPieds(o);
        if (!bas && Vector3.Distance(corps.Bras[cote].haut.position, o.transform.position) > portee) return false;
        if (mains.EstReservee(cote) && !mains.EstReservee(1 - cote)) cote = 1 - cote;
        if (bas) (dos = GesteSocial.De(gameObject)).Penche = 58f; // il se baisse
        (objet, debut, tenu, EnCours) = (o, Time.time, false, true);
        if (regard != null) regard.Attirer(2, o.transform.position, aller);
        return true;
    }

    private void Update()
    {
        if (personnage != null && personnage.CameraPied != null && touche.WasPressedThisFrame()) Demander();
    }

    private void LateUpdate()
    {
        if (!EnCours) return;
        if (objet == null || !corps.Valide) { Finir(); return; }
        float t = Time.time - debut;
        var bras = corps.Bras[cote];
        if (!tenu)
        {
            Vector3 p = objet.transform.position;
            mains.Poser(cote, p + Vector3.up * 0.02f, Vector3.up, transform.forward, 1f, aller * 0.85f, t > aller * 0.8f ? Doigts.Pince : Doigts.Ouverts);
            // Trop loin pour le bras : il se penche (ou, dans l'eau, il descend)
            if (nage != null && nage.EnCours && mains.Mains[cote].Manque > 0.02f) moteur.Pousser(Vector3.ClampMagnitude(p - bras.haut.position, 1f) * (0.6f * Time.deltaTime));
            if (t < aller) return;
            if (Vector3.Distance(mains.Mains[cote].Bout, p) > 0.35f && t < aller + 0.8f) return;
            tenu = true;
            debut = Time.time;
            foreach (var c in objet.GetComponentsInChildren<Collider>()) c.enabled = false;
            objet.transform.SetParent(bras.bas, true);
            return;
        }
        if (t < retour) return;
        Nombre++;
        var pris = objet;
        objet.gameObject.SetActive(false);
        Finir();
        Pris?.Invoke(pris);
    }

    private void Finir()
    {
        if (EnCours && mains != null) mains.Relacher(cote);
        if (dos != null) { dos.Penche = 0f; dos = null; }
        EnCours = tenu = false;
        objet = null;
    }
}
