using System.Collections.Generic;
using System.Linq;
using TunisNoir.Ville;
using UnityEngine;

/// <summary>Le réseau de circulation de La Goulette : il suit les vraies rues, les sens uniques et les stops, et des voitures y roulent.</summary>
public static class EssaisReseau
{
    private static IEnumerable<RoadNetwork.Lane> Voies(RoadNetwork r) => r.Edges.SelectMany(e => new[] { e.forwardLane, e.backwardLane }).Where(l => l != null);

    /// <summary>Le dessin du réseau, sans voiture.</summary>
    [Essai("GouletteReseau", 946)]
    public static async Awaitable ReseauDessin(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var r = RoadNetwork.Instance; b.Vrai("la scène a son réseau", r != null && r.IsBuilt && r.Donnees != null); if (r == null || !r.IsBuilt) return; var sol = VilleCalculee.Sol(); int points = 0, dehors = 0; var ou = new Dictionary<string, int>();
        foreach (var l in Voies(r)) for (float d = l.StartNode.radius; d <= l.Length - l.EndNode.radius; d += 3f) { Vector3 p = l.PointAt(d); points++; if (sol.GenreEn(new P2(p.x, p.z)) == SolVille.Genre.Route) continue; dehors++; string k = r.Donnees.rues[l.edge.id].nom ?? "sans nom"; ou.TryGetValue(k, out int n); ou[k] = n + 1; }
        b.Vrai("les voies restent sur la chaussée", points > 5000 && dehors < points * 0.005f, $"{dehors} points dehors sur {points} {string.Join(", ", ou.OrderByDescending(x => x.Value).Take(5).Select(x => x.Key + " " + x.Value))}");
        int seuls = r.Edges.Count(e => e.oneWay), retours = r.Edges.Count(e => e.oneWay && e.backwardLane != null), stops = Voies(r).Count(l => l.RuleAtEnd == RegleCarrefour.Stop), cedez = Voies(r).Count(l => l.RuleAtEnd == RegleCarrefour.Cedez); b.Vrai("les sens uniques n'ont pas de voie de retour", seuls > 20 && retours == 0, $"{seuls} rues à sens unique sur {r.Edges.Count}"); b.Vrai("les stops et les cédez le passage sont dans le réseau", stops > 10 && cedez > 10, $"{stops} stops, {cedez} cédez le passage, {r.Donnees.passages.Length} passages piétons, {r.Donnees.laissees} rues laissées");
        // De partout à partout, en suivant les voies
        int Atteints(bool avant) { var vus = new HashSet<RoadNetwork.Node> { r.Nodes[0] }; var pile = new Stack<RoadNetwork.Node>(vus); while (pile.Count > 0) { var n = pile.Pop(); foreach (var e in n.edges) foreach (var l in new[] { e.forwardLane, e.backwardLane }) if (l != null && (avant ? l.StartNode : l.EndNode) == n && vus.Add(avant ? l.EndNode : l.StartNode)) pile.Push(avant ? l.EndNode : l.StartNode); } return vus.Count; }
        b.Vrai("on va de partout à partout sans prendre un sens interdit", Atteints(true) == r.Nodes.Count && Atteints(false) == r.Nodes.Count, $"{r.Nodes.Count} carrefours, {r.Edges.Sum(e => e.length) / 1000f:0.0} km"); await b.Image(1);
    }

