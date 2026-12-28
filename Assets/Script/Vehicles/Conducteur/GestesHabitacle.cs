using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Les gestes du conducteur : contact, ceinture, radio, klaxon, clignotants, phares, vitre, frein à main... Tous suivent le même déroulement :
/// regard, main, contact, effet, retour. Rien ne se passe avant que le doigt touche le bouton, sauf le klaxon et le frein à main : là, la main rattrape l'effet.
/// Une main occupée finit son geste avant le suivant. Un choc interrompt tout.
/// </summary>
[DefaultExecutionOrder(64)] // avant RegardConducteur et MainsVolant
[RequireComponent(typeof(CorpsConducteur), typeof(MainsVolant), typeof(RegardConducteur))]
[DisallowMultipleComponent]
public partial class GestesHabitacle : MonoBehaviour
{
    [Tooltip("Volant tourné de plus que ça : la main droite attend la fin du virage, en degrés.")] [SerializeField] private float volantMaximum = 45f;
    [Tooltip("La main reste près de la radio ce temps-là, au cas où on change encore, en secondes.")] [SerializeField] private float resteALaRadio = 0.55f;
    [Tooltip("Choc qui interrompt un geste, en m/s².")] [SerializeField] private float chocQuiInterrompt = 16f;

    /// <summary>Une étape d'un geste : la main va quelque part, touche, reste un peu.</summary>
    private class Etape
    {
        public string cible;
        public Func<Prise> prise;
        public float aller = 0.28f, ecart = 0.05f;
        public Vector3 detour = new Vector3(0f, 0.3f, -0.9f);
        /// <summary>De quel côté part le coude (zéro = naturel), et rotation du buste en degrés : vers l'avant, vers la droite, penché à droite.</summary>
        public Vector3 coude, buste;
        /// <summary>Ce qu'il regarde pendant ce temps, dans le repère de la voiture. null = il ne quitte pas la route des yeux.</summary>
        public Func<Vector3> yeux;
        /// <summary>Appelé une fois, quand la main touche.</summary>
        public Action contact;
        /// <summary>Appelé à chaque image pendant le trajet, avec son avancement de 0 à 1.</summary>
        public Action<float> trajet;
        /// <summary>Appelé à chaque image après le contact, avec le temps écoulé. Vrai = la main reste là.</summary>
        public Func<float, bool> reste;
    }

    private class Geste
    {
        public string nom;
        public int main;
        public bool enVirage, presse, deuxMains;   // deuxMains : l'autre main peut être occupée, un instant, volant droit
        public Etape[] etapes;
        public Func<bool> utile;     // faux = ne plus le faire
        public Action interrompu;
    }

    private class EtatMain
    {
        public readonly List<Geste> file = new List<Geste>();
        public Geste geste;
        public int etape;
        public bool touche;
        public float depuis, bloque;
        public bool aRendre;
    }

    private readonly EtatMain[] mains = { new EtatMain(), new EtatMain() };
    private CorpsConducteur corps;
    private MainsVolant volant;
    private RegardConducteur regard;
    private PoidsConducteur poids;
    private Habitacle h;
    private EquipementVoiture e;
    private EmetteurRadio radio;
    private Ceintures ceintures;
    private bool klaxon, vitre, contactAFaire, partSansClef;
    private int sensVitre = 1, stations, crans;
    private float dernierReglage, angleVolume, angleStation, volumeVoulu, stationVoulue, debutKlaxon;

    /// <summary>ContactBouton : un doigt vient de toucher une commande. RetourVolant : la main a repris le volant.</summary>
    public event Action<string> Repere;
    /// <summary>Le levier de vitesse a besoin de la main droite : les gestes attendent.</summary>
    public bool ChangeDeVitesse { get; set; }

    /// <summary>Geste en cours de cette main, ou null.</summary>
    public string EnCours(int main) => mains[main].geste?.nom;
    /// <summary>La main touche la commande de son geste en cours.</summary>
    public bool Touche(int main) => mains[main].geste != null && mains[main].touche;
    public int EnAttente(int main) => mains[main].file.Count;
    /// <summary>Il conduit et peut faire des gestes.</summary>
    public bool Possible => corps.Assis && corps.Conduit && !corps.Libre.HasValue && e != null && !Bloque;
    /// <summary>Sonné ou inconscient : aucun geste demandé par le joueur ne part (donné par ReactionChocs).</summary>
    public bool Bloque { get; set; }
    public bool Attache => poids != null && poids.Ceinture;

    private void Awake()
    {
        corps = GetComponent<CorpsConducteur>();
        volant = GetComponent<MainsVolant>();
        regard = GetComponent<RegardConducteur>();
    }

    // ------------------------------------------------------------------
    // Demandes
    // ------------------------------------------------------------------

