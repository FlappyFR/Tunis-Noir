using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>La canicule, le corps, la buée et le souffle visible (docs/METEO.md, parties 2 et 6).</summary>
public static class EssaisCorpsMeteo
{
    private const string G = "Corps et météo";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static void Finir(params GameObject[] aussi) { foreach (var o in aussi) if (o != null) Object.DestroyImmediate(o); Time.captureDeltaTime = 1f / 60f; GensDEssai.Vider(); EssaisPluie.Rendre(); }
    /// <summary>Un matin d'hiver, sec, à cette heure.</summary>
    private static async Awaitable Froid(Banc b, Ciel c = Ciel.Couvert, float heure = 8f) { EssaisCiel.Mettre(c, heure, 40, Saison.Hiver); SolMouille.Secher(); await b.Image(3); }

    [Essai(G, 600)]
    public static async Awaitable LaChaleur(Banc b)
    {
        try
        {
            b.Vrai("chaud : plus de 35°, au soleil, sans vent, sec, sans avoir bu", CorpsMeteo.AChaud(36f, true, 8f, 0f, false) && !CorpsMeteo.AChaud(35f, true, 8f, 0f, false) && !CorpsMeteo.AChaud(36f, false, 8f, 0f, false) && !CorpsMeteo.AChaud(36f, true, 40f, 0f, false) && !CorpsMeteo.AChaud(36f, true, 8f, 0.5f, false) && !CorpsMeteo.AChaud(36f, true, 8f, 0f, true));
            var c = b.Joueur.GetComponent<CorpsMeteo>(); var m = b.Joueur.GetComponent<Mouille>(); var gestes = b.Joueur.GetComponent<CorpsEtMeteo>();
            await b.Placer(Ici(2f, 0.05f, 110f), 0f); m.Remettre();
            await EssaisPluie.Temps(b, Ciel.GrandSoleil, 9f); await b.Attendre(1.2f);
            b.Vrai("rien un matin d'été", !c.Chaud && b.Moteur.Souffle.Chaleur == Vector2.one);
            await EssaisPluie.Temps(b, Ciel.Canicule); await b.Attendre(1.2f);
            b.Vrai("canicule, en plein soleil : il a chaud", c.Chaud && b.Moteur.Souffle.Chaleur == CorpsMeteo.EnPleineChaleur, $"{Meteo.Etat.temperature:0.0}°");
            float vie = b.Sante.PointsDeVie;
            b.Moteur.Souffle.Remettre(80f); b.Moteur.Souffle.Changer(-10f); float depense = 80f - b.Moteur.Souffle.Valeur; b.Moteur.Souffle.Remettre(50f); b.Moteur.Souffle.Changer(10f); float repris = b.Moteur.Souffle.Valeur - 50f;
            b.Egal("il dépense 1,25 fois plus", depense, 12.5f, 0.01f); b.Egal("et récupère 0,8 fois", repris, 8f, 0.01f);
            // Le front, puis le col
            bool front = false, col = false; gestes.Maintenant();
            b.OuvrirPlanche(420, 520, 3, 1);
            await b.Jusqua(() => { front |= gestes.EnCours == CorpsEtMeteo.Reaction.Front; col |= gestes.EnCours == CorpsEtMeteo.Reaction.Col; if (gestes.EnCours is CorpsEtMeteo.Reaction.Aucune or CorpsEtMeteo.Reaction.Visiere) gestes.Maintenant(); return front && col; }, 25f);
            b.Vrai("il s'essuie le front et tire sur son col", front && col, $"{front} {col}");
            await b.Attendre(0.75f); b.PhotoMonde(Ici(2.5f, 1.65f, 111.5f), Ici(2f, 1.45f, 110f), 36f);
            await b.Attendre(2f); b.Vrai("les épaules tombent quand il ne bouge pas", gestes.Accable > 0.6f, gestes.Accable); b.PhotoMonde(Ici(4.4f, 1.3f, 111.4f), Ici(2f, 1f, 110f), 42f);
            c.Boire(); await b.Attendre(0.7f); b.Vrai("il boit : retour à la normale", !c.Chaud && c.ABu && b.Moteur.Souffle.Chaleur == Vector2.one);
            typeof(CorpsMeteo).GetField("finBoisson", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(c, -1f);
            await b.Attendre(0.7f); bool encore = c.Chaud; m.Eclabousser(0.8f); await b.Attendre(0.7f); b.Vrai("mouillé aussi", encore && !c.Chaud);
            b.PhotoMonde(Ici(4.4f, 1.3f, 111.4f), Ici(2f, 1f, 110f), 42f); b.Vrai("ses vêtements sont plus sombres", c.Aspect.x > 0.5f, c.Aspect.x); m.Remettre();
            await b.Placer(Ici(5.8f, 0.2f, 20f), 0f); await b.Attendre(0.8f); b.Vrai("à l'ombre aussi", !c.Chaud);
            b.Vrai("aucun dégât", b.Sante.PointsDeVie == vie);
            b.FermerPlanche("corps_chaleur");
        }
        finally { Finir(); }
    }

    [Essai(G, 601)]
    public static async Awaitable LaVilleEnCanicule(Banc b)
    {
        try
        {
            int pannes = 0; bool heures = true; string q = Quartier.De(Ici(0f, 1f, 50f)); const int N = 2000;
            for (int j = 0; j < N; j++) if (CaniculeMeteo.Panne(j, q, out double de, out _)) { pannes++; double h = de - j * 24d; heures &= h >= 14d && h <= 18d; }
            b.Egal("une chance sur quatre de panne", pannes / (float)N, 0.25f, 0.03f); b.Vrai("toujours entre 14 h et 18 h", heures);
            var fiche = GensDEssai.Passant(Ici(5.5f, 0.15f, 40f)).GetComponent<FichePNJ>() ?? FichePNJ.De(Object.FindAnyObjectByType<PedestrianAI>().gameObject);
            await EssaisPluie.Temps(b, Ciel.GrandSoleil); float calme = fiche.Temperament;
            await EssaisPluie.Temps(b, Ciel.Canicule, 14f); float nerveux = fiche.Temperament; HeureJeu.Regler(40, 19f); await b.Image(2);
            b.Vrai("les gens sont plus nerveux de 11 h à 17 h", Mathf.Abs(nerveux - Mathf.Min(1f, calme + 0.15f)) < 0.001f && Mathf.Abs(fiche.Temperament - calme) < 0.001f, $"{calme:0.00} {nerveux:0.00} {fiche.Temperament:0.00}");
            // Une panne prévue, une seule fois
            await b.Placer(Ici(5.6f, 0.2f, 40.5f), 0f);
            int jour = 40; while (!CaniculeMeteo.Panne(jour, q, out _, out _)) jour++;
            CaniculeMeteo.Panne(jour, q, out double debut, out float minutes);
            EssaisCiel.Mettre(Ciel.Canicule, (float)(debut - jour * 24d) - 0.05f, jour); await b.Image(3);
            CaniculeMeteo.Prevoir(jour); int deux = CaniculeMeteo.Prevoir(jour); bool avant = ReseauElectrique.Coupee(q);
            await b.Jusqua(() => ReseauElectrique.Coupee(q), 20f);
            b.Vrai("le quartier perd le courant à l'heure dite, prévu une seule fois", !avant && deux == 0 && ReseauElectrique.Coupee(q) && Mathf.Abs((float)(HeureJeu.Total - debut)) < 0.05f, $"{minutes:0.0} min");
            var clim = Object.FindAnyObjectByType<Climatiseur>(); int g0 = clim.Gouttes; await b.Attendre(2.5f); int sans = clim.Gouttes - g0;
            ReseauElectrique.Retablir(q); await b.Image(3); await b.Attendre(4f);
            b.Vrai("le climatiseur goutte, sauf sans courant", sans == 0 && clim.Gouttes - g0 >= 2, $"{sans}, {clim.Gouttes - g0}");
            var rideau = RideauDeFer.Tous.First(r => (r.transform.position - Ici(7.5f, 2.5f, 50f)).sqrMagnitude < 4f);
            HeureJeu.Regler(jour, 14f); await b.Jusqua(() => rideau.Baisse >= 0.499f, 6f); b.Egal("le rideau à demi baissé", rideau.Baisse, 0.5f, 0.01f);
            b.Vrai("l'eau manque dans les quartiers mal entretenus seulement", CaniculeMeteo.EauCoupee(q) == Quartier.DrainageDe(q) < CaniculeMeteo.DrainageSansEau, $"{Quartier.DrainageDe(q):0}");
        }
        finally { ReseauElectrique.Retablir(Quartier.De(Ici(0f, 1f, 50f))); foreach (var q in Quartier.Noms) ReseauElectrique.Retablir(q); Finir(); }
    }

    [Essai(G, 602)]
    public static async Awaitable LeSableSurLui(Banc b)
    {
        try
        {
            var c = b.Joueur.GetComponent<CorpsMeteo>(); var gestes = b.Joueur.GetComponent<CorpsEtMeteo>();
            await b.Placer(Ici(-14f, 0.2f, 134f), 0f); c.Proprete = 100f; // en plein terrain vague, loin de la ruelle
            await EssaisPluie.Temps(b, Ciel.VentDeSable); await b.Attendre(1.2f);
            b.Vrai("il est dans le sable", c.DansLeSable && VentMeteo.VisagesCouverts, $"poussière {Meteo.Etat.poussiere:0.00}, vent {Meteo.Etat.vent:0}, abrité {CarteAbri.Abrite(b.Pos + Vector3.up * 1.7f)}, {Meteo.Etat.ciel}");
            float Vers(Vector3 v) => Quaternion.LookRotation(v).eulerAngles.y;
            async Awaitable<float> Marche(Vector3 sens)
            {
                await b.Placer(Ici(-14f, 0.2f, 134f), Vers(sens)); await b.Image(5); b.Appuyer(Key.W); await b.Attendre(2.2f); float v = b.Moteur.VitesseSol; return v;
            }
            Vector3 vent = Meteo.Etat.VersOu;
            float dos = await Marche(vent); b.Vrai("dos au vent : rien", c.FaceAuVent < 0.01f && gestes.EnCours != CorpsEtMeteo.Reaction.Bras, c.FaceAuVent); b.ToutRelacher();
            float face = await Marche(-vent); b.Egal("contre le vent : vitesse × 0,85", face / dos, 0.85f, 0.02f);
            b.Vrai("le bras devant le visage", gestes.EnCours == CorpsEtMeteo.Reaction.Bras, gestes.EnCours.ToString());
            b.OuvrirPlanche(420, 520, 3, 1);
            Vector3 p = b.Pos, cote = Vector3.Cross(Vector3.up, -vent);
            b.PhotoMonde(p + cote * 2.2f + Vector3.up * 1.3f - vent * 0.6f, p + Vector3.up * 1.05f, 44f); b.PhotoMonde(p - vent * 2.4f + Vector3.up * 1.5f + cote * 0.7f, p + Vector3.up * 1.25f, 36f);
            b.ToutRelacher(); await b.Attendre(1.5f); b.Vrai("arrêté, il baisse le bras", gestes.EnCours != CorpsEtMeteo.Reaction.Bras && c.FaceAuVent < 0.05f);
            c.Proprete = 100f; Time.captureDeltaTime = 0.25f; float t0 = Time.time; await b.Attendre(60f); float perdu = 100f - c.Proprete, dure = Time.time - t0; int quintes = c.Quintes; Time.captureDeltaTime = 1f / 60f;
            b.Egal("dix points de propreté par minute", perdu / dure * 60f, 10f, 0.3f); b.Vrai("il tousse", quintes > 0, quintes);
            c.Proprete = 15f; await b.Image(3); p = b.Pos; b.PhotoMonde(p + b.Joueur.transform.forward * 2.3f + Vector3.up * 1.4f, p + Vector3.up * 1.05f, 44f); b.FermerPlanche("corps_sable");
            // Armes
            var glock = b.Arme.Fiche != null ? b.Arme.Fiche.Fiabilite : 0f;
            b.Egal("enrayage : × 5 dans le sable", CorpsMeteo.Enrayage(Ici(-14f, 1.4f, 134f)), 5f, 0f); b.Egal("× 1 à l'abri", CorpsMeteo.Enrayage(Ici(11f, 1.4f, 11.5f)), 1f, 0f);
            b.Inventaire.Choisir(1); await b.Attendre(1.2f); bool enrayee = false;
            if (b.Arme.Fiche != null)
            {
                float seul = ConversionStats.ProbabiliteEnrayage(b.Arme.Fiche.Fiabilite); b.Note($"{seul * 100f:0.000} % par tir, {seul * 500f:0.00} % dans le sable");
                b.Arme.tirageEnrayage = () => seul * 3f; b.ClicDroit(true); await b.Attendre(0.8f); b.Arme.Tirer(); await b.Image(2); enrayee = b.Arme.Etat.enrayee;
                b.Arme.Etat.enrayee = false; await EssaisPluie.Temps(b, Ciel.GrandSoleil); await b.Attendre(0.6f); b.Arme.Tirer(); await b.Image(2); bool propre = b.Arme.Etat.enrayee; b.ClicDroit(false); b.Arme.tirageEnrayage = null;
                b.Vrai("le même tirage enraye l'arme dans le sable, pas au soleil", enrayee && !propre, $"{enrayee} {propre}");
            }
            b.Inventaire.Choisir(0);
        }
        finally { b.ToutRelacher(); b.Arme.tirageEnrayage = null; b.Joueur.GetComponent<CorpsMeteo>().Proprete = 100f; Finir(); }
    }

    [Essai(G, 603)]
    public static async Awaitable BordEtCarrelage(Banc b)
    {
        try
        {
            async Awaitable<float> Pendre() { bool ok = await EssaisGrimper.Suspendre(b); b.Moteur.Souffle.Remettre(80f); await b.Attendre(2f); float x = (80f - b.Moteur.Souffle.Valeur) / 2f; b.Joueur.GetComponent<Suspension>().Lacher(); await b.Jusqua(() => b.Moteur.AuSol, 4f); return ok ? x : 0f; }
            float sec = await Pendre();
            await EssaisPluie.Temps(b, Ciel.Pluie); SolMouille.D.humidite = 1f;
            float mouille = await Pendre();
            b.Egal("un bord mouillé coûte 1,5 fois plus de souffle", mouille / Mathf.Max(0.01f, sec), 1.5f, 0.1f);
            var d = b.Joueur.GetComponent<Desequilibre>(); d.enabled = true;
            async Awaitable Virer() { await b.Placer(Ici(-20.5f, 0.2f, 91f), 0f); b.Moteur.Souffle.Remettre(100f); await b.Image(5); b.Appuyer(Key.W, Key.LeftShift); await b.Attendre(1.25f); b.Relacher(Key.W); b.Appuyer(Key.S, Key.D); await b.Attendre(0.7f); b.ToutRelacher(); await b.Attendre(0.8f); }
            int g = d.Derapages, n = d.Nombre; float vie = b.Sante.PointsDeVie;
            EssaisCiel.Mettre(Ciel.GrandSoleil, 14f); SolMouille.Secher(); await b.Image(3); await Virer(); b.Vrai("carrelage sec : rien", d.Derapages == g);
            await EssaisPluie.Temps(b, Ciel.Pluie); SolMouille.D.humidite = 1f; await Virer();
            b.Vrai("mouillé : un dérapage d'avertissement, puis il trébuche", d.Derapages == g + 1 && d.Nombre == n + 1, $"{d.Derapages - g}, {d.Nombre - n}");
            await Virer(); b.Vrai("pas deux fois en une minute", d.Derapages == g + 1 && b.Sante.PointsDeVie >= vie, $"{d.Derapages - g}, vie {vie:0} puis {b.Sante.PointsDeVie:0}");
        }
        finally { b.ToutRelacher(); Finir(); }
    }

    [Essai(G, 604)]
    public static async Awaitable CeQueLaPluieEfface(Banc b)
    {
        Habitacle h = null; GameObject feu = null;
        try
        {
            EtatMeteo E(Ciel c) => FicheMeteo.De(c).Etat(0f);
            b.Vrai("sang et pneus : 60 s sous la pluie, 20 s sous l'orage et le déluge, 2 min dans le sable, jamais par beau temps", Mathf.Abs(1f / TracesEffacees.ParSeconde(E(Ciel.Pluie)) - 60f) < 1f && Mathf.Abs(1f / TracesEffacees.ParSeconde(E(Ciel.Orage)) - 20f) < 1f && Mathf.Abs(1f / TracesEffacees.ParSeconde(E(Ciel.Deluge)) - 20f) < 1f && Mathf.Abs(1f / TracesEffacees.ParSeconde(E(Ciel.VentDeSable)) - 120f) < 1f && TracesEffacees.ParSeconde(E(Ciel.GrandSoleil)) == 0f && TracesEffacees.ParSeconde(E(Ciel.VentFort)) == 0f);
            b.Vrai("le feu : × 0,5, × 0,2, × 1,3, et rien sous un toit", TracesEffacees.DureeDuFeu(E(Ciel.Pluie), false) == 0.5f && TracesEffacees.DureeDuFeu(E(Ciel.Orage), false) == 0.2f && TracesEffacees.DureeDuFeu(E(Ciel.VentFort), false) == 1.3f && TracesEffacees.DureeDuFeu(E(Ciel.VentDeSable), false) == 1.3f && TracesEffacees.DureeDuFeu(E(Ciel.Pluie), true) == 1f && TracesEffacees.DureeDuFeu(E(Ciel.GrandSoleil), false) == 1f);
            await b.Placer(Ici(2f, 0.05f, 24f), 0f); Sang.ToutEffacer(); TracesPneus.Effacer();
            await EssaisPluie.Temps(b, Ciel.Couvert);
            // Des traces de pneus, dehors
            h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 30f)); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(20);
            h.Conduite.Corps.linearVelocity = Vector3.forward * (60f / 3.6f); b.Appuyer(Key.Space); await b.Attendre(1.6f); b.ToutRelacher();
            int pneus = TracesPneus.Nombre;
            for (int i = 0; i < 6; i++) Sang.Goutter(Ici(-2f + i * 0.4f, 0.1f, 24f), 0.2f);       // dehors
            for (int i = 0; i < 4; i++) Sang.Goutter(Ici(5.8f, 0.2f, 18.5f + i), 0.2f);          // sous l'arrêt de bus
            await b.Attendre(1f); int sang = Sang.NombreAuSol;
            b.Vrai("par temps sec, tout reste", sang == 10 && pneus > 5, $"{sang} taches, {pneus} traces");
            await EssaisPluie.Temps(b, Ciel.Orage); Time.captureDeltaTime = 0.1f; await b.Attendre(25f); Time.captureDeltaTime = 1f / 60f;
            b.Vrai("sous l'orage, le sang et les pneus partent dehors, le sang reste sous l'abri", Sang.NombreAuSol == 4 && TracesPneus.Nombre == 0, $"{Sang.NombreAuSol}, {TracesPneus.Nombre}");
        }
        finally { Sang.ToutEffacer(); TracesPneus.Effacer(); if (h != null) EssaisVoiture.Ranger(b, h); Finir(feu); }
    }

    // ------------------------------------------------------------------
    // La buée
    // ------------------------------------------------------------------

    [Essai(G, 610)]
    public static async Awaitable LaBueeSeCalcule(Banc b)
    {
        float Minutes(float temp, int gens, float mouille, float ouverte = 0f) { float v = 0f, t = 0f; const float pas = 0.5f / 60f; while (v < 1f && t < 30f) { v += Buee.ParMinute(temp, gens, mouille, ouverte, false) * pas; if (v < 0f) v = 0f; t += pas; } return t; }
        b.Egal("seul et sec : dix minutes", Minutes(8f, 1, 0f), 10f, 0.05f);
        float m = Minutes(8f, 1, 1f); b.Vrai("seul et trempé : un peu moins de trois minutes", m is > 2.6f and < 3f, m);
        b.Vrai("à quatre, plus vite", Minutes(8f, 4, 0f) < 2.6f); b.Vrai("aucune à 15° et plus", Minutes(15f, 4, 1f) >= 30f && Minutes(25f, 1, 1f) >= 30f); b.Vrai("ni vitre à demi ouverte, ni voiture vide", Minutes(5f, 2, 1f, 0.5f) >= 30f && Minutes(5f, 0, 1f) >= 30f);
        b.Egal("la ventilation : -0,5 par minute", Buee.ParMinute(5f, 2, 1f, 0f, true), -0.5f, 0.001f); b.Egal("une vitre à moitié ouverte : -1", Buee.ParMinute(5f, 2, 1f, 0.5f, false), -1f, 0.001f);
        b.Vrai("la vapeur devant la bouche : rien à 12°, tout à 4°", VapeurBouche.Force(12f) == 0f && VapeurBouche.Force(20f) == 0f && VapeurBouche.Force(4f) == 1f && VapeurBouche.Force(-2f) == 1f && VapeurBouche.Force(8f) is > 0.3f and < 0.7f);
        await b.Image();
    }

    [Essai(G, 611)]
    public static async Awaitable IlEssuieLaBuee(Banc b)
    {
        Habitacle h = null;
        try
        {
            await b.Placer(Ici(-2f, 0.05f, 172f), 0f); await Froid(b);
            h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 172f)); var buee = h.GetComponent<Buee>(); var gestes = b.Joueur.GetComponent<GestesHabitacle>(); var m = b.Joueur.GetComponent<Mouille>();
            m.Eclabousser(1f); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Attendre(2.5f);
            float t0 = Time.time, v0 = buee.Valeur; await b.Attendre(6f); b.Egal("trempé, seul, il fait froid : 0,35 par minute", (buee.Valeur - v0) / (Time.time - t0) * 60f, Buee.Montee(1, m.Valeur), 0.02f); b.Note($"{Meteo.Etat.temperature:0.0}°, {buee.Personnes} à bord, mouillé {m.Valeur:0.00}");
            b.OuvrirPlanche(560, 380, 3, 3);
            Vector3 Dehors(float x, float y, float z) => h.transform.TransformPoint(x, y, z);
            void Yeux() => b.PhotoMonde(Dehors(-0.36f, 1.14f, 0.12f), Dehors(-0.30f, 1.06f, 1.2f), 74f);
            buee.Valeur = 0.25f; await b.Image(3); Yeux(); b.PhotoMonde(Dehors(-1.6f, 1.6f, 3.6f), Dehors(-0.2f, 1.1f, 0.4f), 40f); b.PhotoMonde(Dehors(-3.2f, 1.5f, 0.4f), Dehors(0f, 1.1f, 0f), 42f);
            buee.Valeur = 0.49f; await b.Image(2);
            var e = h.GetComponent<EquipementVoiture>(); b.Vrai("pas encore gêné", gestes.EnCours(1) == null);
            buee.Valeur = 0.62f; bool geste = false; await b.Jusqua(() => geste = gestes.EnCours(1) == "essuyer la buée", 8f);
            b.Vrai("à 0,5 il essuie de lui-même", geste);
            await b.Jusqua(() => gestes.Touche(1), 2f); float debut = Time.time; await b.Attendre(0.4f); float manque = b.Joueur.GetComponent<CorpsConducteur>().Mains[1].Manque; Yeux(); b.PhotoMonde(Dehors(-0.9f, 1.5f, 2.6f), Dehors(-0.35f, 1.15f, 0.5f), 40f); b.PhotoMonde(Dehors(0.35f, 1.25f, -0.1f), Dehors(-0.3f, 1.1f, 0.8f), 60f);
            await b.Jusqua(() => !gestes.Touche(1), 3f); float dure = Time.time - debut; b.Egal("en 0,8 s", dure, 0.8f, 0.12f); b.Vrai("la main touche la vitre", manque < 0.03f, $"{manque * 100f:0.0} cm");
            b.Vrai("la trace reste", buee.Trace(Buee.Place.PareBrise) > 0.95f && buee.PointsTraces(Buee.Place.PareBrise) > 8, buee.PointsTraces(Buee.Place.PareBrise));
            await b.Jusqua(() => buee.Ventilation, 3f); b.Vrai("puis il met la ventilation", buee.Ventilation); await b.Attendre(0.8f);
            Yeux(); b.PhotoMonde(Dehors(-1.1f, 1.5f, 2.9f), Dehors(-0.3f, 1.15f, 0.5f), 40f);
            v0 = buee.Valeur; t0 = Time.time; await b.Attendre(6f); b.Egal("elle recule de 0,5 par minute", (v0 - buee.Valeur) / (Time.time - t0) * 60f, 0.5f, 0.03f);
            // Les balais n'y font rien
            buee.Ventilation = false; buee.Valeur = 0.45f; for (int i = 0; i < 2; i++) e.ReglerLesEssuieGlaces(); await b.Attendre(3f); b.Vrai("les balais n'y font rien", buee.Valeur >= 0.45f, buee.Valeur);
            buee.Valeur = 0.45f; buee.Ventilation = true; Time.captureDeltaTime = 0.1f; await b.Attendre(45f); Time.captureDeltaTime = 1f / 60f; b.Vrai("la trace se rembue en 45 s", buee.Trace(Buee.Place.PareBrise) <= 0f);
            // Qui est dedans ?
            buee.Ventilation = true; buee.Valeur = 0.8f; await b.Image(3); b.Egal("un témoin est gêné de 20", Buee.GeneDe(b.Joueur.gameObject), 20f, 0f); b.Vrai("on ne voit plus qui conduit", JoueurDansLaRue.Lire().embuee && SensMeteo.Certitude(5f, 40f, false) - SensMeteo.Certitude(5f, 40f, false, 0f, 20f) > 14f);
            b.PhotoMonde(Dehors(-3.2f, 1.5f, 0.4f), Dehors(0f, 1.1f, 0f), 42f); b.FermerPlanche("corps_buee");
            await EssaisPluie.Temps(b, Ciel.GrandSoleil); buee.Ventilation = false; v0 = buee.Valeur; await b.Attendre(3f); b.Vrai("par temps doux, elle s'en va", buee.Valeur < v0 && !m.SansAir, buee.Valeur);
        }
        finally { b.Joueur.GetComponent<Mouille>().Remettre(); if (h != null) EssaisVoiture.Ranger(b, h); Finir(); }
    }

    [Essai(G, 612)]
    public static async Awaitable LePassagerDessine(Banc b)
    {
        Habitacle h = null; PassagerVoiture p = null;
        try
        {
            await b.Placer(Ici(-2f, 0.05f, 172f), 0f); await Froid(b);
            h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 172f)); var v = h.GetComponent<EnterableVehicle>(); var buee = h.GetComponent<Buee>();
            b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(v); p = EssaisPassager.Creer(h.transform.TransformPoint(2f, 0f, 0f), 0f); await b.Image(3); p.AssoirToutDeSuite(v); await b.Attendre(1.5f);
            b.Egal("ils sont deux à respirer", buee.Personnes, 2);
            buee.Ventilation = true; buee.Valeur = 0.95f; await b.Image(3);
            b.Vrai("il commence un dessin", p.DessinerSurLaVitre() && p.EnCours(1) == "dessiner");
            Vector3 Dehors(float x, float y, float z) => h.transform.TransformPoint(x, y, z);
            b.OuvrirPlanche(480, 400, 4, 1); await b.Attendre(1.6f); b.PhotoMonde(Dehors(-0.1f, 1.3f, -0.15f), Dehors(0.75f, 1.05f, 0.35f), 60f);
            await b.Jusqua(() => p.EnCours(1) == null, 9f); int points = buee.PointsTraces(Buee.Place.Droite); b.Vrai("un visage : le tour, les yeux, le sourire", p.EnCours(1) == null && points > 18, points);
            await b.Attendre(0.6f); b.PhotoMonde(Dehors(2.1f, 1.25f, 0.5f), Dehors(0.7f, 1.08f, 0.3f), 34f);
            Time.captureDeltaTime = 0.1f; await b.Attendre(46f); b.Vrai("rembué en 45 s", buee.Trace(Buee.Place.Droite) <= 0f);
            buee.Valeur = 0.02f; await b.Attendre(1f); buee.Ventilation = false; buee.Valeur = 0.195f; await b.Jusqua(() => buee.Valeur > 0.2f, 10f); await b.Attendre(0.5f); Time.captureDeltaTime = 1f / 60f;
            b.Vrai("à la buée suivante, le dessin réapparaît", buee.Trace(Buee.Place.Droite) > 0.7f, buee.Trace(Buee.Place.Droite)); buee.Valeur = 0.85f; await b.Image(3); b.PhotoMonde(Dehors(2.1f, 1.25f, 0.5f), Dehors(0.7f, 1.08f, 0.3f), 34f);
            // Le café, l'hiver, avec deux clients
            GensDEssai.Passant(Ici(8.8f, 0.2f, 90f), 0f, 1f); GensDEssai.Passant(Ici(9.2f, 0.2f, 92.2f), 200f, 1f); await b.Attendre(1.2f); b.PhotoMonde(Ici(3.6f, 1.7f, 89f), Ici(7.7f, 1.6f, 91.2f), 52f); b.FermerPlanche("corps_dessin");
            var vitre = Object.FindAnyObjectByType<VitreEmbuee>(); b.Vrai("la vitrine du café est embuée", vitre.Valeur > 0.5f, vitre.Valeur);
            await EssaisPluie.Temps(b, Ciel.GrandSoleil); await b.Attendre(1.3f); b.Vrai("pas l'été", vitre.Valeur == 0f);
        }
        finally { if (p != null) { p.DescendreToutDeSuite(); Object.Destroy(p.gameObject); } if (h != null) EssaisVoiture.Ranger(b, h); Finir(); }
    }

    [Essai(G, 613)]
    public static async Awaitable LeSouffleSeVoit(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 76f), 0f); await EssaisPluie.Temps(b, Ciel.GrandSoleil); await b.Attendre(2f);
            b.Vrai("aucune vapeur par temps doux", VapeurBouche.Suivies == 0);
            var passant = GensDEssai.Passant(Ici(3.2f, 0.1f, 78.5f), 200f, 1f);
            EssaisCiel.Mettre(Ciel.Nuageux, 7f, 40, Saison.Hiver); SolMouille.Secher(); await b.Attendre(2.5f);
            float f = VapeurBouche.Force(Meteo.Etat.temperature); b.Note($"{Meteo.Etat.temperature:0.0}°, force {f:0.00}");
            b.Vrai("par grand froid, on suit le joueur et le passant", VapeurBouche.Suivies == 2, VapeurBouche.Suivies);
            var r = b.Joueur.GetComponent<Respiration>(); b.Moteur.Souffle.Remettre(100f); await b.Attendre(5f);
            int n = VapeurBouche.Nuages(b.Joueur); await b.Attendre(16f); int repos = VapeurBouche.Nuages(b.Joueur) - n;
            b.Vrai("au repos : au rythme de sa respiration", Mathf.Abs(repos - r.ParMinute * 16f / 60f) <= 1.2f, $"{repos} en 16 s, {r.ParMinute:0} par minute");
            b.OuvrirPlanche(480, 420, 4, 1);
            async Awaitable Photo(Vector3 de) { await b.Jusqua(() => r.Poumons > 0.95f, 5f); await b.Jusqua(() => r.Poumons < 0.1f, 5f); b.PhotoMonde(de, b.Joueur.GetComponent<Squelette>().Tete.position + b.Joueur.transform.forward * 0.25f, 32f); }
            await Photo(Ici(3.7f, 1.55f, 76.9f));
            n = VapeurBouche.Nuages(b.Joueur); for (float t = 0f; t < 10f; t += Time.deltaTime) { b.Moteur.Souffle.Remettre(8f); await b.Image(); } int essouffle = VapeurBouche.Nuages(b.Joueur) - n;
            b.Vrai("essoufflé : bien plus vite", essouffle * 1.6f > repos * 1.8f, $"{essouffle} en 10 s"); await Photo(Ici(3.7f, 1.55f, 76.9f));
            b.Vrai("le passant souffle aussi", VapeurBouche.Nuages(passant) > 3);
            // Se cacher
            b.Moteur.Souffle.Remettre(100f); float debout = VapeurBouche.Visible(b.Joueur); await b.Taper(Key.C); await b.Attendre(4.5f); float cache = VapeurBouche.Visible(b.Joueur);
            b.Vrai("accroupi et immobile trois secondes, on ne la voit presque plus", b.Moteur.EstAccroupi && cache < debout * 0.1f, $"{debout:0.00} {cache:0.00}");
            bool cacheOk = !VapeurBouche.Trahit(b.Joueur, Ici(2f, 1.6f, 80f), true); await b.Taper(Key.C); await b.Attendre(1.2f);
            b.Vrai("debout, un garde à 4 m la voit si une lampe l'éclaire, pas dans le noir, ni à 8 m", cacheOk && VapeurBouche.Trahit(b.Joueur, Ici(2f, 1.6f, 80f), true) && !VapeurBouche.Trahit(b.Joueur, Ici(2f, 1.6f, 80f), false) && !VapeurBouche.Trahit(b.Joueur, Ici(2f, 1.6f, 84f), true));
            // La nuit, sous un lampadaire
            await b.Placer(Ici(3.6f, 0.05f, 68.6f), 0f); EssaisCiel.Mettre(Ciel.Nuageux, 23f, 40, Saison.Hiver); await b.Attendre(2f); await Photo(Ici(5.1f, 1.6f, 69.7f));
            b.FermerPlanche("corps_vapeur");
            SousTitres.Dire("Toi", "Il fait un froid de canard, et toi tu veux marcher.", 4f, b.Joueur.transform); b.Vrai("la phrase coupe la vapeur de celui qui parle", SousTitres.Parle(b.Joueur.transform) && !SousTitres.Parle(passant.transform)); SousTitres.Effacer();
        }
        finally { Finir(); }
    }
}
