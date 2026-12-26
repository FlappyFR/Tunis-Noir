using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu « Tunis Noir → Vérifier les armes et la santé » : contrôle en une seconde les formules, la roue et la santé,
/// sans lancer le jeu et sans toucher à la scène. À relancer après chaque réglage : les valeurs attendues sont
/// celles de GLOCK_17.md et de BARRE_DE_VIE.md.
/// </summary>
public static class TestsArmesEtSante
{
    private static StringBuilder rapport;
    private static int reussis, rates;

    [MenuItem("Tunis Noir/Vérifier les armes et la santé")]
    public static void Lancer() => Verifier();

    /// <summary>Lance tous les tests. Renvoie le nombre d'échecs.</summary>
    public static int Verifier()
    {
        rapport = new StringBuilder();
        reussis = rates = 0;
        Formules();
        Degats();
        Bloom();
        Recul();
        Roue();
        LaSante();
        string titre = rates == 0 ? $"Armes et santé : les {reussis} tests sont réussis." : $"Armes et santé : {rates} test(s) en échec sur {reussis + rates}.";
        if (rates == 0) Debug.Log(titre + "\n" + rapport); else Debug.LogError(titre + "\n" + rapport);
        return rates;
    }

    private static void Vrai(string nom, bool condition, string detail = "")
    {
        if (condition) reussis++; else rates++;
        rapport.AppendLine((condition ? "  ok     " : "  ÉCHEC  ") + nom + (detail != "" ? "  (" + detail + ")" : ""));
    }

    private static void Egal(string nom, float obtenu, float attendu, float tolerance = 0.01f) =>
        Vrai(nom, Mathf.Abs(obtenu - attendu) <= tolerance, $"{obtenu:0.####}, attendu {attendu:0.####}");

    private static void Formules()
    {
        var g = AssetDatabase.LoadAssetAtPath<FicheArme>("Assets/Weapons/Glock17/FicheGlock17.asset");
        Vrai("La fiche du Glock 17 existe", g != null);
        if (g == null) return;
        Vrai("Glock : 17 balles, coup par coup, 150 m", g.Chargeur == 17 && g.Mode == ModeDeTir.CoupParCoup && g.BruitDuTir == 150f && g.Type == "Pistolet");
        Egal("Dégâts par balle", ConversionStats.DegatsParBalle(g.Degats), 18.49f);
        Egal("Portée", ConversionStats.Portee(g.Portee), 48.32f);
        Egal("Coups par minute", ConversionStats.CoupsParMinute(g.Cadence), 332.76f);
        Egal("Temps entre deux tirs", ConversionStats.TempsEntreTirs(g.Cadence), 0.180f, 0.001f);
        Egal("Durée de recharge", ConversionStats.DureeRecharge(g.Recharge), 2.52f);
        Egal("Risque d'enrayage (%)", ConversionStats.RisqueEnrayagePourcent(g.Fiabilite), 0.121f, 0.001f);
        Egal("Probabilité d'enrayage", ConversionStats.ProbabiliteEnrayage(g.Fiabilite), 0.00121f, 0.00001f);
        Egal("Arme remarquée à", ConversionStats.DistanceRemarquee(g.Discretion), 24.5f);
        Egal("Lever en visée", ConversionStats.LeverEnVisee(g.Mobilite), 0.213f, 0.001f);
        Egal("Lever au jugé", ConversionStats.LeverAuJuge(g.Mobilite), 0.181f, 0.001f);
        Egal("Du jugé à la visée", ConversionStats.DuJugeALaVisee(g.Mobilite), 0.107f, 0.001f);
        Egal("Vitesse au jugé (%)", ConversionStats.VitesseAuJuge(g.Mobilite), 95.8f);
        Egal("Vitesse en visée (%)", ConversionStats.VitesseEnVisee(g.Mobilite), 63.04f);
        Egal("Recul en visée", ConversionStats.ReculEnVisee(g.Controle), 1.06f);
        Egal("Recul au jugé", ConversionStats.ReculAuJuge(g.Controle), 1.408f);
        float juge = ConversionStats.BloomAuJuge(g.Precision, g.Mobilite), visee = ConversionStats.BloomEnVisee(g.Precision);
        Egal("Bloom au jugé", juge, 2.965f, 0.001f);
        Egal("Bloom à mi-chemin", ConversionStats.Transition(juge, visee, 0.5f), 2.115f, 0.001f);
        Egal("Bloom en visée", visee, 1.265f, 0.001f);
        var r = ReglagesTir.ParDefaut;
        Egal("Jugé, en marchant, après 3 tirs", juge * r.marcheAuJuge * ConversionStats.TirsRepetes(3, r.ajoutParTir, r.tirsRepetesMaximum), 4.94f);
        Egal("Tirs répétés, plafond", ConversionStats.TirsRepetes(50, r.ajoutParTir, r.tirsRepetesMaximum), 2f);
        foreach (var (distance, auJuge, enVisee) in new[] { (5f, 26f, 11f), (10f, 52f, 22f), (20f, 104f, 44f), (50f, 259f, 110f) })
        {
            Egal($"Zone à {distance} m, au jugé (cm)", 200f * distance * Mathf.Tan(juge * 0.5f * Mathf.Deg2Rad), auJuge, 0.6f);
            Egal($"Zone à {distance} m, en visée (cm)", 200f * distance * Mathf.Tan(visee * 0.5f * Mathf.Deg2Rad), enVisee, 0.6f);
        }
    }

