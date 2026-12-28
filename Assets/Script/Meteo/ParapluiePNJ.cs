using System.Collections.Generic;
using UnityEngine;

/// <summary>Les passants aussi ont des parapluies (docs/METEO.md, partie 9) : le même objet, les mêmes règles. Seuls ceux qui restent dehors sous la pluie l'ouvrent, près du joueur, dix au plus.</summary>
public static class ParapluiePNJ
{
    /// <summary>Part des gens qui en ont pris un.</summary>
    public const float Part = 0.45f;
    public const int Maximum = 10;
    public const float Pres = 40f, Loin = 55f;
    public static bool Actif { get; set; } = true;
    public static int Nombre => ouverts.Count;

    private static readonly List<(Parapluie p, PedestrianAI ia)> ouverts = new List<(Parapluie, PedestrianAI)>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Vider() { ouverts.Clear(); Actif = true; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] private static void Creer() => Object.DontDestroyOnLoad(new GameObject("Parapluies").AddComponent<Battement>().gameObject);

    /// <summary>Toujours la même réponse pour la même personne.</summary>
    public static bool EnA(FichePNJ f) => f.Hasard(77) < Part && f.Genre != TypeDePersonne.Adolescent;

    private class Battement : MonoBehaviour
    {
        private float prochain;
        private void Update()
        {
            if (Time.time < prochain) return;
            prochain = Time.time + 0.6f;
            bool pleut = Actif && Meteo.Actif && Meteo.Etat.pluie > 1f;
            for (int i = ouverts.Count - 1; i >= 0; i--)
            {
                var (p, ia) = ouverts[i];
                if (p == null) { ouverts.RemoveAt(i); continue; }
                if (!p.Possede) { Object.Destroy(p); ouverts.RemoveAt(i); continue; } // lâché, ou emporté par le vent
                bool peur = ia == null || ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle);
                if (peur && p.EnMain) { p.Lacher(); continue; } // il s'enfuit : il le jette
                bool garde = pleut && OeilDuJoueur.Pres(p.transform.position, Loin) && !CarteAbri.Abrite(p.transform.position + Vector3.up * 2.4f);
                if (!garde && p.Actuelle == Parapluie.Etape.Ouvert) p.Fermer();
                else if (p.Actuelle == Parapluie.Etape.Range) { if (garde) p.Ouvrir(); else if (!pleut || !OeilDuJoueur.Pres(p.transform.position, Loin)) { p.Oter(); Object.Destroy(p); ouverts.RemoveAt(i); } }
            }
            if (!pleut || ouverts.Count >= Maximum) return;
            foreach (var ia in PedestrianAI.All)
            {
                if (ouverts.Count >= Maximum) break;
                if (ia == null || ia.CurrentState is not (PedestrianAI.State.Walking or PedestrianAI.State.Idle) || !OeilDuJoueur.Pres(ia.transform.position, Pres) || ia.TryGetComponent<Parapluie>(out _)) continue;
                if (!ia.TryGetComponent<CorpsPNJ>(out var c) || !c.Valide || !c.Debout || ia.TryGetComponent<Reconnaissance>(out _) || ia.TryGetComponent<ChapeauEnvole>(out _) || !EnA(FichePNJ.De(ia.gameObject))) continue;
                Donner(ia.gameObject);
            }
        }
    }

    /// <summary>Lui en donne un et l'ouvre dès qu'il pleut.</summary>
    public static Parapluie Donner(GameObject qui)
    {
        if (qui.TryGetComponent<Parapluie>(out var deja)) return deja;
        var p = qui.AddComponent<Parapluie>();
        float h = FichePNJ.De(qui).Hasard(78);
        p.Donner(h < 0.55f ? 0 : h < 0.85f ? 1 : 2);
        p.Lache += (o, _) => o.AddComponent<ObjetOublie>();
        ouverts.Add((p, qui.GetComponent<PedestrianAI>()));
        return p;
    }
}