    /// <summary>Huit voitures dans le centre pendant quarante secondes, dont une devant un stop.</summary>
    [Essai("GouletteReseauAutos", 947)]
    public static async Awaitable ReseauVoitures(Banc b)
    {
        await EssaisGoulette.Ouvrir(b); var r = RoadNetwork.Instance; b.Vrai("la scène a son réseau", r != null && r.IsBuilt); if (r == null || !r.IsBuilt) return; Random.InitState(1234); var centre = new Vector3(120f, 0f, 120f);
        var stop = Voies(r).Where(l => l.RuleAtEnd == RegleCarrefour.Stop && l.Length > 45f && l.EndNode.IsJunction).OrderBy(l => (l.EndNode.position - centre).sqrMagnitude).First(); centre = stop.EndNode.position; Vector3 ici = centre + new Vector3(0f, 0.3f, 0f); await b.Placer(ici); await EssaisGoulette.Prete(b); b.Vue.enabled = true;
        // Le joueur regarde du trottoir, à quatre mètres au moins de toute voie : une voiture qui tourne s'arrêterait pour lui, et elle aurait raison
        var sol = VilleCalculee.Sol(); var pres = Voies(r).Where(l => (l.PointAt(l.Length * 0.5f) - centre).magnitude < l.Length * 0.5f + 40f).ToList(); bool Loin(Vector3 p) { foreach (var l in pres) for (float d = 0f; d <= l.Length; d += 1f) { Vector3 q = l.PointAt(d) - p; q.y = 0f; if (q.sqrMagnitude < 16f) return false; } return true; }
        for (float k = 0f; k < 288f; k++) { Vector3 p = centre + Quaternion.Euler(0f, k % 24f * 15f, 0f) * Vector3.forward * (stop.EndNode.radius + 5f + Mathf.Floor(k / 24f) * 1.5f); if (sol.GenreEn(new P2(p.x, p.z)) is not (SolVille.Genre.Trottoir or SolVille.Genre.Cour) || !Loin(p)) continue; await b.Placer(new Vector3(p.x, (float)sol.Hauteur(new P2(p.x, p.z)) + 0.2f, p.z)); break; }
        var autos = new List<(TrafficCar t, Rigidbody c, float[] m)>(); void Mettre(RoadNetwork.Lane l, float d) { Vector3 f = l.DirectionAt(d); var o = EssaisVie.Voiture("Carthago406/Carthago406", l.PointAt(d) + Vector3.up * 0.15f); o.transform.rotation = Quaternion.LookRotation(f); Physics.SyncTransforms(); var t = o.AddComponent<TrafficCar>(); t.Init(r, l, d); autos.Add((t, o.GetComponent<Rigidbody>(), new float[2])); }
        try
        {
            Mettre(stop, stop.Length - stop.EndNode.radius - 28f); for (int k = 0; k < 7; k++) if (r.TryGetSpawnPoint(centre, 25f, 150f, (p, f) => autos.All(x => (x.c.position - p).sqrMagnitude > 400f), out var l, out float d)) Mettre(l, d); int contresens = 0, perdues = 0; float auStop = 99f; bool passe = false; var avant = autos.Select(x => x.c.position).ToArray();
            for (float t = 0f; t < 40f; t += Time.fixedDeltaTime)
            {
                await Awaitable.FixedUpdateAsync();
                for (int i = 0; i < autos.Count; i++) { var x = autos[i]; Vector3 p = x.c.position, v = x.c.linearVelocity; x.m[0] += Vector3.Distance(p, avant[i]); avant[i] = p; if (v.magnitude < 3f) continue; if (r.TryFindNearestLane(p, Vector3.zero, 1.2f, out var l, out float d) && l.edge.oneWay && d > l.StartNode.radius + 4f && d < l.Length - l.EndNode.radius - 4f && Vector3.Dot(v.normalized, l.DirectionAt(d)) < -0.7f) contresens++; }
                if (!passe) { var c = autos[0].c; float reste = Vector3.Distance(c.position, stop.EndNode.position) - stop.EndNode.radius; if (reste < 9f) auStop = Mathf.Min(auStop, c.linearVelocity.magnitude * 3.6f); if (autos[0].m[0] > 34f + stop.EndNode.radius) passe = true; }
            }
            foreach (var x in autos) if (x.t.IsStuck) perdues++; float moins = autos.Min(x => x.m[0]); b.Vrai("les voitures roulent dans les rues de la ville", autos.Count == 8 && perdues == 0 && autos.Count(x => x.m[0] > 60f) >= 6, $"{autos.Count} voitures, {string.Join(", ", autos.Select(x => x.m[0].ToString("0")))} m en 40 s, {perdues} bloquées"); b.Vrai("aucune ne prend un sens interdit", contresens == 0, $"{contresens} pas à contresens"); b.Vrai("la voiture marque le stop, puis repart", auStop < 3f && passe, $"au plus lent {auStop:0.0} km/h devant la ligne, {autos[0].m[0]:0} m parcourus");
        }
        finally { foreach (var x in autos) if (x.t != null) Object.Destroy(x.t.gameObject); }
        await b.Image(3);
    }
}