    private static void Degats()
    {
        float degats = ConversionStats.DegatsParBalle(43), portee = ConversionStats.Portee(38);
        var r = ReglagesTir.ParDefaut;
        Egal("Dégâts à 48 m", ConversionStats.DegatsFinaux(degats, r.multiplicateurCorps, 48f, portee), 18.49f);
        Egal("Dégâts à 96,64 m", ConversionStats.DegatsFinaux(degats, r.multiplicateurCorps, 96.64f, portee), 9.245f);
        Egal("Dégâts à 72,48 m (facteur 0,75)", ConversionStats.DegatsFinaux(degats, r.multiplicateurCorps, 72.48f, portee), 13.8675f);
        AvecSante(s => { for (int i = 1; i <= 6; i++) { Vrai($"Corps, avant la balle {i} : encore debout", !s.EstHorsDeCombat); s.RecevoirDegats(degats * r.multiplicateurCorps); } Vrai("6 balles au corps suffisent", s.EstHorsDeCombat); });
        AvecSante(s => { for (int i = 1; i <= 3; i++) { Vrai($"Tête, avant la balle {i} : encore debout", !s.EstHorsDeCombat); s.RecevoirDegats(degats * r.multiplicateurTete); } Vrai("3 balles à la tête suffisent", s.EstHorsDeCombat); });
    }

    private static void Bloom()
    {
        float plusGrand = 0f;
        var direction = new Vector3(0.3f, -0.2f, 1f).normalized;
        for (int i = 0; i < 20000; i++) plusGrand = Mathf.Max(plusGrand, Vector3.Angle(direction, BloomEtRecul.Disperser(direction, 2.965f)));
        Vrai("Une balle s'écarte au plus de la moitié du bloom", plusGrand <= 2.965f / 2f + 0.03f && plusGrand > 1.4f, $"{plusGrand:0.###}° pour {2.965f / 2f:0.###}°");
    }

