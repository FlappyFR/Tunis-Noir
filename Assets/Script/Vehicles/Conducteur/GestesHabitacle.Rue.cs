using System;
using UnityEngine;

/// <summary>Saluer depuis le volant (docs/LA_RUE_REAGIT.md, partie 5) : la main sort par la vitre ouverte, ou se lève derrière le pare-brise.</summary>
public partial class GestesHabitacle
{
    public const string Salut = "saluer";
    /// <summary>Le dernier salut est passé par la vitre ouverte (essais).</summary>
    public bool SalutDehors { get; private set; }

    /// <summary>Le geste attend la fin d'un virage serré. vu : appelé quand la main est en l'air.</summary>
    public bool SaluerLaRue(Action vu)
    {
        if (!Possible || Faire(Salut)) return false;
        float t0 = 0f;
        Demander(new Geste
        {
            nom = Salut, main = 0,
            etapes = new[] { new Etape
            {
                cible = "salut", aller = 0.34f, ecart = 0.03f, detour = Vector3.up, coude = new Vector3(-0.7f, -0.7f, 0.1f),
                prise = () =>
                {
                    Vector3 epaule = corps.Local(corps.Corps.Bras[0].haut.position);
                    bool dehors = SalutDehors = e.VitreOuverte(-1) > 0.6f;
                    float bat = Mathf.Sin(t0 * 9f) * 0.18f * Mathf.Clamp01(t0 * 5f);
                    // Dehors : le bras passe au-dessus de la portière, la paume vers l'avant. Dedans : la main au-dessus du volant
                    Vector3 ou = epaule + (dehors ? new Vector3(-0.40f, 0.10f, 0.20f) : new Vector3(-0.02f, 0.06f, 0.40f));
                    return Prise.Sur(0, ou, dehors ? new Vector3(-0.35f, 0f, 1f) : new Vector3(-0.2f, 0f, 1f), new Vector3(bat, 1f, 0.05f), 0f, 0f, Doigts.Plats);
                },
                contact = vu, reste = t => { t0 = t; return t < 0.9f; },
            } },
        });
        return true;
    }
}
