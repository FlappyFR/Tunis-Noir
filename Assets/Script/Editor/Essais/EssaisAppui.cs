using System.Collections.Generic;
using UnityEngine;

/// <summary>S'appuyer sur le décor (docs/REACTIONS_AUX_BALLES.md, partie 4) : la main libre trouve un appui, il évite une chute ou glisse avec lui.</summary>
public static class EssaisAppui
{
    private const string G = "Appui";
    private static readonly List<GameObject> decor = new List<GameObject>();

    private static GameObject Bloc(Vector3 centre, Vector3 taille, float masse = 0f)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.position = GensDEssai.Place + centre;
        g.transform.localScale = taille;
        if (masse > 0f) g.AddComponent<Rigidbody>().mass = masse;
        decor.Add(g);
        return g;
    }

    private static void Ranger()
    {
        foreach (var g in decor) if (g != null) Object.Destroy(g);
        decor.Clear();
        ReactionBalle.VariationImposee = -1f;
        ReactionBalle.ChuteImposee = null;
        ChoixChute.Oublier();
        GensDEssai.Vider();
    }

    // Une balle qui donne exactement cette secousse, avec ce qu'il ressent déjà
    private static void Secouer(EtatBlesse e, float secousse, Vector3 direction, ZoneDuCorps zone = ZoneDuCorps.Ventre)
    {
        var c = CalculReaction.Calculer(ProfilCorps.De(FichePNJ.De(e.gameObject)), zone, 18.49f, 0f, 0f, ReglagesReactions.ParDefaut.table, 1f, 0f);
        ReactionBalle.VariationImposee = secousse / c.secousse;
        GensDEssai.Balle(e.Corps, zone, direction: direction);
    }

    private static float Pliure(EtatBlesse e, int c)
    {
        var b = e.Corps.Squelette.Bras[c];
        return Vector3.Angle(b.haut.position - b.milieu.position, b.bas.position - b.milieu.position);
    }

    [Essai(G, 361)]
    public static async Awaitable MurQuiRetient(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        foreach (bool mur in new[] { true, false })
        {
            Ranger();
            if (mur) Bloc(new Vector3(0.7f, 1.5f, 0f), new Vector3(0.2f, 3f, 5f));
            Physics.SyncTransforms();
            var e = GensDEssai.Blessable(GensDEssai.Place, 0f);
            var appui = e.GetComponent<AppuiDecor>();
            var reaction = e.GetComponent<ReactionBalle>();
            await b.Attendre(0.4f);
            Secouer(e, 31f, Vector3.forward);
            bool tombe = false;
            float ecart = 9f, coude = 0f, traverse = -9f;
            string quoi = "";
            for (float t = 0f; t < 1.8f; t += Time.deltaTime)
            {
                await b.FinImage();
                tombe |= !e.Corps.Debout;
                if (!appui.Tient) continue;
                quoi = appui.Quoi.ToString();
                ecart = Mathf.Min(ecart, Vector3.Distance(e.Corps.Mains.PaumeReelle(appui.Main), appui.Point));
                coude = Mathf.Max(coude, Pliure(e, appui.Main));
                traverse = Mathf.Max(traverse, e.Corps.Squelette.Bras[appui.Main].pointe.position.x - (GensDEssai.Place.x + 0.6f));
            }
            if (!mur) { b.Vrai("Secousse de 31 sans rien autour : il tombe", tombe); continue; }
            b.Vrai("Secousse de 31 contre un mur : il reste debout", !tombe && reaction.SEstRetenu, $"{quoi}, secousse {reaction.Derniere.secousse:0.0}");
            b.Vrai("La main libre est posée sur le mur", ecart < 0.02f, $"{ecart * 100f:0.0} cm, arrivée en {appui.TempsDePose:0.00} s");
            b.Vrai("Elle arrive en 0,2 s environ", appui.TempsDePose is > 0.1f and < 0.4f, appui.TempsDePose);
            b.Vrai("Le coude reste un peu plié", coude is > 60f and < 172f, coude);
            b.Vrai("Les doigts n'entrent pas dans le mur", traverse < 0.02f, $"{traverse * 100f:0.0} cm");
        }
        Ranger();
    }

    [Essai(G, 362)]
    public static async Awaitable MainQuiGlisse(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        foreach (var (nom, x, z, zone) in new[] { ("à côté", 0.62f, 0f, ZoneDuCorps.Ventre), ("devant", 0f, 0.7f, ZoneDuCorps.Poumons), ("à côté, cuisse", 0.62f, 0f, ZoneDuCorps.Cuisse) })
        {
            Ranger();
            Bloc(new Vector3(x > 0f ? x + 0.1f : 0f, 1.5f, z > 0f ? z + 0.1f : 0f), x > 0f ? new Vector3(0.2f, 3f, 5f) : new Vector3(5f, 3f, 0.2f));
            Physics.SyncTransforms();
            var e = GensDEssai.Blessable(GensDEssai.Place, 0f, courage: 0.35f);
            var appui = e.GetComponent<AppuiDecor>();
            await b.Attendre(0.4f);
            Secouer(e, 42f, Vector3.forward, zone);
            bool tombe = false, tenait = false;
            float haut = 0f, bas = 9f, lache = -1f, contact = -1f, dedans = -9f, t0 = Time.time;
            string ou = "";
            e.Corps.AuContact += () => contact = Time.time - t0;
            while (Time.time - t0 < 3f)
            {
                await b.FinImage();
                tombe |= !e.Corps.Debout;
                if (appui.Tient) { tenait = true; haut = Mathf.Max(haut, appui.Point.y); bas = Mathf.Min(bas, appui.Point.y); }
                else if (tenait && lache < 0f) lache = Time.time - t0;
                var s = e.Corps.Squelette;
                foreach (var o in new[] { s.Bras[0].pointe, s.Bras[1].pointe, s.Tete, s.Jambes[0].pointe, s.Jambes[1].pointe }) { float v = x > 0f ? o.position.x - (GensDEssai.Place.x + x) : o.position.z - (GensDEssai.Place.z + z); if (v > dedans) { dedans = v; ou = $"{o.name} à {Time.time - t0:0.00} s, {(e.Corps.EnChute ? "animation" : e.Corps.Ragdoll.IsRagdoll ? "physique" : e.Corps.Debout ? "debout" : "couché")}, tient {appui.Tient}"; } }
            }
            b.Vrai($"Mur {nom}, secousse de 42 : il tombe quand même, retenu", tombe && e.GetComponent<ReactionBalle>().DerniereChute == Chute.Retenu, e.GetComponent<ReactionBalle>().DerniereChute.ToString());
            // Face au mur, ses genoux et sa tête le touchent avant : la physique prend le relais plus tôt
            b.Vrai(z > 0f ? $"Mur {nom} : la main glisse vers le bas jusqu'à ce que le corps touche le mur" : $"Mur {nom} : la main glisse vers le bas, puis lâche vers 60 cm", tenait && haut - bas > 0.15f && bas > 0.55f && bas < (z > 0f ? 1.15f : 0.75f), $"de {haut:0.00} à {bas:0.00} m, lâche à {lache:0.00} s, au sol à {contact:0.00} s");
            b.Vrai($"Mur {nom} : ni main, ni tête, ni pied ne le traverse (3 cm)", dedans < 0.03f, $"{dedans * 100f:0.0} cm, {ou}");
        }
        Ranger();
    }

    [Essai(G, 363)]
    public static async Awaitable AppuisVaries(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        foreach (var (nom, attendu) in new[] { ("table", AppuiDecor.Genre.Rebord), ("voiture", AppuiDecor.Genre.Mur), ("poteau", AppuiDecor.Genre.Poteau), ("rambarde", AppuiDecor.Genre.Rebord), ("trop bas", AppuiDecor.Genre.Rien), ("trop loin", AppuiDecor.Genre.Rien) })
        {
            Ranger();
            switch (nom)
            {
                case "table": Bloc(new Vector3(0f, 0.78f, 0.95f), new Vector3(1.6f, 0.04f, 0.9f)); break;
                case "voiture": Bloc(new Vector3(-1.5f, 0.75f, 0f), new Vector3(1.8f, 1.5f, 4f), 1200f); break;
                case "poteau": Bloc(new Vector3(0.5f, 1.5f, 0.3f), new Vector3(0.08f, 3f, 0.08f)); break;
                case "rambarde": Bloc(new Vector3(0f, 1.02f, 0.6f), new Vector3(3f, 0.05f, 0.05f)); break;
                case "trop bas": Bloc(new Vector3(0f, 0.25f, 0.8f), new Vector3(1.6f, 0.5f, 0.8f)); break;
                case "trop loin": Bloc(new Vector3(0f, 1.5f, 1.5f), new Vector3(4f, 3f, 0.4f)); break;
            }
            Physics.SyncTransforms();
            var e = GensDEssai.Blessable(GensDEssai.Place, 0f);
            var appui = e.GetComponent<AppuiDecor>();
            await b.Attendre(0.5f);
            Secouer(e, 24f, nom == "voiture" ? Vector3.left : Vector3.forward);
            var vu = AppuiDecor.Genre.Rien;
            float ecart = 9f, h = 0f;
            int main = -1;
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                await b.FinImage();
                if (!appui.Tient) continue;
                (vu, main, h) = (appui.Quoi, appui.Main, appui.Point.y);
                ecart = Mathf.Min(ecart, Vector3.Distance(e.Corps.Mains.PaumeReelle(appui.Main), appui.Point));
            }
            b.Vrai($"Il vacille près d'un appui : {nom}", vu == attendu && (attendu == AppuiDecor.Genre.Rien || ecart < 0.025f), $"{vu}, main {(main == 0 ? "gauche" : main == 1 ? "droite" : "-")}, à {h:0.00} m, écart {ecart * 100f:0.0} cm, {(e.Corps.Debout ? "debout" : "tombé")}");
        }
        Ranger();
    }

    [Essai(G, 364)]
    public static async Awaitable ObjetLeger(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        Ranger();
        var chaise = Bloc(new Vector3(0f, 0.46f, 0.62f), new Vector3(0.45f, 0.92f, 0.45f), 7f);
        Physics.SyncTransforms();
        var e = GensDEssai.Blessable(GensDEssai.Place, 0f);
        var appui = e.GetComponent<AppuiDecor>();
        await b.Attendre(0.5f);
        Vector3 avant = chaise.transform.position;
        Secouer(e, 32f, Vector3.forward);
        bool pris = false, tombe = false;
        float penche = 0f;
        for (float t = 0f; t < 2f; t += Time.deltaTime)
        {
            await b.FinImage();
            pris |= appui.Quoi == AppuiDecor.Genre.Leger && appui.Tient;
            tombe |= !e.Corps.Debout;
            penche = Mathf.Max(penche, Vector3.Angle(chaise.transform.up, Vector3.up));
        }
        float bouge = Vector3.Distance(avant, chaise.transform.position);
        b.Vrai("Une chaise ne retient personne : il tombe", tombe);
        b.Vrai("Il l'attrape et elle part avec lui", pris && (bouge > 0.1f || penche > 15f), $"attrapée {pris}, déplacée de {bouge:0.00} m, penchée de {penche:0} degrés");
        Ranger();
    }

    [Essai(G, 365)]
    public static async Awaitable Quelquun(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        foreach (float courage in new[] { 0.8f, 0.2f })
        {
            Ranger();
            var e = GensDEssai.Blessable(GensDEssai.Place, 0f, "Touché");
            var autre = GensDEssai.Blessable(GensDEssai.Place + new Vector3(0.72f, 0f, 0.15f), -90f, "Voisin", courage);
            var appui = e.GetComponent<AppuiDecor>();
            await b.Attendre(0.5f);
            Vector3 avant = autre.transform.position;
            Secouer(e, 31f, new Vector3(0.6f, 0f, 1f).normalized);
            bool tenu = false, tombe = false;
            for (float t = 0f; t < 1.8f; t += Time.deltaTime)
            {
                await b.FinImage();
                tenu |= appui.Quoi == AppuiDecor.Genre.Personne && appui.Tient;
                tombe |= !e.Corps.Debout;
            }
            float bouge = Vector3.ProjectOnPlane(autre.transform.position - avant, Vector3.up).magnitude;
            if (courage > 0.5f) b.Vrai("Un voisin courageux le retient : il reste debout", tenu && !tombe, $"tenu {tenu}, tombé {tombe}, le voisin bouge de {bouge:0.00} m");
            else b.Vrai("Un voisin peureux s'écarte : il tombe", !tenu && tombe && bouge > 0.12f && autre.Corps.Debout, $"tenu {tenu}, tombé {tombe}, le voisin bouge de {bouge:0.00} m");
        }
        Ranger();
    }

    [Essai("PhotosReactions", 366)]
    public static async Awaitable PhotosAppui(Banc b)
    {
        await b.Placer(GensDEssai.PlaceDuTireur);
        b.OuvrirPlanche(290, 300, 8, 6);
        foreach (string nom in new[] { "mur", "table", "poteau", "chaise", "voisin", "retenu" })
        {
            Ranger();
            GameObject d = nom switch
            {
                "mur" or "retenu" => Bloc(new Vector3(0.7f, 1.5f, 0f), new Vector3(0.2f, 3f, 5f)),
                "table" => Bloc(new Vector3(0f, 0.78f, 0.95f), new Vector3(1.6f, 0.04f, 0.9f)),
                "poteau" => Bloc(new Vector3(0.5f, 1.5f, 0.3f), new Vector3(0.08f, 3f, 0.08f)),
                "chaise" => Bloc(new Vector3(0f, 0.46f, 0.62f), new Vector3(0.45f, 0.92f, 0.45f), 7f),
                _ => null,
            };
            Physics.SyncTransforms();
            var e = GensDEssai.Blessable(GensDEssai.Place, 0f, "Touché");
            if (nom == "voisin") GensDEssai.Blessable(GensDEssai.Place + new Vector3(0.72f, 0f, 0.15f), -90f, "Voisin", 0.8f);
            await b.Attendre(0.4f);
            Secouer(e, nom == "retenu" ? 42f : 31f, nom == "voisin" ? new Vector3(0.6f, 0f, 1f).normalized : Vector3.forward);
            float t0 = Time.time;
            foreach (float quand in new[] { 0.12f, 0.25f, 0.45f, 0.7f, 1f, 1.4f, 1.9f, 2.6f })
            {
                while (Time.time - t0 < quand) await b.Image();
                await b.FinImage();
                Vector3 c = e.Corps.Squelette.Bassin.position;
                b.PhotoMonde(new Vector3(c.x - 0.75f, 1.6f, c.z + 2.6f), new Vector3(c.x + 0.15f, Mathf.Lerp(c.y, 0.85f, 0.6f), c.z), 40f);
            }
        }
        b.FermerPlanche("reaction_appui");
        Ranger();
    }
}
