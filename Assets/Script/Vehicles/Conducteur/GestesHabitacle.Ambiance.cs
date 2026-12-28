using UnityEngine;

/// <summary>Les petits gestes quand il ne se passe rien, et la main du passager qu'on écarte de la radio (docs/VOITURE.md, parties 4 et 7). Choisis par AmbianceConducteur.</summary>
public partial class GestesHabitacle
{
    private float finCoup = -1f;

    // Un petit geste s'arrête dès que la conduite reprend
    private bool Tranquille => h != null && Mathf.Abs(h.AngleVolant) < volantMaximum && h.Conduite.Acceleration.magnitude < 5f;

    private bool Petit(string nom, params Etape[] etapes)
    {
        if (!Possible || Faire(nom)) return false;
        Demander(new Geste { nom = nom, main = 1, etapes = etapes });
        return true;
    }

    /// <summary>Du dos de la main, d'une tempe à l'autre.</summary>
    public bool EssuyerLeFront()
    {
        float depuis = 0f;
        return Petit("s'essuyer le front", new Etape
        {
            cible = "front", aller = 0.46f, ecart = 0.05f, detour = new Vector3(0.3f, -0.1f, 0.9f), coude = new Vector3(0.8f, -0.55f, 0.35f), buste = new Vector3(2f, 0f, 0f),
            prise = () => SurLeVisage(1, new Vector3(Mathf.Lerp(-0.045f, 0.065f, Mathf.SmoothStep(0f, 1f, depuis / 0.55f)), 0.118f, 0.100f), new Vector3(-0.92f, 0.32f, 0.1f), 0.022f, Doigts.Detendus),
            reste = t => { depuis = t; return t < 0.6f && Tranquille; },
        });
    }

    /// <summary>Il bâille, le poing devant la bouche. La tête et les épaules sont dans AmbianceConducteur.</summary>
    public bool Bailler() => Petit("bâiller", new Etape
    {
        cible = "bouche", aller = 0.5f, ecart = 0.04f, detour = new Vector3(0.2f, 0f, 1f), coude = new Vector3(0.6f, -0.9f, 0.2f),
        prise = () => SurLeVisage(1, new Vector3(0.012f, 0.012f, 0.135f), new Vector3(-0.55f, 0.8f, 0.1f), 0.030f, Doigts.Pommeau),
        reste = t => t < 1.6f && Tranquille,
    });

    /// <summary>Il fait chaud : à l'arrêt, il s'évente de la main.</summary>
    public bool SEventer()
    {
        float t0 = 0f;
        return Petit("s'éventer", new Etape
        {
            cible = "éventail", aller = 0.45f, ecart = 0.04f, detour = new Vector3(0.2f, 0f, 1f), coude = new Vector3(0.65f, -0.85f, 0.2f),
            prise = () =>
            {
                float bat = Mathf.Sin(t0 * Mathf.PI * 2f * 3.3f) * Mathf.Clamp01(t0 * 4f);
                var p = SurLeVisage(1, new Vector3(0.085f, 0.0f, 0.20f + 0.018f * bat), new Vector3(-0.45f, 0.88f, 0.15f), 0.02f, Doigts.Plats);
                p.rotation = Quaternion.AngleAxis(15f * bat, p.rotation * Vector3.right) * p.rotation;
                return p;
            },
            reste = t => { t0 = t; return t < 2.6f && Tranquille && h.Conduite.VitesseKmh < 3f; },
        });
    }

