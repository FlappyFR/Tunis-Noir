using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Le vent fort et le vent de sable (docs/METEO.md, partie 2).</summary>
public static class EssaisVent
{
    private const string G = "Vent";
    private static Vector3 Ici(float x, float y, float z) => EssaisPluie.Ici(x, y, z);
    private static void Finir(params GameObject[] aussi)
    {
        foreach (var o in aussi) if (o != null) Object.DestroyImmediate(o);
        foreach (var p in PointDeChute.Tous) p.Remettre();
        GensDEssai.Vider(); EssaisPluie.Rendre();
    }

    [Essai(G, 590)]
    public static async Awaitable LesRafales(Banc b)
    {
        try
        {
            float min = 9f, max = 0f, somme = 0f, saut = 0f, avant = VentMeteo.Rafale(0f); const int N = 20000;
            for (int i = 0; i < N; i++) { float r = VentMeteo.Rafale(i * 0.05f); min = Mathf.Min(min, r); max = Mathf.Max(max, r); somme += r; saut = Mathf.Max(saut, Mathf.Abs(r - avant)); avant = r; }
            b.Vrai("les rafales vont de 0,6 à 1,3", min >= 0.6f && min < 0.66f && max <= 1.3f && max > 1.24f, $"{min:0.00} à {max:0.00}");
            b.Egal("autour de la force annoncée", somme / N, 0.95f, 0.06f);
            b.Vrai("sans à-coup", saut < 0.08f, saut);
            await b.Placer(Ici(2f, 0.05f, 62f), 0f); await EssaisPluie.Temps(b, Ciel.GrandSoleil);
            b.Vrai("rien par beau temps", VentMeteo.Moment == 1f && !MurDeSable.Montre && ReagitAuSillage.EnMouvement == 0, $"rafale {VentMeteo.Moment:0.00}, mur {MurDeSable.Montre}, objets qui bougent {ReagitAuSillage.EnMouvement}");
            await EssaisPluie.Temps(b, Ciel.VentFort); await b.Attendre(1f);
            // Derrière un immeuble, le vent est coupé
            Vector3 dos = Meteo.Etat.VersOu; var centre = Ici(11.8f, 1.5f, 44f); var abri = centre + dos * 14f; bool mur = Physics.Raycast(abri, -dos, 16f);
            b.Vrai("un mur coupe le vent, la rue ouverte non", VentMeteo.Coupe(abri) == mur && mur && !VentMeteo.Coupe(Ici(2f, 6f, 90f)));
            // Quand arrive le sable ?
            Meteo.VerrouillerMeteo(Ciel.VentDeSable, "essai"); float dans = VentMeteo.Chercher(HeureJeu.Total); double t0 = HeureJeu.Total;
            float lu = Meteo.A(t0 + dans / 3600d * HeureJeu.Vitesse).poussiere;
            b.Vrai("l'arrivée du sable se calcule d'avance", dans is > 10f and < 120f && Mathf.Abs(lu - VentMeteo.SeuilDuSable) < 0.02f, $"{dans:0.0} s, poussière {lu:0.00}");
        }
        finally { Meteo.LibererMeteo(); Finir(); }
    }

