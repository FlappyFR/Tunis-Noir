using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// La conduite doit rester identique : même trajet, mêmes commandes, comparés à un enregistrement fait avant le travail
/// sur le conducteur (étiquette Git « avant-nuit »). Effacer ConduiteReference.txt le refait au prochain lancement.
/// </summary>
public static class EssaisConduite
{
    private const string Fichier = "Assets/Script/Editor/Essais/ConduiteReference.txt";

    [Essai("Conduite", 10)]
    public static async Awaitable ConduiteIdentique(Banc b)
    {
        await b.Placer(new Vector3(-20f, 0f, 0f));
        // Une image = exactement un pas de physique, toujours au même moment : le résultat est alors toujours le même
        Time.captureDeltaTime = 0.02f + 0.01f - (float)(Time.timeAsDouble - Time.fixedTimeAsDouble);
        await b.Image();
        Time.captureDeltaTime = 0.02f;
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Vehicles/Carthago406/Carthago406.prefab");
        var auto = Object.Instantiate(prefab, new Vector3(-100f, 0.05f, -150f), Quaternion.identity);
        var car = auto.GetComponent<CarController>();
        await b.Image(100);
        car.HasDriver = true;

        var mesures = new List<string>();
        async Awaitable Rouler(float duree, params Key[] touches)
        {
            b.ToutRelacher();
            b.Appuyer(touches);
            for (float t = 0f; t < duree - 0.001f; t += 0.5f)
            {
                await b.Image(25);
                Vector3 p = car.transform.position - new Vector3(-100f, 0f, -150f);
                mesures.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.000} {1:0.000} {2:0.00} {3:0.00}", p.x, p.z, car.SpeedKmh, car.transform.eulerAngles.y));
            }
        }
        await Rouler(6f, Key.W);
        await Rouler(1.5f, Key.W, Key.D);
        await Rouler(1.5f, Key.W, Key.A);
        await Rouler(4f, Key.S);
        await Rouler(1.5f, Key.S);
        await Rouler(3f, Key.W);
        await Rouler(1.5f, Key.W, Key.D, Key.Space);
        await Rouler(2f);
        b.ToutRelacher();
        Object.Destroy(auto);

        if (!File.Exists(Fichier))
        {
            File.WriteAllLines(Fichier, mesures);
            b.Vrai("trajet de référence enregistré", true, mesures.Count + " mesures");
            return;
        }
        var reference = File.ReadAllLines(Fichier);
        float pireDistance = 0f, pireVitesse = 0f, longueur = 0f;
        float[] Lire(string l) => l.Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        for (int i = 0; i < reference.Length && i < mesures.Count; i++)
        {
            float[] r = Lire(reference[i]), m = Lire(mesures[i]);
            if (i > 0) { float[] q = Lire(reference[i - 1]); longueur += Vector2.Distance(new Vector2(q[0], q[1]), new Vector2(r[0], r[1])); }
            pireDistance = Mathf.Max(pireDistance, Vector2.Distance(new Vector2(r[0], r[1]), new Vector2(m[0], m[1])));
            pireVitesse = Mathf.Max(pireVitesse, Mathf.Abs(r[2] - m[2]));
        }
        b.Vrai("même trajet, à 1 % près", reference.Length == mesures.Count && pireDistance < longueur * 0.01f, $"écart {pireDistance:0.000} m sur {longueur:0} m");
        b.Vrai("même vitesse, à 1 km/h près", pireVitesse < 1f, $"{pireVitesse:0.00} km/h");
        // Sur la machine qui a fait la référence, le résultat est le même au chiffre près : le moindre écart veut dire qu'on a touché à la conduite
        b.Vrai("identique au chiffre près", mesures.SequenceEqual(reference.Select(l => l.Trim())), $"écart {pireDistance:0.0000} m, {pireVitesse:0.000} km/h");
    }
}