    /// <summary>Il vient de s'asseoir au volant : si le moteur ne tourne pas, il met le contact.</summary>
    public void Installe()
    {
        Connaitre();
        if (e == null) return;
        partSansClef = false;
        if (h.Conduite.ContactLaisse) return; // il l'avait laissé tourner
        h.Conduite.PrendreLeContact(false);
        contactAFaire = true;
        float tourne = 0.13f;
        bool dur = e.Abime, demarre = false, tousse = false;
        Demander(new Geste
        {
            nom = "contact", main = 1, enVirage = true, utile = () => contactAFaire,
            interrompu = () => { FinirDeVerifier(); if (contactAFaire) DemarrerToutDeSuite(); },
            // Pied sur l'embrayage, il fait jouer le levier pour vérifier le point mort, puis tourne la clé
            etapes = new[] { new Etape
            {
                cible = "pommeau", aller = 0.17f, prise = () => boite.SurLePommeau(), detour = new Vector3(0.1f, 0.5f, -0.6f), ecart = 0.035f,
                trajet = _ => boite.Verifie = true,
                reste = t =>
                {
                    if (boite.Levier != null) boite.Levier.Jeu = new Vector2(5f * Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI * 2f), 0f);
                    if (t < 0.14f) return true;
                    if (boite.Levier != null) boite.Levier.Jeu = Vector2.zero;
                    return false;
                },
            }, new Etape
            {
                cible = "clé", aller = 0.19f, prise = Clef, yeux = () => h.PointAuRepos(ContactVehicule.Clef), detour = new Vector3(0.5f, 0.2f, -0.8f), ecart = 0.04f,
                contact = () => e.TournerLaClef(1),
                reste = t =>
                {
                    if (dur && t > tourne && !tousse) { tousse = true; e.TournerLaClef(2); e.Demarrer(false); }
                    float prend = tourne + (dur ? 1.35f : 0f);
                    if (t > prend && !demarre) { demarre = true; e.TournerLaClef(2); e.Demarrer(true); }
                    if (t > prend + 0.36f && contactAFaire) { contactAFaire = false; h.Conduite.PrendreLeContact(true); e.TournerLaClef(1); }
                    if (!contactAFaire) FinirDeVerifier();
                    return contactAFaire;
                },
            } },
        });
        // Moteur en route, il desserre le frein à main
        if (e.FreinDeParking)
            Demander(new Geste
            {
                nom = "desserrer", main = 1, enVirage = true, utile = () => e.FreinDeParking && (contactAFaire || h.Conduite.MoteurAllume),
                etapes = new[] { new Etape { cible = "frein à main", aller = 0.22f, ecart = 0.04f, detour = new Vector3(0.3f, 0.6f, -0.3f), prise = Frein, contact = () => e.FreinDeParking = false, reste = t => t < 0.20f } },
            });
    }

    private ChangementVitesse laBoite;
    private ChangementVitesse boite => laBoite != null ? laBoite : laBoite = GetComponent<ChangementVitesse>();

    private void FinirDeVerifier()
    {
        if (boite == null) return;
        boite.Verifie = false;
        if (boite.Levier != null) boite.Levier.Jeu = Vector2.zero;
    }

    // Il accélère avant d'avoir fini : la conduite n'attend jamais, le moteur prend tout de suite
    private void DemarrerToutDeSuite()
    {
        if (!contactAFaire) return;
        contactAFaire = false;
        FinirDeVerifier();
        h.Conduite.PrendreLeContact(true);
        e.Demarrer(true);
    }

    /// <summary>Il va sortir : il coupe le moteur et se détache pendant que l'autre main ouvre. rapide : il laisse tourner le moteur.</summary>
    public void Partir(bool rapide)
    {
        Connaitre();
        if (e == null) return;
        klaxon = vitre = false;
        for (int c = 0; c < 2; c++) mains[c].file.Clear();
        contactAFaire = false;
        partSansClef = rapide;
        if (!rapide && h.Conduite.MoteurAllume)
            Demander(new Geste
            {
                nom = "couper", main = 1, enVirage = true, presse = true,
                etapes = SeGarer(),
            });
        if (!rapide) ReprendreLeTelephone();
        if (Attache) SeDetacher(rapide ? 0.18f : 0.24f);
    }

    // Point mort, frein à main, contact coupé
    private Etape[] SeGarer()
    {
        var liste = new List<Etape>();
        if (h.Conduite.Rapport != 0)
            liste.Add(new Etape { cible = "pommeau", aller = 0.15f, prise = () => boite.SurLePommeau(), detour = new Vector3(0.1f, 0.5f, -0.6f), ecart = 0.03f, contact = () => h.Conduite.PasserAuPointMort(), reste = t => t < 0.12f });
        liste.Add(new Etape { cible = "frein à main", aller = 0.15f, prise = Frein, detour = new Vector3(0.3f, 0.6f, -0.3f), ecart = 0.03f, contact = () => e.FreinDeParking = true, reste = t => t < 0.10f });
        liste.Add(new Etape { cible = "clé", aller = 0.19f, prise = Clef, ecart = 0.03f, contact = () => { e.TournerLaClef(0); h.Conduite.PrendreLeContact(false); }, reste = t => t < 0.06f });
        return liste.ToArray();
    }

    /// <summary>Rien ne le retient plus au siège.</summary>
    public bool PretASortir => !Attache;

    /// <summary>Le siège est quitté : plus rien à finir.</summary>
    public void Quitter()
    {
        if (e == null) return;
        for (int c = 0; c < 2; c++) { mains[c].file.Clear(); mains[c].geste = null; mains[c].aRendre = false; }
        if (poids != null) poids.Ceinture = false;
        if (ceintures != null) ceintures.Lacher(0);
        klaxon = vitre = contactAFaire = false;
        FinirDeVerifier();
    }

    public void Ceinture()
    {
        if (!Possible || Faire("ceinture") || ceintures == null || !ceintures.Existe(0)) return;
        if (Attache) SeDetacher(0.30f); else SAttacher();
    }

    // La main gauche va chercher la languette au montant, derrière son épaule, et l'amène devant lui ; la droite la prend et l'attache à sa hanche
    private void SAttacher()
    {
        relais = false;
        Vector3 Devant(float cote) => new Vector3(h.PointAuRepos(ContactVehicule.AssiseConducteur).x + 0.05f + 0.012f * cote, 0.74f, 0.05f);
        void Lache() { if (!Attache) ceintures.Lacher(0); }
        Demander(new Geste
        {
            nom = "ceinture", main = 0, interrompu = Lache,
            etapes = new[]
            {
                new Etape
                {
                    cible = "languette", aller = 0.36f, detour = new Vector3(-0.2f, 0.5f, 0.4f), ecart = 0.05f, yeux = () => ceintures.Languette(0) + new Vector3(0f, 0f, 0.35f),
                    coude = new Vector3(-0.35f, -0.5f, 0.8f), buste = new Vector3(2f, -14f, -4f),
                    prise = () => Pincer(0, ceintures.Languette(0), new Vector3(-0.25f, 0.15f, -0.95f), new Vector3(0.5f, 0.85f, 0f)),
                    contact = () => ceintures.Prendre(0, corps, 0), reste = t => t < 0.04f,
                },
                new Etape
                {
                    cible = "passer", aller = 0.34f, detour = new Vector3(-0.1f, 0.3f, 1f), ecart = 0.10f, yeux = () => Devant(0f),
                    prise = () => Pincer(0, Devant(-1f), new Vector3(0.80f, -0.12f, 0.45f), new Vector3(0.1f, 1f, 0f)),
                    trajet = u => { ceintures.Tirer(0, u * 0.5f); if (u > 0.12f && !Faire("boucler")) Boucler(Devant, Lache); },
                    // Elle ne lâche que quand l'autre la tient
                    reste = t => { if (!relais && t > 1.5f) Lache(); return !relais && t < 1.5f; },
                },
            },
        });
    }
    private bool relais;

    private void Boucler(Func<float, Vector3> devant, Action lache)
    {
        Demander(new Geste
        {
            nom = "boucler", main = 1, deuxMains = true, presse = true, interrompu = lache, utile = () => ceintures.Etat(0) == Ceintures.EtatSangle.Tenue,
            etapes = new[]
            {
                new Etape
                {
                    cible = "languette", aller = 0.30f, detour = new Vector3(0.1f, 0.2f, 0.6f), ecart = 0.03f, yeux = () => devant(0f),
                    prise = () => Pincer(1, devant(1f), new Vector3(-0.80f, -0.12f, 0.45f), new Vector3(-0.1f, 1f, 0f)),
                    contact = () => { relais = true; ceintures.Passer(0, 1); }, reste = t => t < 0.03f,
                },
                new Etape
                {
                    cible = "boucle", aller = 0.36f, detour = new Vector3(0.25f, 0.25f, 1f), ecart = 0.06f, yeux = () => h.PointAuRepos(ContactVehicule.BoucleGauche),
                    coude = new Vector3(1f, 0.25f, 0.15f), buste = new Vector3(3f, 6f, 5f),
                    prise = () => Pincer(1, h.PointAuRepos(ContactVehicule.BoucleGauche) + new Vector3(0f, 0.035f, 0f), new Vector3(-0.12f, -0.95f, 0.05f), new Vector3(-0.25f, 0.05f, 1f)),
                    trajet = u => ceintures.Tirer(0, 0.5f + 0.5f * u),
                    contact = () => { ceintures.Attacher(0); poids.Ceinture = true; e.SonDeCeinture(true, h.Point(ContactVehicule.BoucleGauche)); },
                    reste = t => t < 0.09f,
                },
            },
        });
    }

    private void SeDetacher(float aller)
    {
        Demander(new Geste
        {
            nom = "ceinture", main = 1, enVirage = true,
            etapes = new[] { new Etape
            {
                cible = "boucle", aller = aller, detour = new Vector3(0.4f, 0.3f, -0.2f), ecart = 0.04f, coude = new Vector3(1f, 0.25f, 0.15f), buste = new Vector3(3f, 6f, 5f), yeux = () => h.PointAuRepos(ContactVehicule.BoucleGauche),
                prise = () => Toucher(1, 0, h.PointAuRepos(ContactVehicule.BoucleGauche) + new Vector3(0f, 0.012f, 0f), new Vector3(-0.10f, -0.95f, -0.10f), new Vector3(-0.25f, -0.05f, 1f), Doigts.Pommeau),
                contact = () => { poids.Ceinture = false; ceintures.Lacher(0); Vector3 ou = h.Point(ContactVehicule.BoucleGauche); e.SonDeCeinture(true, ou); e.SonDeCeinture(false, h.Point(ContactVehicule.CeintureHauteGauche)); },
                reste = t => t < 0.07f,
            } },
        });
    }

    public void Radio()
    {
        if (!Possible || radio == null || Faire("radio") || Faire("coup sur la radio")) return;
        EcarterLePassager();
        // Un choc l'a coupée : les boutons ne font plus rien, il tape sur le tableau de bord
        if (radio.EnPanne)
        {
            Demander(new Geste
            {
                nom = "coup sur la radio", main = 1,
                etapes = new[] { new Etape
                {
                    cible = "dessus du tableau de bord", aller = 0.24f, ecart = 0.09f, detour = new Vector3(0.1f, 1f, -0.4f), buste = new Vector3(9f, -5f, 4f), yeux = () => h.PointAuRepos(ContactVehicule.RadioEcran),
                    prise = () => Prise.Sur(1, h.PointAuRepos(ContactVehicule.Detresse) + new Vector3(0f, 0.012f, -0.075f), new Vector3(0f, -1f, 0.25f), new Vector3(0.05f, 0.1f, 1f), 0.022f, 0.09f, Doigts.Plats),
                    contact = () => { radio.Reparer(); e.CoupSurLeTableau(h.Point(ContactVehicule.Detresse)); },
                    reste = t => t < 0.07f,
                } },
            });
            return;
        }
        Demander(new Geste
        {
            nom = "radio", main = 1,
            etapes = new[] { new Etape
            {
                cible = "bouton de la radio", aller = 0.30f, ecart = 0.03f, buste = new Vector3(10f, -6f, 5f), yeux = () => h.PointAuRepos(ContactVehicule.RadioMarche),
                prise = () => Toucher(1, 1, Local(ContactVehicule.RadioMarche), new Vector3(0.12f, -0.12f, 1f), new Vector3(-0.75f, 0.65f, 0f), Doigts.Index),
                contact = () => { radio.Basculer(); e.SonDeBouton(h.Point(ContactVehicule.RadioMarche)); },
                reste = t => t < 0.08f,
            } },
        });
    }

    /// <summary>sens : 1 = suivante, -1 = précédente. La station ne change qu'au contact des doigts.</summary>
    public void Station(int sens)
    {
        if (!Possible || radio == null) return;
        EcarterLePassager();
        stations += sens;
        dernierReglage = Time.time;
        if (Faire("station")) return;
        Demander(Bouton("station", ContactVehicule.RadioStation, () => stations != 0, () => angleStation, () =>
        {
            int s = Math.Sign(stations);
            stations -= s;
            stationVoulue += s * h.Course(PieceVehicule.BoutonStation);
            radio.ChangerDeStation(s);
        }, 0.17f));
    }

    /// <summary>Tourne le bouton d'un ou plusieurs crans.</summary>
    public void Volume(int plus)
    {
        if (!Possible || radio == null) return;
        EcarterLePassager();
        crans = Mathf.Clamp(crans + plus, -EmetteurRadio.CranMaximum, EmetteurRadio.CranMaximum);
        dernierReglage = Time.time;
        if (Faire("volume")) return;
        Demander(Bouton("volume", ContactVehicule.RadioVolume, () => crans != 0, () => angleVolume, () => { int s = Math.Sign(crans); crans -= s; radio.ReglerLeVolume(s); }, 0.055f));
    }

    // Un bouton qu'on tourne entre le pouce et l'index, et qu'on garde un moment en main
    private Geste Bouton(string nom, ContactVehicule ou, Func<bool> encore, Func<float> angle, Action cran, float rythme)
    {
        float prochain = 0f;
        return new Geste
        {
            nom = nom, main = 1, utile = encore,
            etapes = new[] { new Etape
            {
                cible = "bouton : " + nom, aller = 0.28f, ecart = 0.03f, buste = new Vector3(ou == ContactVehicule.RadioStation ? 14f : 11f, -6f, ou == ContactVehicule.RadioStation ? 9f : 6f), yeux = () => h.PointAuRepos(ou),
                prise = () =>
                {
                    // Les doigts tournent avec le bouton ; ils reprennent leur place avant d'être tordus
                    Quaternion q = Quaternion.AngleAxis(Mathf.Clamp(-Mathf.DeltaAngle(0f, angle()) * 0.35f, -30f, 30f), Vector3.forward);
                    return Pincer(1, Local(ou), new Vector3(0.10f, -0.12f, 1f), q * new Vector3(-0.55f, 0.8f, 0f));
                },
                reste = t =>
                {
                    if (encore()) { if (t >= prochain) { cran(); dernierReglage = Time.time; prochain = t + rythme; } return true; }
                    return Time.time - dernierReglage < resteALaRadio;
                },
            } },
        };
    }

    /// <summary>À appeler à chaque image avec l'état de la touche. Le son part tout de suite, la paume arrive juste après.</summary>
    public void Klaxon(bool appuie)
    {
        appuie |= Time.time < finCoup; // coup de klaxon donné dans un embouteillage
        if (appuie && !klaxon && Possible)
        {
            debutKlaxon = Time.time;
            klaxon = true;
            int main = MainPourKlaxonner();
            if (main >= 0)
                Demander(new Geste
                {
                    nom = "klaxon", main = main, enVirage = true, presse = true, utile = () => klaxon || Time.time - debutKlaxon < 0.3f,
                    etapes = new[] { new Etape { cible = "klaxon", aller = 0.13f, ecart = 0.03f, prise = () => Paume(main), reste = t => klaxon || t < 0.06f } },
                });
        }
        klaxon = appuie && Possible;
    }

    private int MainPourKlaxonner()
    {
        if (mains[1].geste == null && !ChangeDeVitesse && !regard.SeRetourne) return 1;
        return mains[0].geste == null ? 0 : -1;
    }

    /// <summary>-1 = gauche, 1 = droite.</summary>
    public void Clignotant(int cote)
    {
        if (!Possible) return;
        mains[0].file.RemoveAll(g => g.nom == "clignotant");
        bool met = e.Clignotant != cote && !e.Detresse;
        Demander(Manette(0, "clignotant", new Vector3(0f, -0.012f * cote, 0f), () => { e.MettreUnClignotant(cote); if (met) regard.ChangerDeFile(cote); }));
    }

    public void Detresse()
    {
        if (!Possible || Faire("détresse")) return;
        mains[0].file.RemoveAll(g => g.nom == "clignotant");
        Demander(new Geste
        {
            nom = "détresse", main = 1,
            etapes = new[] { new Etape
            {
                cible = "bouton de détresse", aller = 0.32f, ecart = 0.05f, buste = new Vector3(8f, -5f, 4f), yeux = () => h.PointAuRepos(ContactVehicule.Detresse),
                prise = () => Toucher(1, 1, Local(ContactVehicule.Detresse), new Vector3(0.10f, -0.42f, 0.9f), new Vector3(-1f, 0.1f, 0.1f), Doigts.Index),
                contact = () => e.BasculerLaDetresse(), reste = t => t < 0.09f,
            } },
        });
    }

    public void Phares() { if (Possible && !Faire("phares")) Demander(Manette(0, "phares", new Vector3(0f, 0.008f, 0f), () => e.BasculerLesPhares(), 0.22f)); }
    public void EssuieGlaces() { if (Possible && !Faire("essuie-glaces")) Demander(Manette(1, "essuie-glaces", new Vector3(0f, -0.012f, 0f), () => e.ReglerLesEssuieGlaces())); }

    // Les doigts quittent un instant le volant pour la manette, juste derrière ; la main reste à côté du cercle
    private Geste Manette(int main, string nom, Vector3 decale, Action effet, float aller = 0.16f)
    {
        float s = main == 0 ? 1f : -1f;
        var ou = main == 0 ? ContactVehicule.CommodoGauche : ContactVehicule.CommodoDroit;
        return new Geste
        {
            nom = nom, main = main, enVirage = main == 0,
            etapes = new[] { new Etape
            {
                cible = "manette", aller = aller, detour = new Vector3(-s, 0.1f, 0f), ecart = 0.012f,
                prise = () => Toucher(main, 2, Local(ou) + decale, new Vector3(0.36f * s, 0.02f, 0.93f), new Vector3(0.45f * s, 0.9f, 0f), Doigts.Ouverts),
                contact = effet, reste = t => t < 0.06f,
            } },
        };
    }

    /// <summary>À appeler à chaque image. La vitre bouge tant que le doigt reste sur le bouton, dans l'autre sens que la dernière fois.</summary>
    public void Vitre(bool appuie)
    {
        if (appuie && !vitre && Possible)
        {
            float o = e.VitreOuverte(-1);
            sensVitre = o <= 0.01f ? 1 : o >= 0.99f ? -1 : -sensVitre;
            int sens = sensVitre;
            if (!Faire("vitre"))
                Demander(new Geste
                {
                    nom = "vitre", main = 0, utile = () => vitre,
                    etapes = new[] { new Etape
                    {
                        cible = "bouton de vitre", aller = 0.26f, ecart = 0.04f, detour = new Vector3(0.2f, 0.6f, -0.6f), yeux = () => h.PointAuRepos(ContactVehicule.VitreGauche),
                        prise = () => Toucher(0, 1, Local(ContactVehicule.VitreGauche), new Vector3(-0.12f, -0.5f, 0.86f), new Vector3(0.95f, 0.25f, 0.1f), Doigts.Index),
                        reste = _ => { if (vitre) e.BougerLaVitre(-1, sensVitre); return vitre; },
                    } },
                });
        }
        vitre = appuie && Possible;
    }

    // ------------------------------------------------------------------
    // Pendant et après un choc
    // ------------------------------------------------------------------

    /// <summary>Projeté vers l'avant : la main droite se rattrape au tableau de bord.</summary>
    public bool SeRattraper()
    {
        if (!Possible || Faire("se rattraper")) return false;
        Demander(new Geste
        {
            nom = "se rattraper", main = 1, enVirage = true, presse = true, deuxMains = true,
            etapes = new[] { new Etape { cible = "tableau de bord", aller = 0.13f, ecart = 0.03f, detour = new Vector3(0.2f, 0.6f, -0.2f), prise = TableauDeBord, reste = t => t < 0.45f } },
        });
        return true;
    }

    // Le dessus du tableau de bord, au milieu
    private Prise TableauDeBord()
    {
        h.Trouver(ContactVehicule.TableauPassager, out var p, out _, out _);
        Vector3 l = corps.Local(p);
        return Prise.Sur(1, new Vector3(0.06f, l.y, l.z), new Vector3(0f, -0.35f, 1f), new Vector3(-0.1f, 1f, 0.3f), 0.022f, corps.Corps.Doigts[1].LongueurPaume * 0.6f, Doigts.Plats);
    }

    /// <summary>Il se touche le front, une fois ses esprits revenus.</summary>
    public bool ToucherLeFront()
    {
        if (!Possible || Faire("front")) return false;
        Demander(new Geste
        {
            nom = "front", main = 0, enVirage = false, deuxMains = true,
            etapes = new[] { new Etape
            {
                cible = "front", aller = 0.42f, ecart = 0.05f, detour = new Vector3(-0.3f, 0f, 0.9f), coude = new Vector3(-0.75f, -0.75f, 0.25f), buste = new Vector3(4f, 0f, 0f),
                prise = () => SurLeVisage(0, new Vector3(0.012f, 0.115f, 0.105f), new Vector3(0.85f, 0.45f, 0.1f), 0.018f, Doigts.Detendus), reste = t => t < 0.75f,
            } },
        });
        return true;
    }

    /// <summary>Le pare-brise éclate : l'avant-bras devant les yeux.</summary>
    public bool ProtegerLesYeux()
    {
        if (!Possible || Faire("yeux")) return false;
        Demander(new Geste
        {
            nom = "yeux", main = 0, enVirage = true, presse = true, deuxMains = true,
            etapes = new[] { new Etape
            {
                cible = "yeux", aller = 0.13f, ecart = 0.02f, detour = new Vector3(-0.2f, 0.2f, 0.9f), coude = new Vector3(-0.9f, -0.25f, 0.5f), buste = new Vector3(-3f, 6f, 0f),
                prise = () => SurLeVisage(0, new Vector3(0.02f, 0.07f, 0.17f), new Vector3(0.9f, 0.35f, 0f), 0.03f, Doigts.Plats), reste = t => t < 0.7f,
            } },
        });
        return true;
    }

    // Paume vers le visage. place : depuis la base du crâne, x vers la droite, y vers le haut, z vers l'avant
    private Prise SurLeVisage(int main, Vector3 place, Vector3 doigts, float profondeur, float[] pose)
    {
        Transform t = corps.Corps.Tete;
        Quaternion q = Quaternion.Inverse(corps.Voiture.VersLeMonde.rotation) * t.rotation * Quaternion.Inverse(corps.Corps.Repos(t));
        return Prise.Sur(main, corps.Local(t.position) + q * place, q * new Vector3(0f, -0.12f, -1f), q * doigts, profondeur, corps.Corps.Doigts[main].LongueurPaume * 1.25f, pose);
    }

    /// <summary>Énervé, il tape deux fois sur le volant du plat de la main.</summary>
    public bool SEnerver()
    {
        if (!Possible || Faire("énervé")) return false;
        Etape Lever(float aller) => new Etape
        {
            cible = "main levée", aller = aller, detour = Vector3.up, ecart = 0.01f, buste = new Vector3(-2f, 0f, 0f),
            prise = () => { var p = Paume(1); p.poignet += new Vector3(0.05f, 0.15f, -0.07f); p.rotation = Quaternion.AngleAxis(-28f, Vector3.right) * p.rotation; return p; },
        };
        Etape Taper() => new Etape
        {
            cible = "tape", aller = 0.09f, detour = Vector3.up, ecart = 0f, buste = new Vector3(4f, 0f, 0f), prise = () => Paume(1),
            contact = () => { Coups++; if (reaction != null) reaction.Cogner(new Vector3(0f, 1.2f, 0f), 0.2f); }, reste = t => t < 0.07f,
        };
        Demander(new Geste { nom = "énervé", main = 1, enVirage = false, deuxMains = true, etapes = new[] { Lever(0.22f), Taper(), Lever(0.13f), Taper() } });
        return true;
    }
    /// <summary>Coups donnés sur le volant (essais).</summary>
    public int Coups { get; private set; }
    private ReponseCaisse reaction;

    /// <summary>La portière tordue s'ouvre en roulant : il l'attrape et la tire contre lui, tant que ça dure.</summary>
    public bool RetenirLaPortiere(Portiere p)
    {
        if (!Possible || Faire("retenir la portière")) return false;
        float calme = 0f;
        Demander(new Geste
        {
            nom = "retenir la portière", main = 0, enVirage = true, presse = true, utile = () => p != null && p.Existe && p.Tordue,
            etapes = new[] { new Etape
            {
                cible = "tirage", aller = 0.18f, ecart = 0.03f, detour = new Vector3(0.3f, 0.3f, -0.2f), yeux = () => h.Point(p.Tirage),
                prise = () => PoigneeDeTirage(p),
                reste = t =>
                {
                    p.Tenir(Mathf.MoveTowards(p.Angle, 1f, 55f * Time.deltaTime));
                    var c = h.Conduite;
                    calme = Mathf.Abs(c.AccelerationLaterale) < 1.5f || c.VitesseKmh < 5f ? calme + Time.deltaTime : 0f;
                    return calme < 1.1f && t < 9f;
                },
            } },
        });
        return true;
    }

    private Prise PoigneeDeTirage(Portiere p)
    {
        h.Trouver(p.Tirage, out var ou, out var n, out _);
        Transform v = corps.Voiture.transform;
        Vector3 bras = Vector3.ProjectOnPlane(ou - corps.Corps.Bras[0].haut.position, n).normalized + v.TransformDirection(0f, -0.35f, 0.25f);
        return Prise.Sur(0, corps.Local(ou), -v.InverseTransformDirection(n), v.InverseTransformDirection(bras), 0.020f, corps.Corps.Doigts[0].LongueurPaume * 0.86f, Doigts.Volant);
    }

    // ------------------------------------------------------------------
    // Où poser la main, dans le repère de la voiture
    // ------------------------------------------------------------------

    private Vector3 Local(ContactVehicule c) { h.Trouver(c, out var p, out var n, out _); return corps.Local(p) + corps.Voiture.VersLeMonde.inverse.MultiplyVector(n) * 0.006f; }

    // Le bout d'un doigt sur ce point (0 = pouce, 1 = index, 2 = majeur)
    private Prise Toucher(int main, int doigt, Vector3 point, Vector3 doigts, Vector3 pouce, float[] pose) =>
        Prise.ParLeBout(point, doigts, pouce, corps.Corps.Doigts[main].PlaceDuBout(doigt, pose), pose);

    // Entre le pouce et l'index
    private Prise Pincer(int main, Vector3 point, Vector3 doigts, Vector3 pouce) =>
        Prise.ParLeBout(point, doigts, pouce, corps.Corps.Doigts[main].PlaceDeLaPince(Doigts.Pince), Doigts.Pince);

    // La main tourne avec la clé
    private Prise Clef()
    {
        Quaternion q = Quaternion.AngleAxis(Mathf.Clamp(e.Clef - 20f, 0f, 60f) * 0.6f, Vector3.left);
        return Pincer(1, Local(ContactVehicule.Clef), new Vector3(-0.62f, 0f, 0.78f), q * Vector3.up);
    }

    private Prise Paume(int main)
    {
        h.Trouver(ContactVehicule.Klaxon, out var p, out var n, out _);
        Matrix4x4 m = corps.Voiture.VersLeMonde.inverse;
        n = m.MultiplyVector(n);
        float s = main == 0 ? 1f : -1f;
        return Prise.Sur(main, m.MultiplyPoint3x4(p) + new Vector3(-0.03f * s, 0f, 0f), -n, new Vector3(0.55f * s, 0.8f, 0.3f), 0.024f, corps.Corps.Doigts[main].LongueurPaume * 0.55f, Doigts.Plats);
    }

    private Prise Frein()
    {
        h.Trouver(ContactVehicule.FreinAMain, out var p, out var n, out _);
        Matrix4x4 m = corps.Voiture.VersLeMonde.inverse;
        n = m.MultiplyVector(n);
        return Prise.Sur(1, m.MultiplyPoint3x4(p), -n, new Vector3(-0.45f, 0f, 0.9f), 0.024f, corps.Corps.Doigts[1].LongueurPaume * 0.9f, Doigts.Volant);
    }

    // ------------------------------------------------------------------
    // Déroulement
    // ------------------------------------------------------------------

    // Déjà en cours ou demandé
    private bool Faire(string nom)
    {
        foreach (var m in mains) if (m.geste?.nom == nom || m.file.Exists(g => g.nom == nom)) return true;
        return false;
    }

    private void Demander(Geste g)
    {
        var m = mains[g.main];
        if (g.presse) m.file.Insert(0, g); else m.file.Add(g);
    }

    private void Connaitre()
    {
        if (corps.Voiture == h && h != null) return;
        h = corps.Voiture;
        e = null; radio = null; ceintures = null;
        if (h == null) return;
        h.TryGetComponent(out e);
        h.TryGetComponent(out radio);
        h.TryGetComponent(out ceintures);
        reaction = ReponseCaisse.De(h);
        if (poids == null) TryGetComponent(out poids);
        angleVolume = volumeVoulu = radio != null ? radio.Cran * h.Course(PieceVehicule.BoutonVolume) / EmetteurRadio.CranMaximum : 0f;
        angleStation = stationVoulue = 0f;
        stations = crans = 0;
        sensVitre = -1;
        // La voiture précédente est peut-être détruite : rien à finir
        foreach (var m in mains) { m.file.Clear(); m.geste = null; m.aRendre = false; }
    }

    private void LateUpdate()
    {
        if (!corps.Assis || !corps.Conduit) { if (h is not null) { foreach (var m in mains) { m.file.Clear(); m.geste = null; } h = null; e = null; klaxon = vitre = contactAFaire = false; FinirDeVerifier(); if (poids != null) poids.Ceinture = false; } return; }
        Connaitre();
        if (corps.Libre.HasValue || e == null) return;
        // La pluie : il met ou coupe les balais tout seul, avec le même geste
        if (e.BalaisVoulus >= 0 && Possible && !Faire("essuie-glaces")) Demander(Manette(1, "essuie-glaces", new Vector3(0f, -0.012f, 0f), () => e.ObeirAuxBalais()));
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        var c = h.Conduite;
        e.CeintureOubliee = !Attache;
        if (contactAFaire && Mathf.Abs(c.Voiture.ThrottleInput) > 0.05f) DemarrerToutDeSuite();
        if (klaxon || (debutKlaxon > 0f && Time.time - debutKlaxon < 0.12f)) e.Klaxonner();
        if (c.Acceleration.magnitude > chocQuiInterrompt) Interrompre();
        if (c.FreinAMain && !Faire("frein à main"))
            Demander(new Geste
            {
                nom = "frein à main", main = 1, enVirage = true, presse = true, utile = () => c.FreinAMain,
                etapes = new[] { new Etape { cible = "frein à main", aller = 0.20f, ecart = 0.04f, detour = new Vector3(0.3f, 0.6f, -0.3f), prise = Frein, reste = t => c.FreinAMain || t < 0.12f } },
            });
        Tourner(dt);
        Vector3 penche = Vector3.zero;
        for (int i = 0; i < 2; i++) { Avancer(i, dt); if (mains[i].geste != null) penche += mains[i].geste.etapes[mains[i].etape].buste; }
        buste = Vector3.SmoothDamp(buste, penche, ref elanBuste, 0.11f, 300f, dt);
        corps.BusteGeste = (buste.sqrMagnitude > 1e-4f ? buste : Vector3.zero) + Elan;
        Elan = Vector3.zero;
    }
    private Vector3 buste, elanBuste;
    /// <summary>Coup de buste en plus, en degrés, à redonner à chaque image (coup d'épaule dans la portière).</summary>
    public Vector3 Elan { get; set; }

    // Les boutons de la radio suivent les doigts
    private void Tourner(float dt)
    {
        if (radio == null) return;
        volumeVoulu = radio.Cran * h.Course(PieceVehicule.BoutonVolume) / EmetteurRadio.CranMaximum;
        angleVolume = Mathf.MoveTowards(angleVolume, volumeVoulu, 480f * dt);
        angleStation = Mathf.MoveTowards(angleStation, stationVoulue, 260f * dt);
        h.Tourner(PieceVehicule.BoutonVolume, angleVolume);
        h.Tourner(PieceVehicule.BoutonStation, angleStation);
    }

    private bool PeutCommencer(int main, Geste g)
    {
        if (g.utile != null && !g.utile()) return false;
        if (main == 1 && ChangeDeVitesse && g.nom != "frein à main") return false;
        return g.enVirage || Mathf.Abs(h.AngleVolant) < volantMaximum;
    }

    private void Avancer(int i, float dt)
    {
        var m = mains[i];
        m.file.RemoveAll(g => g.utile != null && !g.utile());
        if (m.geste == null)
        {
            if (m.aRendre)
            {
                if (corps.Mains[i].Cible == MainsVolant.Cercle && corps.Mains[i].Posee) { m.aRendre = false; Repere?.Invoke("RetourVolant"); }
            }
            Commencer(i, m);
            if (m.geste == null) return;
        }
        var geste = m.geste;
        var e_ = geste.etapes[m.etape];
        // Le virage commence avant qu'il ait touché : il garde ses deux mains au volant et recommencera après
        if (!m.touche && m.etape == 0 && !geste.enVirage && Mathf.Abs(h.AngleVolant) > volantMaximum + 15f) { m.geste = null; m.file.Insert(0, geste); Rendre(i, m); return; }

        var main = corps.Mains[i];
        main.Viser(e_.cible, e_.prise(), e_.aller, e_.detour, e_.ecart);
        corps.Coudes[i] = e_.coude;
        if (!m.touche)
        {
            if (e_.yeux != null) regard.Accompagner(e_.yeux(), 0.12f);
            e_.trajet?.Invoke(main.Avancement);
            if (!main.Posee) { m.depuis = 0f; return; }
            // Le bras est encore trop court : le buste finit de se pencher avant que le doigt touche
            m.depuis += dt;
            if (main.Manque > 0.01f && m.depuis < 0.3f) return;
            m.touche = true;
            m.depuis = 0f;
            e_.contact?.Invoke();
            Repere?.Invoke("ContactBouton");
            if (m.geste != geste) return; // l'effet a tout changé
        }
        else m.depuis += dt;
        if (e_.reste != null && e_.reste(m.depuis)) return;
        m.touche = false;
        if (++m.etape < geste.etapes.Length) return;
        m.geste = null;
        // Un autre geste attend : la main y va directement
        Commencer(i, m);
        if (m.geste == null) Rendre(i, m);
    }

    private void Commencer(int i, EtatMain m)
    {
        for (int k = 0; k < m.file.Count; k++)
        {
            var g = m.file[k];
            if (!PeutCommencer(i, g)) continue;
            if (!volant.Emprunter(i, this, g.deuxMains)) return;
            m.file.RemoveAt(k);
            m.geste = g;
            m.etape = 0;
            m.touche = false;
            return;
        }
    }

    private void Rendre(int i, EtatMain m) { volant.Rendre(i, this); m.aRendre = true; }

    /// <summary>Un choc : les mains lâchent tout et reviennent au volant.</summary>
    public void Interrompre()
    {
        for (int i = 0; i < 2; i++)
        {
            var m = mains[i];
            m.file.Clear();
            if (m.geste == null) continue;
            var g = m.geste;
            m.geste = null;
            g.interrompu?.Invoke();
            Rendre(i, m);
        }
        stations = crans = 0;
    }
}
