using UnityEngine;

/// <summary>
/// Le chemin d'une animation (son « root motion »), corrigé pour passer exactement par un vrai bord et finir exactement dessus.
/// Le personnage est amené à la bonne place pendant les premiers instants, sans perdre brusquement son élan.
/// </summary>
public sealed class TrajetAuBord
{
    private MesuresClip mesures;
    private Vector3 bord, avant, droite, ecart, elan;
    private float yDepart, yArrivee, clipDepart, clipArrivee, bosse, debut, lacet, correction, vitesse;
    private Quaternion face;

    /// <summary>Direction du geste au départ (vers le mur pour monter, vers le vide pour descendre).</summary>
    public Vector3 Avant => avant;

    /// <param name="corps">Le personnage, là où il est.</param>
    /// <param name="vitesseActuelle">Sa vitesse horizontale : elle s'éteint en douceur dans celle du geste.</param>
    /// <param name="direction">Vers où avance l'animation, dans le monde.</param>
    /// <param name="hauteurFinale">Hauteur des pieds à la fin, dans le monde.</param>
    /// <param name="depuis">Moment du clip où le geste commence.</param>
    /// <param name="fin">Moment du clip où il se termine.</param>
    /// <param name="rapidite">Vitesse de lecture du clip.</param>
    public void Commencer(Transform corps, Vector3 vitesseActuelle, MesuresClip m, in Bord b, Vector3 direction, float hauteurFinale, float depuis, float fin, float rapidite, float dureeCorrection = 0.15f, float saut = 0f)
    {
        (mesures, bord, avant, debut, correction, vitesse, bosse) = (m, b.point, direction, depuis, dureeCorrection, rapidite, saut);
        droite = Vector3.Cross(Vector3.up, avant);
        face = Quaternion.LookRotation(avant);
        yDepart = corps.position.y;
        yArrivee = hauteurFinale;
        clipDepart = m.Chemin(depuis).y;
        clipArrivee = m.Chemin(fin).y;
        ecart = corps.position - SurLeClip(depuis);
        ecart.y = 0f;
        Vector3 vClip = (SurLeClip(depuis + 0.02f) - SurLeClip(depuis)) / 0.02f * rapidite;
        elan = Vector3.ProjectOnPlane(vitesseActuelle - vClip, Vector3.up);
        lacet = Mathf.DeltaAngle(face.eulerAngles.y + m.Cap(depuis), corps.eulerAngles.y);
        // Plus il est loin ou rapide, plus il lui faut de temps pour se placer : jamais plus vite que 6 m/s de correction
        correction = Mathf.Clamp(Mathf.Max(dureeCorrection, ecart.magnitude / 4f), 0.05f, 0.45f);
    }

    /// <summary>Part de la montée ou de la descente déjà faite.</summary>
    public float Part(float t) => Mathf.Abs(clipArrivee - clipDepart) < 0.05f ? 0f : (mesures.Chemin(t).y - clipDepart) / (clipArrivee - clipDepart);

    private Vector3 SurLeClip(float t)
    {
        Vector3 c = mesures.Chemin(t);
        return bord + avant * (c.z - mesures.bord.x) + droite * (c.x - mesures.Chemin(debut).x);
    }

    /// <summary>Place et rotation du personnage à ce moment du clip.</summary>
    public (Vector3 position, Quaternion rotation) A(float t)
    {
        Vector3 p = SurLeClip(t);
        float s = Mathf.Clamp01((t - debut) / Mathf.Max(0.01f, vitesse) / correction), s2 = s * s, s3 = s2 * s;
        p += ecart * (1f - 3f * s2 + 2f * s3) + elan * (correction * (s - 2f * s2 + s3));
        p.y = Mathf.LerpUnclamped(yDepart, yArrivee, Part(t));
        return (p, face * Quaternion.Euler(0f, mesures.Cap(t) + lacet * (1f - 3f * s2 + 2f * s3), 0f));
    }
}
