using System;
using UnityEngine;

/// <summary>
/// Poussé, il pose le pied là où son corps est en train de tomber (docs/REACTIONS_AUX_BALLES.md, partie 4) :
/// point = place du bassin + vitesse × racine(hauteur du bassin / gravité). Trois pas au maximum, sinon il tombe.
/// Donne seulement des cibles à PiedsIK et fait avancer le corps. Sert aussi pour une bousculade.
/// </summary>
[DefaultExecutionOrder(-24)]
[RequireComponent(typeof(CorpsPNJ))]
[DisallowMultipleComponent]
public class Rattrapage : MonoBehaviour
{
    [Tooltip("Durée d'un pas, en secondes.")] [SerializeField] private float dureeDuPas = 0.22f;
    [Tooltip("Hauteur du pied pendant le pas (min, max), en mètres.")] [SerializeField] private Vector2 leve = new Vector2(0.06f, 0.1f);
    [Tooltip("Descente du bassin (min, max), en mètres.")] [SerializeField] private Vector2 descente = new Vector2(0.04f, 0.08f);
    [Tooltip("Gravité du personnage, plus forte que la vraie : ses chutes sont plus nettes.")] [SerializeField] private float gravite = 14f;
    [Tooltip("Il est stable quand le point est à moins de cette distance entre ses pieds.")] [SerializeField] private float stable = 0.1f;
    [Tooltip("Au-delà, aucune jambe n'est assez longue.")] [SerializeField] private float tropLoin = 0.7f;
    [SerializeField] private int pasMaximum = 3;
    [Tooltip("Part de la vitesse qui reste après un pas.")] [Range(0f, 1f)] [SerializeField] private float reste = 0.58f;

    public bool EnCours => etat != null && etat.EnCours;
    /// <summary>Pas déjà faits depuis la dernière poussée.</summary>
    public int Pas { get; private set; }
    /// <summary>Le dernier point calculé, au sol.</summary>
    public Vector3 Point { get; private set; }
    /// <summary>Distance du premier pas depuis le bassin, dans le sens de la poussée (essais).</summary>
    public float PremierPas { get; private set; }
    /// <summary>Plus grand écart entre un pied posé et le vrai sol (essais).</summary>
    public float EcartAuSol { get; private set; }
    /// <summary>Vitesse du bassin, en m/s.</summary>
    public Vector3 Vitesse => vitesse;
    /// <summary>Pourquoi il n'a pas pu se rattraper.</summary>
    public string Cause { get; private set; } = "";
    /// <summary>Un appui sous la main freine le corps : 1 = aucun, 0 = il ne bouge plus.</summary>
    public float Freinage { get; set; } = 1f;
    /// <summary>Déjà touché avant : ses pas sont plus lourds, de 0 à 1.</summary>
    public float Lourdeur { get; set; }
    /// <summary>Il se rapproche de l'appui qu'il attrape, en m/s.</summary>
    public Vector3 Attirance { get; set; }
    /// <summary>Fini : vrai s'il est resté debout.</summary>
    public event Action<bool> Fini;

    private CorpsPNJ corps;
    private Etat etat;
    private Vector3 vitesse, sens;
    private readonly Vector3[] pied = new Vector3[2], normale = new Vector3[2];
    private Vector3 depart, arrivee, normaleArrivee;
    private int leveCote = -1, jambeMalade = -1;
    private float temps, duree, force;
    private bool remise, geste;
    private static readonly RaycastHit[] touches = new RaycastHit[12];

    private void Awake()
    {
        corps = GetComponent<CorpsPNJ>();
        etat = new Etat("Se rattrape", Priorites.Choc) { PiloteLeCorps = true, PrendLeHaut = true, IK = new Poids(1f, 0.5f, 1f, 0f), VerrouillerLesPieds = true, Fin = FinDeLEtat };
    }