    private static void Recul()
    {
        var r = ReglagesTir.ParDefaut;
        const float recul = 1.06f;
        const int n = 20000;
        float somme = 0f, cote = 0f, maxSeul = 0f, maxRafale = 0f, sommeCote = 0f, minimum = float.PositiveInfinity;
        int gauche = 0, changements = 0;
        for (int i = 0; i < n; i++) maxSeul = Mathf.Max(maxSeul, Mathf.Abs(BloomEtRecul.CoupDeRecul(recul, 0f, ref cote, r).y));
        float avant = cote;
        for (int i = 0; i < n; i++)
        {
            Vector2 coup = BloomEtRecul.CoupDeRecul(recul, 1f, ref cote, r);
            somme += coup.x;
            sommeCote += coup.y;
            minimum = Mathf.Min(minimum, coup.x);
            maxRafale = Mathf.Max(maxRafale, Mathf.Abs(coup.y));
            if (coup.y < 0f) gauche++;
            if (cote * avant < 0f) changements++;
            avant = cote;
        }
        Egal("Recul vertical moyen inchangé", somme / n, recul, 0.02f);
        Vrai("La visée monte à chaque tir", minimum > 0f, $"au moins {minimum:0.##}°");
        Vrai("Tir isolé : écart limité", maxSeul <= recul * r.ecartHorizontal + 0.001f, $"{maxSeul:0.##}°");
        Vrai("Rafale : écart plus grand, mais limité", maxRafale > maxSeul && maxRafale <= recul * (r.ecartHorizontal + r.deriveLaterale) + 0.001f, $"{maxRafale:0.##}°");
        Vrai("Autant à gauche qu'à droite", gauche > n * 0.45f && gauche < n * 0.55f && Mathf.Abs(sommeCote / n) < 0.04f, $"{100f * gauche / n:0} % à gauche");
        Vrai("Reste quelques tirs du même côté", changements > n / 8 && changements < n / 2, $"change tous les {(float)n / changements:0.#} tirs");
    }