    /// <summary>Le rétroviseur tourne avec les doigts, de quelques degrés.</summary>
    public bool ReglerLeRetroviseur()
    {
        float avant = h != null ? h.Valeur(PieceVehicule.Retroviseur) : 0f, vise = avant > 1.5f ? 0f : avant + Random.Range(2.5f, 4.5f);
        return Petit("rétroviseur", new Etape
        {
            cible = "rétroviseur", aller = 0.42f, ecart = 0.04f, detour = new Vector3(0.2f, 0.4f, -0.6f), buste = new Vector3(7f, -3f, 2f), yeux = () => h.PointAuRepos(ContactVehicule.Retroviseur),
            prise = () => Pincer(1, Local(ContactVehicule.Retroviseur), new Vector3(-0.35f, 0.45f, 0.8f), new Vector3(-0.8f, -0.45f, 0f)),
            reste = t => { regard.Accompagner(h.PointAuRepos(ContactVehicule.Retroviseur), 0.12f); h.Tourner(PieceVehicule.Retroviseur, Mathf.Lerp(avant, vise, Mathf.SmoothStep(0f, 1f, (t - 0.06f) / 0.28f))); return t < 0.4f && Tranquille; },
        });
    }

    /// <summary>Il baisse ou remonte le pare-soleil, qui suit ses doigts.</summary>
    public bool PareSoleil(bool baisser)
    {
        if (h == null) return false;
        float avant = h.Valeur(PieceVehicule.PareSoleilGauche), vise = baisser ? 72f : 0f;
        if (Mathf.Abs(vise - avant) < 5f) return false;
        return Petit("pare-soleil", new Etape
        {
            cible = "pare-soleil", aller = 0.42f, ecart = 0.04f, detour = new Vector3(0.2f, 0.3f, -0.9f), buste = new Vector3(3f, 0f, 0f), coude = new Vector3(0.6f, -0.9f, 0.1f), yeux = () => h.PointAuRepos(ContactVehicule.PareSoleilGauche),
            prise = () => Pincer(1, Local(ContactVehicule.PareSoleilGauche), new Vector3(-0.35f, 0.7f, 0.6f), new Vector3(-0.75f, -0.5f, -0.2f)),
            reste = t => { h.Tourner(PieceVehicule.PareSoleilGauche, Mathf.Lerp(avant, vise, Mathf.SmoothStep(0f, 1f, (t - 0.05f) / 0.32f))); return t < 0.42f && Tranquille; },
        });
    }

    /// <summary>Ébloui, sans pare-soleil sous la main : elle fait de l'ombre au-dessus des yeux.</summary>
    public bool SAbriterDuSoleil() => Petit("s'abriter du soleil", new Etape
    {
        cible = "visière", aller = 0.4f, ecart = 0.04f, detour = new Vector3(0.2f, 0f, 1f), coude = new Vector3(0.75f, -0.6f, 0.3f),
        prise = () => SurLeVisage(1, new Vector3(0.03f, 0.135f, 0.165f), new Vector3(-0.95f, 0.1f, 0.15f), 0.02f, Doigts.Plats),
        reste = t => t < 1.8f && Tranquille,
    });

