using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Les défauts minuscules (docs/VIE_DE_LA_VOITURE.md, partie 3) : le choix, puis chaque limite mesurée.</summary>
public static class EssaisDefauts
{
    // Le passage le plus fort d'un son (50 ms), ou sa moyenne : lu dans le fichier
    private static float Force(AudioClip son, bool moyenne = false)
    {
        byte[] o = System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(son));
        int d = 12; while (System.Text.Encoding.ASCII.GetString(o, d, 4) != "data") d += 8 + System.BitConverter.ToInt32(o, d + 4);
        int n = System.BitConverter.ToInt32(o, d + 4) / 2; var c = new double[n + 1];
        for (int i = 0; i < n; i++) { double x = System.BitConverter.ToInt16(o, d + 8 + i * 2) / 32768d; c[i + 1] = c[i] + x * x; }
        if (moyenne) return Mathf.Sqrt((float)(c[n] / n));
        int f = Mathf.Min(n, son.frequency * son.channels / 20); double max = 0d;
        for (int i = 0; i + f <= n; i += 64) max = System.Math.Max(max, c[i + f] - c[i]);
        return Mathf.Sqrt((float)(max / f));
    }

    [Essai("Defauts", 1090)]
    public static async Awaitable Choix(Banc b)
    {
        var h = await EssaisVoiture.Auto(b, new Vector3(-110f, 0.05f, -150f));
        var d = h.GetComponent<DefautVehicule>(); var id = IdentiteVehicule.De(d);
        var age = h.Fiche.age; int depart = id.Numero;
        var compte = new int[8]; bool un = true, memes = true;
        for (int i = 1; i <= 4000; i++) { id.Numero = i * 7919; un &= d.Liste.Count == 1; var g = d.Liste[0]; compte[(int)g]++; id.Numero = 5; _ = d.Liste; id.Numero = i * 7919; memes &= d.Liste[0] == g; }
        b.Vrai("voiture ordinaire : un seul défaut, toujours le même pour un numéro", un && memes);
        b.Vrai("les huit défauts sont aussi fréquents", compte.Min() > 400 && compte.Max() < 600, string.Join(", ", compte));
        h.Fiche.age = AgeVehicule.TresVieille; bool deux = true;
        for (int i = 1; i <= 500; i++) { id.Numero = i * 104729; deux &= d.Liste.Count == 2 && d.Liste[0] != d.Liste[1]; }
        h.Fiche.age = AgeVehicule.Neuve; id.Numero = 77; int neuve = d.Liste.Count;
        h.Fiche.age = age; id.Numero = depart;
        b.Vrai("très vieille : deux, différents ; neuve : aucun", deux && neuve == 0);
        // Après une sauvegarde : une autre voiture créée ailleurs, avec le même identifiant
        async Awaitable<string> Creer(string cle, Vector3 ou)
        {
            var v = EssaisVie.Voiture("Carthago406/Carthago406", ou); v.AddComponent<VoitureDuJoueur>().Nommer(cle, "Essai", "214 TUN 0001");
            await b.Image(3); var x = v.GetComponent<DefautVehicule>(); string s = $"{x.Liste[0]} {x.RegimeDuPlastique:0}"; Object.Destroy(v); await b.Image(2); return s;
        }
        var avant = new List<string>(); var apres = new List<string>();
        for (int i = 0; i < 6; i++) { avant.Add(await Creer("achat" + i, new Vector3(-100f, 0.05f, -140f))); apres.Add(await Creer("achat" + i, new Vector3(-95f, 0.05f, -100f - i))); }
        b.Vrai("la voiture du joueur garde son défaut après une sauvegarde, même rangée ailleurs", avant.SequenceEqual(apres) && avant.Distinct().Count() > 2, string.Join(" ; ", avant));
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("Defauts", 1091)]
    public static async Awaitable Limites(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -165f);
        var d = h.GetComponent<DefautVehicule>(); var moteur = h.GetComponent<SonMoteur>(); var feux = h.GetComponent<FeuxVehicule>(); var e = h.GetComponent<EquipementVoiture>();
        var r = ReglagesVieVoiture.ParDefaut; int numero = IdentiteVehicule.De(d).Numero;
        h.Conduite.PrendreLeContact(true); await b.Attendre(2.5f);
        b.Vrai("tout est réglé dans les limites", r.forceDefauts <= 1f && !DefautVehicule.Loupe);

        // Les sons, comparés à la boucle du moteur au ralenti
        float ralenti = Force(FicheSonMoteur.ParDefaut.relache[0].fichier, true) * moteur.VolumeAuRalenti;
        float mesure = moteur.Boucles().Where(x => x.nom.StartsWith("Moteur")).Select(x => x.volume).DefaultIfEmpty(0f).Max();
        b.Vrai("la référence est bien le volume du moteur au ralenti", Mathf.Abs(mesure / moteur.VolumeAuRalenti - 1f) < 0.12f, $"{mesure:0.000}, prévu {moteur.VolumeAuRalenti:0.000}");
        float permis = DefautVehicule.VolumeMaximum * moteur.VolumeAuRalenti * r.forceDefauts;
        var sons = r.defautPortiere.fichiers.Concat(r.defautSiege.fichiers).Concat(r.defautGants.fichiers).Append(r.defautPlastique).Append(FicheSonMoteur.ParDefaut.ventilateur).ToList();
        var parts = sons.Select(s => Force(s) * permis / ralenti).ToList();
        b.Vrai("chaque bruit : 8 % du moteur au ralenti, au plus", sons.All(s => s != null) && parts.Max() <= 0.0801f && parts.Min() > 0.02f, string.Join(", ", parts.Select(x => x.ToString("P1"))));

        // L'aiguille de l'essence
        async Awaitable<float> Aiguille()
        {
            var t = h.Objet(PieceVehicule.AiguilleEssence); var q = t.localRotation; float max = 0f; var vues = new List<Quaternion>();
            for (float f = Time.time + 2f; Time.time < f;) { await b.FinImage(); vues.Add(t.localRotation); foreach (var x in vues) max = Mathf.Max(max, Quaternion.Angle(x, t.localRotation)); if (vues.Count > 60) vues.RemoveAt(Random.Range(0, 60)); }
            return max;
        }
        DefautVehicule.Impose = DefautVehicule.Genre.Aiguille; float avec = await Aiguille();
        DefautVehicule.Impose = DefautVehicule.Genre.Siege; float sans = await Aiguille();
        b.Vrai("l'aiguille de l'essence tremble de 0,5° au plus, au ralenti", avec > 0.1f && avec <= 0.5f && sans < 0.06f, $"{avec:0.00}°, sans le défaut {sans:0.00}°");

        // Le phare gauche
        e.Commander(true, 0, false); DefautVehicule.Impose = DefautVehicule.Genre.Phare; await b.Attendre(1f);
        float g = feux.Niveau(Feu.Croisement, -1, true), dr = feux.Niveau(Feu.Croisement, 1, true), fg = feux.Faisceau(-1) != null ? feux.Faisceau(-1).intensity / Mathf.Max(0.001f, feux.Faisceau(1).intensity) : g / dr;
        b.Vrai("le phare gauche éclaire 6 % de moins, pas plus", dr > 0.9f && g / dr >= 0.9399f && g / dr < 0.95f && fg >= 0.9399f && fg < 1f, $"lampe {g / dr:P1}, faisceau {fg:P1}");

        // Les clignotants
        async Awaitable<float> Periode()
        {
            e.Commander(false, 0, true); await b.Attendre(0.1f);
            bool a = e.LampesOranges; float debut = -1f, fin = -1f; int n = 0;
            for (float f = Time.time + 6f; Time.time < f && n < 8;) { await b.Image(); if (e.LampesOranges == a) continue; a = !a; if (debut < 0f) debut = Time.time; else { n++; fin = Time.time; } }
            e.Commander(false, 0, false); return (fin - debut) / n;
        }
        float normal = await Periode(); DefautVehicule.Impose = DefautVehicule.Genre.Clignotant; float vite = await Periode();
        b.Vrai("les clignotants battent 4 % plus vite", normal / vite > 1.02f && normal / vite < 1.055f, $"{normal / vite - 1f:P1}");

        // Le plastique du tableau de bord : dans sa bande seulement, une seconde au plus
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 45f; await b.Attendre(2f);
        float tours = h.Conduite.Regime;
        for (int i = 1; i < 4000; i++) { IdentiteVehicule.De(d).Numero = i; if (Mathf.Abs(d.RegimeDuPlastique - tours) < 25f) break; }
        d.Prochain = 0f; int bruits = d.Bruits; DefautVehicule.Impose = DefautVehicule.Genre.TableauDeBord;
        AudioSource plastique = null; float volume = 0f, duree = 0f;
        for (float f = Time.time + 2.5f; Time.time < f;) { await b.Image(); if (plastique == null) plastique = h.GetComponentsInChildren<AudioSource>().FirstOrDefault(x => x.name == "Plastique"); if (plastique != null && plastique.isPlaying) { volume = Mathf.Max(volume, plastique.volume); duree += Time.deltaTime; } }
        float attente = d.Prochain - Time.time + 2.5f;
        b.Vrai("le plastique frémit une fois, une seconde, puis se tait", d.Bruits == bruits + 1 && duree > 0.6f && duree < 1.4f && volume <= permis + 0.0005f && !plastique.isPlaying, $"{duree:0.0} s à {tours:0} tr/min, volume {volume:0.0000} pour {permis:0.0000} permis");
        b.Vrai("le bruit suivant attend entre 30 et 90 s", attente > 29f && attente < 91f, $"{attente:0} s");
        for (int i = 1; i < 4000; i++) { IdentiteVehicule.De(d).Numero = i; if (Mathf.Abs(d.RegimeDuPlastique - h.Conduite.Regime) > 300f) break; }
        d.Prochain = 0f; bruits = d.Bruits; await b.Attendre(1f);
        b.Vrai("hors de la bande de 200 tours : rien", d.Bruits == bruits);
        IdentiteVehicule.De(d).Numero = numero;

        // La boîte à gants : rien sur le plat, un toc sur une grosse bosse
        DefautVehicule.Impose = DefautVehicule.Genre.BoiteAGants; d.Prochain = 0f; await b.Attendre(1f); int plat = d.Bruits - bruits;
        var bosse = GameObject.CreatePrimitive(PrimitiveType.Cube); bosse.transform.position = new Vector3(h.transform.position.x, 0f, h.transform.position.z + 14f); bosse.transform.localScale = new Vector3(4f, 0.16f, 0.6f);
        await b.Attendre(2.5f);
        b.Vrai("boîte à gants : un seul toc, sur la bosse", plat == 0 && d.Bruits == bruits + 1 && d.DernierBruit == DefautVehicule.Genre.BoiteAGants && d.DernierVolume <= permis + 0.0001f, $"{plat} sur le plat, {d.Bruits - bruits - plat} sur la bosse");
        Object.Destroy(bosse);

        // Coupé : plus rien
        DefautVehicule.Actif = false; bool eteint = true;
        foreach (DefautVehicule.Genre x in System.Enum.GetValues(typeof(DefautVehicule.Genre))) { DefautVehicule.Impose = x; d.Prochain = 0f; bruits = d.Bruits; d.SAssoit(-1); eteint &= d.PhareGauche == 1f && d.RythmeDesClignotants == 1f && d.TrembleDeLAiguille == 0f && d.Bruits == bruits; }
        DefautVehicule.Actif = true; DefautVehicule.Impose = null;
        b.Vrai("coupé : aucun défaut", eteint);
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    // Les deux défauts qu'on entend en montant : la charnière et le siège
    [Essai("DefautsEntree", 1092)]
    public static async Awaitable EnMontant(Banc b)
    {
        foreach (var genre in new[] { DefautVehicule.Genre.Portiere, DefautVehicule.Genre.Siege })
        {
            var (h, g, c, lien) = await EssaisEntree.Installer(b, new Vector3(-93.2f, 0f, -122.5f), 20f);
            DefautVehicule.Impose = genre;
            var d = h.GetComponent<DefautVehicule>(); d.Prochain = 0f; float quand = -1f, angle = 0f, max = 0f;
            await b.Taper(Key.E);
            for (float f = Time.time + 9f; Time.time < f && !(c.Assis && lien.IsInVehicle && !g.Occupe);) { await b.Image(); float a = Portiere.De(h, -1).Angle; max = Mathf.Max(max, a); if (quand < 0f && d.Bruits > 0) { quand = g.Temps; angle = a; } }
            b.Vrai($"{genre} : un seul bruit, au bon moment", d.Bruits == 1 && d.DernierBruit == genre && (genre == DefautVehicule.Genre.Siege ? Mathf.Abs(quand - 1.32f) < 0.1f : angle > max * 0.75f), $"à {quand:0.00} s, portière à {angle:0}° sur {max:0}°");
            DefautVehicule.Impose = null;
            EssaisVoiture.Ranger(b, h); await b.Image(3);
        }
    }
}