    [Essai(G, 591)]
    public static async Awaitable ToutBatAuVent(Banc b)
    {
        try
        {
            await b.Placer(Ici(3f, 0.05f, 53f), 0f); await EssaisPluie.Temps(b, Ciel.Couvert); await b.Attendre(1f); await b.Jusqua(() => ReagitAuSillage.EnMouvement == 0 && Object.FindObjectsByType<AuVent>(FindObjectsInactive.Exclude).All(x => x.Ecart == 0f), 40f); // l'enseigne se balance encore de l'essai d'avant
            Vector3 coin = Ici(0f, 0f, 48f); T[] La<T>(System.Collections.Generic.IEnumerable<T> l) where T : Component => l.Where(x => (x.transform.position - coin).sqrMagnitude < 1600f).ToArray();
            var etoffes = La(ReagitAuSillage.Tous.Where(x => x.Quoi == ReagitAuSillage.Genre.Etoffe)); var papiers = La(ReagitAuSillage.Tous.Where(x => x.Quoi is not (ReagitAuSillage.Genre.Etoffe or ReagitAuSillage.Genre.Pigeon)));
            var places = papiers.Select(p => p.transform.position).ToArray(); var parasols = La(Object.FindObjectsByType<Parasol>(FindObjectsInactive.Exclude));
            var bat = La(Object.FindObjectsByType<AuVent>(FindObjectsInactive.Exclude)); AuVent Un(AuVent.Genre g) => bat.First(x => x.genre == g);
            b.Vrai("rien ne bouge par temps calme, les parasols sont ouverts", etoffes.Length == 4 && papiers.Length > 10 && etoffes.All(x => x.Gonflement == 0f) && bat.All(x => x.Ecart == 0f) && parasols.Length == 2 && parasols.All(p => !p.Ferme), $"{etoffes.Length} étoffes ({string.Join(" ", etoffes.Select(x => x.Gonflement.ToString("0.000")))}), {papiers.Length} papiers, {parasols.Length} parasols ({parasols.Count(p => p.Ferme)}), écarts {string.Join(" ", bat.Select(x => x.Ecart.ToString("0.0")))}, {Meteo.Etat.vent:0} km/h");
            EssaisCiel.Mettre(Ciel.VentFort, 14f); await b.Image(2);
            float linge = 0f, enseigne = 0f, palmier = 0f; int enLAir = 0;
            for (float t = 0f; t < 34f; t += Time.deltaTime) { await b.Image(); linge = Mathf.Max(linge, etoffes.Max(x => Mathf.Abs(x.Gonflement))); enseigne = Mathf.Max(enseigne, Mathf.Abs(Un(AuVent.Genre.Enseigne).Ecart)); palmier = Mathf.Max(palmier, Un(AuVent.Genre.Palmier).Ecart); enLAir = Mathf.Max(enLAir, ReagitAuSillage.EnMouvement); }
            b.Vrai("le linge se gonfle", linge is > 0.15f and < 0.8f, linge);
            b.Vrai("l'enseigne se balance, le palmier plie", enseigne > 3f && palmier is > 3f and < 30f, $"{enseigne:0.0}°, {palmier:0.0}°");
            b.Vrai("le volet claque", Un(AuVent.Genre.Volet).Bruits > 0, Un(AuVent.Genre.Volet).Bruits);
            b.Vrai("des papiers et des sacs s'envolent, douze objets au plus", enLAir is > 4 and <= 12 && papiers.Where((p, i) => (p.transform.position - places[i]).sqrMagnitude > 4f).Any(), enLAir);
            await b.Jusqua(() => parasols.All(p => p.Repli >= 1f), 40f);
            b.Vrai("le serveur a fermé les parasols", parasols.All(p => p.Ferme && p.Repli >= 1f));
            b.OuvrirPlanche(620, 420, 3, 1); b.PhotoMonde(Ici(2.2f, 1.7f, 55f), Ici(7f, 2.0f, 61.5f), 62f); b.PhotoMonde(Ici(0f, 1.7f, 40f), Ici(7f, 2.4f, 47f), 62f); b.PhotoMonde(Ici(1f, 1.7f, 31f), Ici(-5f, 1.3f, 36.5f), 60f); b.FermerPlanche("vent_rue");
            EssaisCiel.Mettre(Ciel.Couvert, 14f);
            await b.Jusqua(() => ReagitAuSillage.EnMouvement == 0 && bat.All(x => x.Ecart == 0f), 25f);
            b.Vrai("puis tout se calme", ReagitAuSillage.EnMouvement == 0 && bat.All(x => x.Ecart == 0f), $"{ReagitAuSillage.EnMouvement}, {string.Join(" ", bat.Select(x => x.Ecart.ToString("0.0")))}");
            await b.Jusqua(() => parasols.All(p => p.Repli <= 0f), 40f); b.Vrai("et les parasols rouvrent", parasols.All(p => p.Repli <= 0f));
        }
        finally { Finir(); }
    }

