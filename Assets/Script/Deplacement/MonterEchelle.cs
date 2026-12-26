using UnityEngine;

/// <summary>
/// À l'échelle (docs/DEPLACEMENT.md, partie 4) : 1 m/s, une main et le pied opposé à la fois, toujours sur de vrais barreaux.
/// Avant : monter. Arrière : descendre. Arrière + sprint : se laisser glisser. S'accroupir ou B : lâcher. En haut, il passe sur le toit tout seul.
/// </summary>
[DefaultExecutionOrder(59)] // après l'animation, avant MainsIK
[RequireComponent(typeof(GestionnaireEtats), typeof(MainsIK))]
[DisallowMultipleComponent]
public class MonterEchelle : MonoBehaviour
{
    [SerializeField] private float vitesse = 1f, vitesseGlisse = 3.2f;
    [Tooltip("Distance entre le corps et les barreaux.")] [SerializeField] private float distance = 0.42f;

    public bool EnCours => etat.EnCours;
    public bool SeLaisseGlisser { get; private set; }
    public Echelle Actuelle => echelle;

    private MoteurDeplacement moteur;
    private GestionnaireEtats etats;
    private CommandesJoueur commandes;
    private AnimationCorps corps;
    private Squelette squelette;
    private MainsIK mains;
    private DetecteurObstacle detecteur;
    private Grimper grimper;
    private Saut saut;
    private Etat etat;
    private Echelle echelle;
    private float v, poids;
    private bool passe, attendre;
    private ThirdPersonController personnage;

    /// <summary>Barreau visé par chaque main puis chaque pied, dans le monde (tests).</summary>
    public readonly Vector3[] Prises = new Vector3[4];
    /// <summary>Ce membre est en train de changer de barreau.</summary>
    public readonly bool[] Change = new bool[4];

