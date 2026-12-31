using UnityEngine;

/// <summary>À l'arrêt, les genoux ne vont pas de droite à gauche : ils restent au-dessus des pieds.</summary>
public static class EssaisGenoux
{
    private static readonly Vector3 Plat = new Vector3(-40f, 0f, 0f);

    /// <summary>Le genou, de côté, par rapport à la ligne hanche-cheville : étendue en cm, vitesse la plus grande en cm/s, et angle du pli.</summary>
    private static async Awaitable<(float etendue, float vitesse, float tours)> Suivre(Banc b, float duree)
    {
        var s = b.Joueur.GetComponent<Squelette>(); var min = new[] { 9f, 9f }; var max = new[] { -9f, -9f }; var avant = new float[2]; var sens = new Vector3[2]; float vite = 0f, tours = 0f; bool deja = false;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            await b.FinImage();
            for (int c = 0; c < 2; c++)
            {
                var j = s.Jambes[c]; Vector3 ligne = (j.bas.position - j.haut.position).normalized, pli = Vector3.ProjectOnPlane(j.milieu.position - j.haut.position, ligne); float x = Vector3.Dot(pli, b.Joueur.transform.right) * 100f;
                min[c] = Mathf.Min(min[c], x); max[c] = Mathf.Max(max[c], x);
                if (deja) { vite = Mathf.Max(vite, Mathf.Abs(x - avant[c]) / Mathf.Max(0.001f, Time.deltaTime)); tours += Vector3.Angle(sens[c], pli); }
                avant[c] = x; sens[c] = pli;
            }
            deja = true;
        }
        return (Mathf.Max(max[0] - min[0], max[1] - min[1]), vite, tours);
    }

    [Essai("Genoux", 371)]
    public static async Awaitable GenouxALArret(Banc b)
    {
        await b.Placer(Plat); var c = b.Joueur.GetComponent<AnimationCorps>(); var a = b.Joueur.GetComponent<AttentesVariees>(); var pieds = b.Joueur.GetComponent<PiedsIK>(); a.enabled = false;
        try
        {
            foreach (var g in new[] { Geste.Attente, Geste.AttenteAppui, Geste.AttenteBras, Geste.AttenteRegard, Geste.AttenteEpaules })
                foreach (bool ik in new[] { false, true })
                {
                    pieds.enabled = ik; await b.Attendre(0.7f); float d = c.Catalogue.De(g).mesures.duree; if (g != Geste.Attente) c.JouerAttente(g);
                    var m = await Suivre(b, d + 0.3f); string dit = $"de côté {m.etendue:0.0} cm, {m.vitesse:0} cm/s, {m.tours:0}° de pli en tout";
                    if (ik) b.Vrai($"{g} : les genoux ne balancent pas", m.etendue < 2f && m.vitesse < 15f, dit); else b.Note($"{g}, animation seule : {dit}");
                }
        }
        finally { pieds.enabled = true; a.enabled = true; }
    }
}
