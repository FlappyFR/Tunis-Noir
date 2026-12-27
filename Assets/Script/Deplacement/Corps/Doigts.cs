using System.Collections.Generic;
using UnityEngine;

/// <summary>Les doigts d'une main, préparés en pose en T (paumes vers le bas, pouces devant). Marche avec tout squelette Humanoid.</summary>
public sealed class Doigts
{
    // Flexion des phalanges : pouce, index, majeur, annulaire, auriculaire (trois valeurs chacun) ; puis opposition du pouce
    public static readonly float[] Detendus = { 6f, 12f, 10f,  14f, 20f, 12f,  18f, 24f, 14f,  20f, 26f, 15f,  22f, 27f, 16f,  12f };
    public static readonly float[] Ouverts = { 0f, 2f, 2f,  6f, 10f, 6f,  7f, 11f, 6f,  8f, 12f, 7f,  10f, 14f, 8f,  8f };
    public static readonly float[] Volant = { 12f, 22f, 20f,  50f, 74f, 40f,  54f, 76f, 42f,  55f, 76f, 42f,  52f, 74f, 40f,  30f };
    public static readonly float[] Index = { 16f, 30f, 22f,  10f, 12f, 8f,  62f, 78f, 40f,  66f, 80f, 40f,  66f, 80f, 40f,  36f };
    public static readonly float[] Pommeau = { 10f, 22f, 16f,  30f, 44f, 26f,  34f, 48f, 28f,  36f, 48f, 28f,  38f, 46f, 28f,  34f };
    /// <summary>Main posée sur la boule d'un levier de vitesse.</summary>
    public static readonly float[] Levier = { 6f, 24f, 18f,  40f, 48f, 24f,  43f, 52f, 26f,  46f, 52f, 26f,  46f, 48f, 26f,  26f };
    public static readonly float[] Plats = { 0f, 4f, 4f,  2f, 4f, 3f,  2f, 4f, 3f,  2f, 4f, 3f,  3f, 5f, 3f,  4f };
    public static readonly float[] Pince = { 20f, 28f, 16f,  44f, 46f, 22f,  50f, 58f, 30f,  58f, 66f, 34f,  62f, 70f, 36f,  44f };

    private readonly Transform[,] os = new Transform[5, 3];
    private readonly Quaternion[,] repos = new Quaternion[5, 3];
    private readonly Vector3[,] axe = new Vector3[5, 3];
    private readonly Vector3 axeOpposition;
    private readonly Transform mainOs;
    private readonly Dictionary<(int, float[]), Vector3> bouts = new Dictionary<(int, float[]), Vector3>();

    /// <summary>Du repère de l'os de la main à : avant = doigts, haut = pouce.</summary>
    public readonly Quaternion Repere;
    /// <summary>Du poignet à la base du majeur, en mètres.</summary>
    public readonly float LongueurPaume;