    private void Awake()
    {
        moteur = GetComponent<MoteurDeplacement>();
        etats = GetComponent<GestionnaireEtats>();
        commandes = GetComponent<CommandesJoueur>();
        corps = GetComponent<AnimationCorps>();
        squelette = GetComponent<Squelette>();
        mains = GetComponent<MainsIK>();
        detecteur = GetComponent<DetecteurObstacle>();
        grimper = GetComponent<Grimper>();
        saut = GetComponent<Saut>();
        personnage = GetComponent<ThirdPersonController>();
        etat = new Etat("À l'échelle", Priorites.Suspendu) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(0f, 0.6f, 1f, 0f), Fin = Finir };
    }

    /// <summary>Touche de saut face à une échelle.</summary>
    public bool Demander(Vector3 vers)
    {
        var e = Echelle.Proche(transform.position, vers, 1f);
        return e != null && Commencer(e);
    }

    /// <summary>Prend l'échelle là où il est (du bas, ou suspendu en haut).</summary>
    /// <param name="duHaut">Il arrive du toit : tant que le joueur n'a pas relâché le stick, « avancer » ne le fait pas remonter.</param>
    public bool Commencer(Echelle e, bool duHaut = false)
    {
        if (!etats.Demander(etat)) return false;
        attendre = duHaut;
        echelle = e;
        v = 0f;
        passe = false;
        saut.Oublier();
        moteur.QuitterLeSol();
        moteur.Souffle.ParSeconde = 0f;
        corps.Jouer(Geste.EchelleMonter, 0.25f, 0f, 0f);
        return true;
    }

    public void Lacher() { if (etat.EnCours) etats.Terminer(etat); }

    private void Finir(bool interrompu)
    {
        SeLaisseGlisser = false;
        if (interrompu) return;
        if (passe) return;
        // Au ras du sol, il pose le pied. Sinon, il tombe.
        if (moteur.Rayon(transform.position + Vector3.up * 0.3f, Vector3.down, 0.55f, out var sol)) { transform.position = new Vector3(transform.position.x, sol.point.y, transform.position.z); moteur.SePoser(); }
        else moteur.QuitterLeSol();
        corps.FinirLeGeste(0.25f);
    }

    private void Update()
    {
        if (!etat.EnCours) return;
        float dt = Time.deltaTime, voulu = 0f;
        Vector3 d = moteur.DirectionVoulue;
        // Le joueur : haut du stick = monter, où que regarde la caméra. Un PNJ : vers le mur = monter.
        if (commandes != null && commandes.isActiveAndEnabled) voulu = commandes.Stick.y;
        else if (d.sqrMagnitude > 0.01f) voulu = Vector3.Dot(d.normalized, -echelle.Normale);
        voulu = Mathf.Abs(voulu) > 0.35f ? Mathf.Sign(voulu) : 0f;
        if (voulu <= 0f) attendre = false;
        if (attendre) voulu = 0f;
        if (personnage != null && personnage.CameraPied != null) personnage.CameraPied.ResterDevant(echelle.Normale);
        SeLaisseGlisser = voulu < 0f && moteur.AllureVoulue == Allure.Sprint;
        float cible = SeLaisseGlisser ? -vitesseGlisse : voulu * vitesse;
        v = Mathf.MoveTowards(v, cible, (SeLaisseGlisser ? 12f : 5f) * dt);
        Vector3 p = transform.position, but = echelle.A(p.y + v * dt) + echelle.Normale * distance;

        // En haut : il passe sur le toit
        bool auBout = p.y >= echelle.Haut - 1.07f; // l'échelle s'arrête sous le toit : il finit à la force des bras
        if (v > 0f && detecteur.Mesurer(-echelle.Normale, 1.1f, out var b) && b.hauteur <= (auBout ? 1.6f : 1.02f) && b.hauteur > 0.35f && b.accroupi)
        {
            passe = true;
            etats.Terminer(etat);
            passe = false;
            if (!grimper.Monter(b, Geste.SeHisser, 1.1f)) { moteur.QuitterLeSol(); corps.FinirLeGeste(0.2f); }
            return;
        }
        // Les mains n'ont plus de barreau au-dessus
        but.y = Mathf.Min(but.y, echelle.Haut - 1.05f);
        // En bas : il descend de l'échelle
        if (v <= 0f && moteur.Rayon(new Vector3(p.x, p.y + 0.4f, p.z), Vector3.down, 0.42f, out var sol))
        {
            if (voulu < 0f) { transform.position = new Vector3(p.x, sol.point.y, p.z); etats.Terminer(etat); return; }
            but.y = Mathf.Max(but.y, sol.point.y);
        }
        Vector3 cote = Vector3.MoveTowards(new Vector3(p.x, 0f, p.z), new Vector3(but.x, 0f, but.z), 2.5f * dt);
        transform.SetPositionAndRotation(new Vector3(cote.x, but.y, cote.z), Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(-echelle.Normale), 400f * dt));
        if (corps.GesteEnCours == Geste.EchelleMonter) corps.TempsDuGeste = Mathf.Repeat((transform.position.y - echelle.Bas) / (2f * echelle.espacement), 1f) * corps.DureeDuGeste;
    }

    private void LateUpdate()
    {
        poids = Mathf.MoveTowards(poids, etat.EnCours ? 1f : 0f, Time.deltaTime / 0.2f);
        if (!etat.EnCours || !squelette.Valide) return;
        float y = transform.position.y, tour = 2f * echelle.espacement;
        Vector3 n = echelle.Normale, droite = Vector3.Cross(Vector3.up, -n);
        for (int i = 0; i < 4; i++)
        {
            bool main = i < 2;
            int c = i % 2;
            // La main et le pied opposé avancent ensemble, chacun son tour
            float retard = (c == 0) == main ? 0f : 0.5f;
            float haut = main ? 1.42f : 0.34f, s = (y - echelle.Bas - echelle.premier + haut) / tour + retard, tourPlein = Mathf.Floor(s), f = s - tourPlein;
            // Il garde son barreau 62 % du temps, puis passe deux barreaux plus haut
            float passage = Mathf.InverseLerp(0.62f, 1f, f);
            Change[i] = passage > 0f && passage < 1f && Mathf.Abs(v) > 0.05f;
            float barreau = (tourPlein - retard + Mathf.SmoothStep(0f, 1f, passage)) * 2f + (main ? 1f : 0f);
            float plafond = echelle.Barreaux - 1, h = echelle.Bas + echelle.premier + Mathf.Clamp(barreau, 0f, plafond) * echelle.espacement;
            float recul = SeLaisseGlisser ? 0f : Mathf.Sin(passage * Mathf.PI) * (main ? 0.05f : 0.07f);
            Vector3 cote = droite * ((c == 0 ? -1f : 1f) * (SeLaisseGlisser ? echelle.largeur * 0.5f : main ? 0.15f : 0.1f));
            if (SeLaisseGlisser) h = y + (main ? 1.45f : 0.08f); // mains et pieds glissent le long des montants
            Vector3 point = echelle.A(h) + cote + n * recul;
            Prises[i] = point;
            if (main) mains.Poser(c, point + n * 0.02f + Vector3.up * 0.015f, n * 0.75f + Vector3.up * 0.65f, Vector3.up - n * 0.4f, 1f, 0.12f, Doigts.Volant);
            else
            {
                var j = squelette.Jambes[c];
                // L'avant du pied sur le barreau
                Quaternion r = j.bas.rotation;
                Vector3 semelle = Vector3.Lerp(j.bas.position, j.pointe.position, 0.75f) - Vector3.up * 0.045f, voulue = Vector3.Lerp(j.bas.position, j.bas.position + (point + Vector3.up * 0.015f) - semelle, poids);
                Squelette.DeuxOs(j, voulue, transform.forward);
                j.bas.rotation = r;
            }
        }
    }
}