    [Essai(G, 592)]
    public static async Awaitable IlCourtApresSonChapeau(Banc b)
    {
        try
        {
            await b.Placer(Ici(3f, 0.05f, 84f), 0f); await EssaisPluie.Temps(b, Ciel.VentFort);
            var p = GensDEssai.Passant(Ici(0f, 0.1f, 95f), 0f, 30f); await b.Attendre(1.5f);
            await b.Jusqua(() => ChapeauEnvole.EnCours != null || ChapeauEnvole.Lancer(b.Joueur.transform.position + Vector3.up), 15f);
            b.Note($"{p.CurrentState}, {(p.TryGetComponent<PassantMeteo>(out var pm) ? pm.Actuelle.ToString() : "-")}, coupé {VentMeteo.Coupe(p.transform.position + Vector3.up * 1.6f)}, à {(p.transform.position - b.Joueur.transform.position).magnitude:0.0} m");
            int avant = ChapeauEnvole.Rattrapes; var c = ChapeauEnvole.EnCours; b.Vrai("le vent emporte un chapeau", c != null);
            if (c == null) return;
            Vector3 depart = c.Place; float loin = 0f, haut = 0f; b.OuvrirPlanche(520, 420, 3, 1); bool vu = false;
            for (float t = 0f; t < 25f && ChapeauEnvole.Rattrapes == avant && c != null; t += Time.deltaTime) { await b.Image(); if (c == null) break; loin = Mathf.Max(loin, Vector3.ProjectOnPlane(c.Place - depart, Vector3.up).magnitude); haut = c.Place.y; if (!vu && t > 1.8f) { vu = true; Vector3 m = (c.Place + p.transform.position) * 0.5f; b.PhotoMonde(m + new Vector3(4.5f, 1.4f, -1.5f), m + Vector3.up * 0.6f, 55f); } }
            b.Vrai("il roule plus loin", loin > 2f, loin);
            b.Vrai("son propriétaire le rattrape et le remet", ChapeauEnvole.Rattrapes == avant + 1);
            await b.Attendre(1f); Vector3 tete = p.transform.position + Vector3.up * 1.6f; b.PhotoMonde(tete + p.transform.forward * 1.3f + p.transform.right * 0.5f + Vector3.up * 0.1f, tete, 32f); b.PhotoMonde(tete - p.transform.right * 1.3f + Vector3.up * 0.2f, tete, 32f); b.FermerPlanche("vent_chapeau");
        }
        finally { Finir(); }
    }