    public Doigts(Animator animator, bool droite)
    {
        Transform Os(HumanBodyBones g, HumanBodyBones d) => animator.GetBoneTransform(droite ? d : g);
        Transform main = Os(HumanBodyBones.LeftHand, HumanBodyBones.RightHand), coude = Os(HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm);
        Transform majeur = Os(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
        mainOs = main;
        Vector3 vers = (majeur != null ? majeur.position - main.position : main.position - coude.position).normalized;
        Vector3 pouce = Vector3.ProjectOnPlane(animator.transform.forward, vers).normalized, paume = -animator.transform.up;
        LongueurPaume = majeur != null ? Vector3.Distance(majeur.position, main.position) : 0.09f;
        Repere = Quaternion.Inverse(main.rotation) * Quaternion.LookRotation(vers, pouce);
        Vector3 flexion = Vector3.Cross(vers, paume).normalized;
        for (int i = 0; i < 5; i++)
        {
            int premier = (int)(droite ? HumanBodyBones.RightThumbProximal : HumanBodyBones.LeftThumbProximal) + i * 3;
            for (int j = 0; j < 3; j++)
            {
                var o = os[i, j] = animator.GetBoneTransform((HumanBodyBones)(premier + j));
                if (o == null) continue;
                repos[i, j] = o.localRotation;
                Vector3 a = flexion;
                if (i == 0)
                {
                    // Le pouce plie vers la paume autour de son propre axe
                    var suite = j < 2 ? animator.GetBoneTransform((HumanBodyBones)(premier + j + 1)) : null;
                    Vector3 direction = suite != null ? (suite.position - o.position).normalized : j > 0 && os[i, j - 1] != null ? (o.position - os[i, j - 1].position).normalized : pouce;
                    a = Vector3.Cross(direction, vers * 0.4f - pouce).normalized;
                    if (a.sqrMagnitude < 0.5f) a = flexion;
                }
                axe[i, j] = Quaternion.Inverse(o.rotation) * a;
                if (i == 0 && j == 0) axeOpposition = Quaternion.Inverse(o.rotation) * (droite ? vers : -vers);
            }
        }
    }

    /// <summary>
    /// Flexion des doigts pour entourer un cylindre (volant, levier, poignée...). centre et axe : dans le repère de la main
    /// (x vers la droite du repère, y = pouce, z = doigts), en mètres. Chaque phalange se pose à la surface. À calculer une fois, pas à chaque image.
    /// </summary>
    public float[] Entourer(Transform main, Vector3 centre, Vector3 axe, float rayon, float[] pouce, float chair = 0.0085f)
    {
        var f = (float[])Volant.Clone();
        for (int k = 0; k < 3; k++) f[k] = pouce[k];
        f[15] = pouce[15];
        var garde = new Quaternion[5, 3];
        for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++) if (os[i, j] != null) garde[i, j] = os[i, j].localRotation;
        Quaternion repere = main.rotation * Repere;
        Vector3 c = main.position + repere * centre, a = (repere * axe).normalized;
        float Distance(Vector3 p) => Vector3.ProjectOnPlane(p - c, a).magnitude;
        for (int i = 1; i < 5; i++)
        {
            for (int j = 0; j < 3; j++) if (os[i, j] != null) os[i, j].localRotation = repos[i, j];
            for (int j = 0; j < 3; j++)
            {
                if (os[i, j] == null) continue;
                // Bout de cette phalange : l'os suivant, ou la même longueur que la précédente pour la dernière
                Vector3 bout = j < 2 && os[i, j + 1] != null ? os[i, j + 1].localPosition : os[i, j].InverseTransformVector(os[i, j].position - os[i, j - 1].position) * 0.85f;
                float voulu = 95f;
                for (float x = 0f; x <= 95f; x += 1f)
                {
                    os[i, j].localRotation = repos[i, j] * Quaternion.AngleAxis(x, axe_(i, j));
                    if (Distance(os[i, j].TransformPoint(bout)) > rayon + chair) continue;
                    voulu = x;
                    break;
                }
                f[i * 3 + j] = voulu;
                os[i, j].localRotation = repos[i, j] * Quaternion.AngleAxis(voulu, axe_(i, j));
            }
        }
        for (int i = 0; i < 5; i++) for (int j = 0; j < 3; j++) if (os[i, j] != null) os[i, j].localRotation = garde[i, j];
        return f;
    }
    private Vector3 axe_(int i, int j) => axe[i, j];

    public Transform Bout(int doigt) => os[doigt, 2] != null ? os[doigt, 2] : os[doigt, 1];