    /// <summary>Poussé dans cette direction. malade : jambe qui ne peut pas porter le corps (-1 = aucune). Faux : il n'a même pas pu essayer.</summary>
    public bool Commencer(Vector3 direction, float secousse, int malade = -1, bool grandsGestes = true)
    {
        if (!corps.Debout || !corps.Proche) return false;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f) return false;
        sens = direction.normalized;
        bool deja = EnCours;
        vitesse = Vector3.ClampMagnitude(corps.Moteur.Vitesse, 2.2f) + sens * (secousse / 20f);
        vitesse.y = 0f;
        if (vitesse.sqrMagnitude > 0.01f) sens = vitesse.normalized;
        (jambeMalade, force, Cause, Freinage, Attirance) = (malade, Mathf.Clamp01(Mathf.InverseLerp(10f, 28f, secousse) + Lourdeur * 0.4f), "", 1f, Vector3.zero);
        (Pas, PremierPas, EcartAuSol, remise) = (0, 0f, 0f, false);
        if (!deja)
        {
            if (!corps.Etats.Demander(etat)) return false;
            for (int c = 0; c < 2; c++) Sol(corps.Pieds.Pieds[c].naturel + corps.Pieds.Pieds[c].ecart, out pied[c], out normale[c]);
        }
        leveCote = -1;
        geste = grandsGestes;
        if (geste) corps.Animation.Jouer(Geste.Vaciller, 0.15f, Mathf.Lerp(0.8f, 1.1f, force), 0.15f);
        return Suivant();
    }

    // Le pas suivant, ou la fin. Faux : il tombe
    private bool Suivant()
    {
        Vector3 bassin = transform.position;
        float hauteur = Mathf.Max(0.5f, corps.Squelette.Bassin.position.y - bassin.y), k = Mathf.Sqrt(Mathf.Min(hauteur, 0.95f) / gravite), loin = vitesse.magnitude * k;
        Vector3 point = bassin + vitesse * k;
        Point = point;
        if (Pas > 0)
        {
            float devant = Mathf.Max(Vector3.Dot(pied[0] - bassin, sens), Vector3.Dot(pied[1] - bassin, sens));
            if (loin < devant + stable) { Remettre(); return true; }
            if (Pas >= pasMaximum) return Tomber("trois pas");
        }
        if (loin > tropLoin) return Tomber("trop loin");
        if (jambeMalade >= 0) return Tomber("jambe blessée");
        // Le pied le moins chargé : le plus loin du point. Poussé de côté, celui de ce côté : les jambes ne se croisent pas
        float cote = Vector3.Dot(transform.right, sens);
        int c = Pas > 0 ? 1 - leveCote : Mathf.Abs(cote) > 0.5f ? (cote > 0f ? 1 : 0) : Vector3.Dot(pied[0] - point, sens) < Vector3.Dot(pied[1] - point, sens) ? 0 : 1;
        Vector3 lateral = Vector3.ProjectOnPlane(transform.right * ((c == 0 ? -1f : 1f) * 0.09f), sens);
        Vector3 but = point + lateral;
        if (Bloque(bassin, but, out string obstacle)) return Tomber(obstacle);
        if (!Sol(but, out arrivee, out normaleArrivee) || Mathf.Abs(arrivee.y - bassin.y) > 0.42f) return Tomber("vide");
        if (Pas == 0) PremierPas = Vector3.Dot(arrivee - bassin, sens);
        Lever(c, dureeDuPas * (1f + 0.25f * Lourdeur));
        Pas++;
        return true;
    }

    private void Lever(int c, float combien) { (leveCote, depart, temps, duree) = (c, pied[c], 0f, combien); }

    // Stable : le pied resté en arrière revient à sa place, sans se presser
    private void Remettre()
    {
        remise = true;
        vitesse *= 0.6f;
        int c = 1 - leveCote;
        Vector3 place = transform.position + vitesse * 0.12f, naturel = transform.right * ((c == 0 ? -1f : 1f) * 0.1f) + transform.forward * (c == 0 ? 0.03f : -0.02f);
        if (!Sol(place + naturel, out arrivee, out normaleArrivee) || Mathf.Abs(arrivee.y - transform.position.y) > 0.42f) { arrivee = pied[c]; normaleArrivee = normale[c]; }
        Lever(c, 0.3f);
    }

    private bool Tomber(string pourquoi)
    {
        Cause = pourquoi;
        Vector3 v = vitesse;
        corps.Etats.Terminer(etat);
        vitesse = v;
        Fini?.Invoke(false);
        return false;
    }

    private void FinDeLEtat(bool interrompu)
    {
        leveCote = -1;
        if (!corps.Debout) return;
        if (geste) corps.Animation.FinirLeGeste(0.3f);
        corps.Regard.YawVoulu = transform.eulerAngles.y;
    }

    /// <summary>Il s'arrête là, sans prévenir (une chute commence).</summary>
    public void Arreter() { if (EnCours) corps.Etats.Terminer(etat); }

    private void Update()
    {
        if (!EnCours) return;
        float dt = Time.deltaTime;
        temps += dt;
        // Le bassin suit le corps qui tombe, puis se calme entre les pieds
        if (remise)
        {
            Vector3 milieu = (arrivee + pied[1 - leveCote]) * 0.5f - transform.position;
            milieu.y = 0f;
            vitesse = Vector3.Lerp(vitesse, milieu * 5f, 1f - Mathf.Exp(-9f * dt));
        }
        if (!corps.Moteur.AvancerAuSol((vitesse * Freinage + Attirance) * dt)) { Tomber("vide"); return; }
        float t = Mathf.Clamp01(temps / duree), s = Mathf.SmoothStep(0f, 1f, t);
        int c = leveCote;
        if (c >= 0)
        {
            float haut = remise ? 0.045f : Mathf.Lerp(leve.x, leve.y, force);
            Vector3 p = Vector3.Lerp(depart, arrivee, s);
            float base_ = Mathf.Lerp(depart.y, arrivee.y, s) + Mathf.Max(0f, Mathf.Abs(arrivee.y - depart.y) - 0.05f) * Mathf.Sin(t * Mathf.PI) * 0.6f;
            p.y = base_;
            if (t >= 1f)
            {
                (pied[c], normale[c]) = (arrivee, normaleArrivee);
                Mesurer(c);
                if (remise) { corps.Etats.Terminer(etat); Fini?.Invoke(true); return; }
                corps.Animation.Amortir(Mathf.Lerp(descente.x, descente.y, force), 0.45f);
                vitesse *= reste * Freinage;
                if (!Suivant()) return;
                c = leveCote;
                (p, t) = (depart, 0f);
            }
            corps.Pieds.Imposer(c, p, Vector3.Slerp(normale[c], normaleArrivee, s), Mathf.Sin(t * Mathf.PI) * haut, false);
            corps.Pieds.Imposer(1 - c, pied[1 - c], normale[1 - c], 0f, true);
        }
    }

    private void Mesurer(int c)
    {
        if (corps.Moteur.Rayon(pied[c] + Vector3.up * 0.3f, Vector3.down, 0.8f, out var h)) EcartAuSol = Mathf.Max(EcartAuSol, Mathf.Abs(h.point.y - pied[c].y));
    }

    private const float DemiPied = 0.1f;

    // Sur le vrai sol : marche, trottoir, pente. Un pied ne se pose pas à cheval sur deux marches : on cherche la place la plus proche où il tient à plat
    private bool Sol(Vector3 p, out Vector3 point, out Vector3 n)
    {
        (point, n) = (new Vector3(p.x, transform.position.y, p.z), Vector3.up);
        bool vu = false;
        for (int i = 0; i <= 8; i++)
        {
            float pas = (i + 1) / 2 * 0.035f * (i % 2 == 0 ? -1f : 1f);
            if (!Appui(p + transform.forward * pas, out var h, out bool aPlat)) continue;
            if (!vu) (point, n, vu) = (h.point, h.normal, true); // au pire, celle-là
            if (!aPlat) continue;
            (point, n) = (h.point, h.normal);
            return true;
        }
        return vu;
    }

    // Le sol sous le milieu du pied, et si le talon et la pointe touchent le même plan
    private bool Appui(Vector3 p, out RaycastHit h, out bool aPlat)
    {
        aPlat = false;
        float y = transform.position.y + 0.5f;
        if (!corps.Moteur.Rayon(new Vector3(p.x, y, p.z), Vector3.down, 1.1f, out h) || h.normal.y < 0.5f) return false;
        aPlat = true;
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 q = p + transform.forward * (s * DemiPied);
            aPlat &= corps.Moteur.Rayon(new Vector3(q.x, y, q.z), Vector3.down, 1.1f, out var b) && Mathf.Abs(Vector3.Dot(b.point - h.point, h.normal)) < 0.03f;
        }
        return true;
    }

    private bool Bloque(Vector3 de, Vector3 vers, out string quoi)
    {
        quoi = "";
        Vector3 d = vers - de;
        d.y = 0f;
        float loin = d.magnitude;
        if (loin < 0.02f) return false;
        int n = Physics.SphereCastNonAlloc(de + Vector3.up * 0.45f, 0.1f, d / loin, touches, loin + 0.05f, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            var c = touches[i].collider;
            if (touches[i].distance <= 0f || c.transform.IsChildOf(transform) || touches[i].normal.y > 0.6f) continue;
            quoi = c.GetComponentInParent<HumanoidRagdoll>() != null ? "quelqu'un" : "mur";
            return true;
        }
        return false;
    }
}