    [Essai(G, 593)]
    public static async Awaitable UneEnseigneTombe(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 26f), -90f); await EssaisPluie.Temps(b, Ciel.Couvert);
            var ici = PointDeChute.Tous.Where(x => Quartier.De(x.transform.position) == Quartier.De(Ici(0f, 0f, 50f))).ToArray(); int un = 0, deux = 0, autre = 0;
            for (int j = 0; j < 200; j++) { int n = ici.Count(x => PointDeChute.Condamnee(x, j)); if (n == 1) un++; else if (n == 2) deux++; else autre++; }
            b.Vrai("une ou deux par quartier et par tempête", ici.Length >= 3 && un > 60 && deux > 60 && autre == 0, $"{un} fois une, {deux} fois deux, {autre}");
            var p = ici.First(x => x.name == "Enseigne mal fixée");
            // Quelqu'un est dessous : elle attend
            var dessous = GensDEssai.Passant(Ici(-6.7f, 0.2f, 26.2f), 0f, 0.3f); await b.Attendre(0.3f); Vector3 poste = Ici(-6.7f, 0.2f, 26.2f);
            p.Grincer(); for (float t = 0f; t < 4.5f; t += Time.deltaTime) { await b.Image(); dessous.Aller(poste, 1f, 0.3f); }
            b.Vrai("elle grince, mais ne tombe sur personne", p.Actuelle == PointDeChute.Phase.Grince);
            GensDEssai.Vider(); await b.Jusqua(() => p.Actuelle == PointDeChute.Phase.Tombe, 3f); await b.Attendre(2.5f);
            b.Vrai("elle tombe, après au moins 3 s d'avertissement", p.Prevenu >= 3f && p.transform.position.y < 0.9f, $"{p.Prevenu:0.0} s, à {p.transform.position.y:0.00} m");
            b.OuvrirPlanche(620, 420, 1, 1); b.PhotoMonde(Ici(-2.5f, 1.7f, 23f), Ici(-6.2f, 0.6f, 26.5f), 55f); b.FermerPlanche("vent_enseigne");
            // Le lendemain, quelqu'un l'a ramassée
            HeureJeu.Avancer(25d); await b.Placer(Ici(2f, 0.05f, 120f), 0f); await b.Jusqua(() => p.Actuelle == PointDeChute.Phase.EnPlace, 4f);
            b.Vrai("le lendemain, elle est réparée, hors de vue", p.Actuelle == PointDeChute.Phase.EnPlace);
            // Le joueur reste dessous malgré le bruit
            await b.Placer(Ici(-6.7f, 0.2f, 26.2f), 90f); await b.Attendre(0.4f); var s = b.Joueur.GetComponent<Sante>(); float vie = s.PointsDeVie;
            p.Grincer(); await b.Jusqua(() => p.Actuelle == PointDeChute.Phase.Tombe, 5f); await b.Attendre(1.5f);
            b.Vrai("le joueur resté dessous a mal, et survit", vie - s.PointsDeVie is > 5f and <= 15.1f && s.PointsDeVie > 0f, vie - s.PointsDeVie);
        }
        finally { Finir(); }
    }

    [Essai(G, 594)]
    public static async Awaitable LeChehili(Banc b)
    {
        try
        {
            await b.Placer(Ici(2f, 0.05f, 60f), 180f); EssaisCiel.Mettre(Ciel.GrandSoleil, 14f); SolMouille.Secher();
            Climat.Imposer(40, Ciel.VentDeSable, 15f, 4f); HeureJeu.Regler(40, 12.8f); await b.Attendre(1.2f); await b.Jusqua(() => RideauDeFer.Tous.All(r => r.Baisse == 0f), 30f); HeureJeu.Regler(40, 12.8f); await b.Attendre(1.2f);
            float dans = VentMeteo.SableDans, d0 = MurDeSable.Distance; var rideau = RideauDeFer.Tous.OrderBy(r => (r.transform.position - Ici(7.5f, 2.5f, 50f)).sqrMagnitude).First();
            var passant = GensDEssai.Passant(Ici(1f, 0.1f, 55f), 0f, 15f);
            b.Vrai("il s'annonce plusieurs minutes avant", dans is > 150f and < 420f && !VentMeteo.VisagesCouverts && rideau.Baisse == 0f, $"dans {dans:0} s, mur à {d0:0} m");
            b.OuvrirPlanche(620, 400, 4, 2); async Awaitable Voir(float s) { double t = HeureJeu.Total + (VentMeteo.SableDans - s) / 3600d * HeureJeu.Vitesse; HeureJeu.Regler(40, (float)(t - 960d)); await b.Attendre(1.3f); b.PhotoMonde(Ici(1f, 1.7f, 62f), Ici(0.2f, 3.6f, 40f), 62f); }
            await Voir(200f); await Voir(90f);
            b.Vrai("les commerçants sont prévenus avant lui", VentMeteo.SableArrive && Meteo.Etat.poussiere < VentMeteo.SeuilDuSable);
            float vu = VentMeteo.SableDans, mur = MurDeSable.Distance; await b.Attendre(4f);
            b.Egal("le mur avance de 12 m par seconde", (mur - MurDeSable.Distance) / 4f, MurDeSable.Allure, 1.2f);
            await b.Jusqua(() => rideau.Baisse >= 1f, 40f); b.Vrai("le rideau est baissé avant qu'il arrive", rideau.Baisse >= 1f && Meteo.Etat.poussiere < VentMeteo.SeuilDuSable, $"{rideau.Baisse:0.00}, encore {VentMeteo.SableDans:0} s");
            if (VentMeteo.SableDans > 26f) await Voir(25f); else b.PhotoMonde(Ici(1f, 1.7f, 62f), Ici(0.2f, 3.6f, 40f), 62f);
            await b.Jusqua(() => VentMeteo.VisagesCouverts, 40f); await b.Attendre(1.2f); b.PhotoMonde(Ici(1f, 1.7f, 62f), Ici(0.2f, 0.2f, 52f), 62f);
            b.Vrai("il est là : plus de mur, tout le monde se couvre le visage", !MurDeSable.Montre && VentMeteo.SableDans <= 0f && TissuVisage.Portes >= 2 && passant.TryGetComponent<TissuVisage>(out _) && b.Joueur.TryGetComponent<TissuVisage>(out _), TissuVisage.Portes);
            b.Vrai("et plus personne ne reconnaît personne", ApparenceDuJoueur.VisageCache);
            HeureJeu.Regler(40, 16.5f); await b.Attendre(1.5f); b.PhotoMonde(Ici(1f, 1.7f, 62f), Ici(0.2f, 1.6f, 40f), 62f);
            Vector3 tete = passant.transform.position + Vector3.up * 1.58f; b.PhotoMonde(tete + passant.transform.forward * 1.1f + passant.transform.right * 0.6f, tete, 34f); Vector3 moi = b.Joueur.transform.position + Vector3.up * 1.58f; b.PhotoMonde(moi + b.Joueur.transform.forward * 1.1f - b.Joueur.transform.right * 0.6f, moi, 34f); b.FermerPlanche("vent_sable");
            EssaisCiel.Mettre(Ciel.GrandSoleil, 14f, 41); await b.Attendre(1.5f);
            b.Vrai("après, les tissus tombent et on se reconnaît", TissuVisage.Portes == 0 && !ApparenceDuJoueur.VisageCache, TissuVisage.Portes);
            await b.Jusqua(() => rideau.Baisse <= 0f, 30f); b.Vrai("le rideau remonte", rideau.Baisse <= 0f);
            // Pendant une coupure de courant, il reste où il est
            ReseauElectrique.Couper(Quartier.De(rideau.transform.position), HeureJeu.Total, 6f, "essai"); rideau.Impose = true; await b.Attendre(6f); bool bloque = rideau.Baisse == 0f;
            ReseauElectrique.Retablir(Quartier.De(rideau.transform.position)); await b.Jusqua(() => rideau.Baisse >= 1f, 30f); b.Vrai("électrique, il attend le courant", bloque && rideau.Baisse >= 1f); rideau.Impose = false;
        }
        finally { Finir(); }
    }

    [Essai(G, 595)]
    public static async Awaitable LePareBriseEnsable(Banc b)
    {
        Habitacle h = null; var gares = new GameObject[3];
        try
        {
            await b.Placer(Ici(-6f, 0.2f, 74f), 0f); await EssaisPluie.Temps(b, Ciel.Couvert);
            for (int i = 0; i < 3; i++) gares[i] = EssaisVie.Voiture("Carthago406/Carthago406", Ici(2.4f, 0.1f, 97f + i * 5.4f));
            h = await EssaisVoiture.Auto(b, Ici(2f, 0.06f, 84f)); b.Joueur.GetComponent<PlayerVehicleInteraction>().MonterToutDeSuite(h.GetComponent<EnterableVehicle>()); await b.Image(15);
            var v = h.GetComponent<PareBriseSale>(); var eq = h.GetComponent<EquipementVoiture>();
            SolMouille.D.sable = 1f; await b.Attendre(1.6f);
            b.Vrai("le sable couvre le pare-brise", v.Sable > 0.9f && v.Visible > 0.6f, $"{v.Sable:0.00}, {v.Visible:0.00}");
            b.OuvrirPlanche(620, 400, 3, 1); void Devant() { Vector3 p = h.transform.position; b.PhotoMonde(p + h.transform.forward * 3.3f + Vector3.up * 1.7f, p + h.transform.forward * 0.8f + Vector3.up * 1.05f, 42f); } Devant();
            int avant = v.Grincements; await b.Taper(Key.O); await b.Attendre(5f); float un = v.Essuye(0);
            b.Vrai("à sec, les balais grincent et étalent", v.Grincements - avant >= 3 && un is > 0.05f and < 0.75f, $"{v.Grincements - avant} grincements, {un:0.00} essuyé"); Vector3 yeux = h.transform.TransformPoint(-0.35f, 1.15f, -0.25f); b.PhotoMonde(yeux, yeux + h.transform.forward * 5f, 60f); for (int i = 0; i < 4 && eq.EssuieGlaces != 0; i++) { await b.Taper(Key.O); await b.Attendre(1.2f); }
            // Après la tempête, un enfant est passé
            var ecrit = gares.Select(g => g.GetComponent<PareBriseSale>()).ToArray(); await b.Attendre(1.5f); int avec = ecrit.Count(x => x.Mot > 0f);
            var numeros = string.Join(" ", ecrit.Select(x => IdentiteVehicule.De(x).Numero / 7 % 3)); b.Vrai("sur certaines voitures garées, on a écrit dans la poussière", ecrit.All(x => x.Mot > 0f == (IdentiteVehicule.De(x).Numero / 7 % 3 == 0)), $"{avec} sur 3 ({numeros})");
            var montre = ecrit.FirstOrDefault(x => x.Mot > 0f); if (montre != null) { Vector3 m = montre.transform.position; b.PhotoMonde(m + montre.transform.forward * 3.4f + Vector3.up * 1.9f, m + montre.transform.forward * 0.9f + Vector3.up * 1.05f, 42f); } b.FermerPlanche("vent_parebrise");
            EssaisCiel.Mettre(Ciel.Pluie, 14f); HeureJeu.Avancer(1d); SolMouille.Rattraper(); await b.Attendre(1.5f);
            b.Vrai("la pluie lave tout", v.Sable < 0.05f && ecrit.All(x => x.Mot == 0f), v.Sable);
        }
        finally { b.ToutRelacher(); if (h != null) EssaisVoiture.Ranger(b, h); Finir(gares); }
    }
}