    /// <summary>
    /// Où se trouve le bout de ce doigt quand la main a cette pose, dans le repère de la main (y = pouce, z = doigts), en mètres depuis le poignet.
    /// Sert à poser le doigt exactement sur un bouton. Retenu pour chaque pose.
    /// </summary>
    public Vector3 PlaceDuBout(int doigt, float[] pose)
    {
        if (bouts.TryGetValue((doigt, pose), out var place)) return place;
        if (os[doigt, 0] == null || os[doigt, 1] == null || os[doigt, 2] == null) return new Vector3(0f, 0f, LongueurPaume * 1.9f);
        var garde = new Quaternion[3];
        for (int j = 0; j < 3; j++) garde[j] = os[doigt, j].localRotation;
        for (int j = 0; j < 2; j++)
        {
            Quaternion r = repos[doigt, j];
            if (doigt == 0 && j == 0) r *= Quaternion.AngleAxis(pose[15], axeOpposition);
            os[doigt, j].localRotation = r * Quaternion.AngleAxis(pose[doigt * 3 + j], axe[doigt, j]);
        }
        // Le bout de la dernière phalange est un peu plus court que celle d'avant (le squelette s'arrête à l'articulation)
        os[doigt, 2].localRotation = repos[doigt, 2];
        Vector3 bout = os[doigt, 2].InverseTransformVector(os[doigt, 2].position - os[doigt, 1].position) * 0.85f;
        os[doigt, 2].localRotation = repos[doigt, 2] * Quaternion.AngleAxis(pose[doigt * 3 + 2], axe[doigt, 2]);
        place = Quaternion.Inverse(mainOs.rotation * Repere) * (os[doigt, 2].TransformPoint(bout) - mainOs.position);
        for (int j = 0; j < 3; j++) os[doigt, j].localRotation = garde[j];
        return bouts[(doigt, pose)] = place;
    }

    /// <summary>
    /// Place de la base, des deux articulations et du bout d'un doigt pour ces flexions, dans le repère de la main (x = côté droit du repère, y = pouce, z = doigts).
    /// Calcul pur : aucun os ne bouge. Sert à chercher une prise. opposition : pour le pouce seulement.
    /// </summary>
    public bool Points(int doigt, float a, float b, float c, float opposition, Vector3[] p)
    {
        if (os[doigt, 0] == null || os[doigt, 1] == null || os[doigt, 2] == null || os[doigt, 0].parent != mainOs) return false;
        float taille = mainOs.lossyScale.x;
        Quaternion q0 = repos[doigt, 0];
        if (doigt == 0) q0 *= Quaternion.AngleAxis(opposition, axeOpposition);
        q0 *= Quaternion.AngleAxis(a, axe[doigt, 0]);
        Quaternion q1 = q0 * repos[doigt, 1] * Quaternion.AngleAxis(b, axe[doigt, 1]), q2 = q1 * repos[doigt, 2] * Quaternion.AngleAxis(c, axe[doigt, 2]);
        Vector3 l1 = os[doigt, 1].localPosition, l2 = os[doigt, 2].localPosition;
        // La dernière phalange continue tout droit, un peu plus courte que celle d'avant
        Vector3 bout = Quaternion.Inverse(repos[doigt, 2]) * l2 * 0.85f;
        p[0] = os[doigt, 0].localPosition;
        p[1] = p[0] + q0 * l1;
        p[2] = p[1] + q1 * l2;
        p[3] = p[2] + q2 * bout;
        Quaternion versLaMain = Quaternion.Inverse(Repere);
        for (int i = 0; i < 4; i++) p[i] = versLaMain * (p[i] * taille);
        return true;
    }

    /// <summary>Entre le pouce et l'index, dans le repère de la main : là où l'on pince.</summary>
    public Vector3 PlaceDeLaPince(float[] pose) => (PlaceDuBout(0, pose) + PlaceDuBout(1, pose)) * 0.5f;

    public void Plier(float[] flexions, float poids = 1f)
    {
        if (poids <= 0f) return;
        for (int i = 0; i < 5; i++)
            for (int j = 0; j < 3; j++)
            {
                if (os[i, j] == null) continue;
                Quaternion pliee = repos[i, j];
                if (i == 0 && j == 0) pliee *= Quaternion.AngleAxis(flexions[15], axeOpposition);
                pliee *= Quaternion.AngleAxis(flexions[i * 3 + j], axe[i, j]);
                os[i, j].localRotation = Quaternion.Slerp(os[i, j].localRotation, pliee, poids);
            }
    }
}