    /// <summary>La buée le gêne : il essuie le pare-brise de la main, en 0,8 s, puis met la ventilation (docs/METEO.md, partie 6).</summary>
    public bool EssuyerLaBuee()
    {
        if (h == null || !h.TryGetComponent<Buee>(out var buee) || !buee.Point(Buee.Place.PareBrise, 0f, 0f, Vector2.zero, out var milieu, out _)) return false;
        const float Duree = 0.8f; float u = 0f; bool commence = false;
        float x0 = h.PointAuRepos(ContactVehicule.Klaxon).x; // devant lui
        // Un aller et retour, un peu plus haut au retour
        Vector3 Ici(float k, out Vector3 dehors)
        {
            float a = k < 0.55f ? Mathf.SmoothStep(0f, 1f, k / 0.55f) : 1f - Mathf.SmoothStep(0f, 1f, (k - 0.55f) / 0.45f);
            buee.Point(Buee.Place.PareBrise, 0f, 0f, new Vector2(x0 - milieu.x + Mathf.Lerp(0.26f, -0.06f, a), 0.05f + (k < 0.55f ? 0f : 0.10f) + 0.05f * Mathf.Sin(a * Mathf.PI)), out var p, out dehors);
            return p;
        }
        return Petit("essuyer la buée", new Etape
        {
            cible = "pare-brise", aller = 0.5f, ecart = 0.03f, detour = new Vector3(0.1f, 0.2f, -0.9f), buste = new Vector3(24f, 0f, 3f), coude = new Vector3(0.7f, -0.6f, 0.2f),
            prise = () => { Vector3 p = Ici(u, out var dehors); return Prise.Sur(1, p, dehors, new Vector3(-0.35f, 0.9f, -0.4f), 0.03f, corps.Corps.Doigts[1].LongueurPaume * 0.8f, Doigts.Plats); },
            reste = t =>
            {
                if (!commence) { commence = true; buee.Commencer(Buee.Place.PareBrise); }
                u = Mathf.Clamp01(t / Duree); buee.Toucher(Buee.Place.PareBrise, Ici(u, out _), 0.062f);
                return t < Duree && Tranquille;
            },
        }, new Etape
        {
            cible = "bouton : ventilation", aller = 0.4f, ecart = 0.035f, buste = new Vector3(5f, 0f, 2f), yeux = () => Ventilation(),
            prise = () => Toucher(1, 1, Ventilation(), new Vector3(0.12f, -0.12f, 1f), new Vector3(-0.75f, 0.65f, 0f), Doigts.Index),
            contact = () => { e.SonDeBouton(h.Point(ContactVehicule.RadioMarche)); buee.Ventilation = true; },
            reste = t => t < 0.18f,
        });
    }
    // Le bouton de la ventilation, juste au-dessus de la radio
    private Vector3 Ventilation() => h.PointAuRepos(ContactVehicule.RadioMarche) + new Vector3(0f, 0.045f, -0.004f);

    /// <summary>Embouteillage : une main levée, paume vers le ciel.</summary>
    public bool LeverUneMain() => Petit("lever une main", new Etape
    {
        cible = "main levée", aller = 0.34f, ecart = 0.03f, detour = Vector3.up, coude = new Vector3(0.5f, -1f, -0.1f), buste = new Vector3(-3f, 0f, 0f),
        prise = () =>
        {
            Vector3 epaule = corps.Local(corps.Corps.Bras[1].haut.position);
            return new Prise { poignet = epaule + new Vector3(0.10f, -0.10f, 0.33f), rotation = Quaternion.LookRotation(new Vector3(0.15f, 0.35f, 0.93f), new Vector3(-0.15f, -0.93f, 0.35f)), doigts = Doigts.Detendus };
        },
        reste = t => t < 0.95f && Tranquille,
    });

    /// <summary>Un coup de klaxon de lui-même.</summary>
    public void CoupDeKlaxon(float secondes) { if (Possible) finCoup = Time.time + secondes; }

    /// <summary>Le passager a la main sur la radio et le joueur veut régler : il lui écarte la main d'abord.</summary>
    public bool EcarterLePassager()
    {
        var p = h != null ? PassagerVoiture.De(h) : null;
        if (!Possible || p == null || !p.ALaRadio || Faire("écarter la main")) return false;
        Demander(new Geste
        {
            nom = "écarter la main", main = 1, presse = true, utile = () => p != null && p.ALaRadio,
            etapes = new[] { new Etape
            {
                cible = "main du passager", aller = 0.24f, ecart = 0.02f, detour = new Vector3(-0.3f, 0.3f, -0.6f), buste = new Vector3(9f, -4f, 5f), yeux = () => p.PoignetGauche,
                // Le dos des doigts contre son poignet, puis il pousse vers la droite
                prise = () => Prise.Sur(1, p.PoignetGauche + new Vector3(-0.035f, 0.01f, 0.02f), Vector3.right, new Vector3(0.1f, 0.15f, 1f), 0.02f, 0.10f, Doigts.Plats),
                contact = () => p.Ecarter(),
            },
            new Etape { cible = "pousse la main", aller = 0.12f, prise = () => Prise.Sur(1, p.PoignetGauche + new Vector3(-0.045f, 0.01f, 0.02f), Vector3.right, new Vector3(0.1f, 0.15f, 1f), 0.02f, 0.10f, Doigts.Plats), reste = t => t < 0.05f } },
        });
        return true;
    }
}