    private static void Roue()
    {
        var directions = new[] { new Vector2(0, 1), new Vector2(0.5f, 1), new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0.1f, 0.1f) };
        foreach (var (cases, attendues) in new[] { (8, new[] { 0, 1, 2, 6, -1 }), (4, new[] { 0, 0, 1, 3, -1 }), (6, new[] { 0, 0, 2, 5, -1 }) })
            for (int i = 0; i < directions.Length; i++)
            {
                int obtenue = RoueDesArmes.CaseDepuisDirection(directions[i], cases, 0.3f);
                Vrai($"Roue à {cases} cases, direction {directions[i]}", obtenue == attendues[i], $"case {obtenue}, attendue {attendues[i]}");
            }
        // Au milieu de chaque case, quel que soit leur nombre
        foreach (int cases in new[] { 4, 6, 8 })
        {
            bool juste = true;
            for (int c = 0; c < cases; c++)
            {
                float a = c * 360f / cases * Mathf.Deg2Rad;
                juste &= RoueDesArmes.CaseDepuisDirection(new Vector2(Mathf.Sin(a), Mathf.Cos(a)), cases, 0.3f) == c;
            }
            Vrai($"Roue à {cases} cases : le milieu de chaque case est juste", juste);
        }
    }

    private static void LaSante()
    {
        foreach (var (vie, plafond) in new[] { (81.51f, 100f), (63.02f, 75f), (50f, 50f), (7.55f, 25f), (100f, 100f), (0f, 0f) })
            Egal($"Plafond pour {vie}", Sante.CalculerPlafond(vie, 25f), plafond, 0f);

        AvecSante(s =>
        {
            float[] attendus = { 81.51f, 63.02f, 44.53f, 26.04f, 7.55f, 0f };
            for (int i = 0; i < 6; i++)
            {
                s.RecevoirDegats(18.49f);
                Egal($"Vie après {i + 1} balle(s) de Glock", s.PointsDeVie, attendus[i], 0.001f);
                Vrai($"État critique après {i + 1} balle(s)", s.EstCritique == (i == 4), s.EstCritique ? "critique" : "normal");
            }
        });

        AvecSante(s =>
        {
            s.RecevoirDegats(36.98f);
            Avancer(s, 9.9f);
            Egal("Pas de remplissage avant 10 s", s.PointsDeVie, 63.02f, 0.001f);
            s.RecevoirDegats(0.01f);
            Avancer(s, 9.9f);
            Egal("Un nouveau dégât remet le compteur à zéro", s.PointsDeVie, 63.01f, 0.001f);
            float temps = 0f;
            Avancer(s, 0.1f);
            while (s.PointsDeVie < 75f && temps < 10f) { s.Avancer(0.01f); temps += 0.01f; }
            Egal("De 63,02 à 75 (secondes)", temps, 2.4f, 0.05f);
            Avancer(s, 30f);
            Vrai("S'arrête exactement à 75", s.PointsDeVie == 75f, s.PointsDeVie.ToString("R"));
        });

        AvecSante(s =>
        {
            s.RecevoirDegats(50f);
            Avancer(s, 30f);
            Vrai("50 ne remonte pas", s.PointsDeVie == 50f);
            bool fini = false;
            s.BandageFini += utilise => fini = utilise;
            s.PoserUnBandage();
            Avancer(s, 2.9f);
            Vrai("Bandage : rien avant 3 s", s.PointsDeVie == 50f && s.PoseUnBandage);
            Avancer(s, 0.2f);
            Vrai("Bandage : 50 devient 75", s.PointsDeVie == 75f && fini, s.PointsDeVie.ToString("R"));
            s.PoserUnBandage();
            Avancer(s, 1f);
            fini = true;
            s.RecevoirDegats(1f);
            Vrai("Bandage interrompu par un dégât, pas utilisé", !s.PoseUnBandage && !fini && s.PointsDeVie == 74f);
            s.SoignerPharmacie();
            Vrai("La santé ne dépasse jamais 100", s.PointsDeVie == 100f);
        });

        AvecSante(s =>
        {
            int fois = 0;
            s.HorsDeCombat += (personnage, auteur) => { fois++; personnage.RecevoirDegats(50f); };
            s.RecevoirDegats(90f);
            s.RecevoirDegats(18.49f);
            s.RecevoirDegats(18.49f);
            Vrai("HorsDeCombat une seule fois, jamais sous 0", fois == 1 && s.PointsDeVie == 0f, $"{fois} fois");
            s.SoignerInfirmier();
            Avancer(s, 20f);
            Vrai("Ni soin ni remplissage hors de combat", s.PointsDeVie == 0f);
        });

        AvecSante(s =>
        {
            s.RecevoirDegats(10f);
            var perdus = new List<int>();
            var regagnes = new List<int>();
            s.SegmentPerdu += perdus.Add;
            s.SegmentRegagne += regagnes.Add;
            s.RecevoirDegats(80f);
            Vrai("De 90 à 10 : trois SegmentPerdu", string.Join(",", perdus) == "4,3,2", string.Join(",", perdus));
            s.SoignerInfirmier();
            Vrai("Infirmier : tout, et trois SegmentRegagne", s.PointsDeVie == 100f && string.Join(",", regagnes) == "2,3,4", string.Join(",", regagnes));
        });

        AvecSante(s =>
        {
            s.SeRemplitSeul = false;
            s.RecevoirDegats(10f);
            Avancer(s, 30f);
            Vrai("« Se remplit seul » décoché : pas de remplissage", s.PointsDeVie == 90f);
        });
    }

    private static void Avancer(Sante s, float secondes)
    {
        for (float t = 0f; t < secondes - 0.005f; t += 0.01f) s.Avancer(0.01f);
    }

    private static void AvecSante(Action<Sante> test)
    {
        // Objet invisible, jamais enregistré : la scène ouverte n'est pas modifiée
        var objet = EditorUtility.CreateGameObjectWithHideFlags("Test de santé", HideFlags.HideAndDontSave, typeof(Sante));
        try { test(objet.GetComponent<Sante>()); }
        catch (Exception e) { Vrai("Erreur inattendue : " + e, false); }
        finally { UnityEngine.Object.DestroyImmediate(objet); }
    }
}
