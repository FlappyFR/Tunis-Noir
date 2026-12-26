using UnityEngine;

public static partial class SceneEssai
{
    /// <summary>Portes : un mur par porte, tous les 8 m. Le plan des portes est en z = 0 ; du côté -z on pousse, du côté +z on tire.</summary>
    private static void ElementPortes()
    {
        var g = Groupe("Portes", new Vector3(40f, 0f, 70f));
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);
        Encadrer(g, 0f, 0.9f, beton);
        PoserPorte("Porte simple", g, 0f - 0.45f, true, Porte.Verrou.Aucun);
        Encadrer(g, 8f, 0.9f, beton);
        PoserPorte("Porte verrouillée", g, 8f - 0.45f, true, Porte.Verrou.Ferme);
        Encadrer(g, 16f, 0.9f, beton);
        PoserPorte("Porte au verrou fragile", g, 16f - 0.45f, true, Porte.Verrou.Fragile);
        Encadrer(g, 24f, 0.9f, beton);
        PoserPorte("Porte bloquée derrière", g, 24f - 0.45f, true, Porte.Verrou.Aucun);
        Poser("Caisse lourde", g, new Vector3(24.1f, 0f, 0.75f), new Vector3(0.8f, 0.8f, 0.6f), beton);
        Encadrer(g, 32f, 1.8f, beton);
        var a = PoserPorte("Battant gauche", g, 32f - 0.9f, true, Porte.Verrou.Aucun);
        var b = PoserPorte("Battant droit", g, 32f + 0.9f, false, Porte.Verrou.Aucun);
        (a.jumelle, b.jumelle) = (b, a);
        Encadrer(g, 40f, 0.9f, beton);
        PoserPorte("Porte, gonds à droite", g, 40f + 0.45f, false, Porte.Verrou.Aucun);
        Encadrer(g, 48f, 0.9f, beton);
        PoserPorte("Porte bloquée à moitié", g, 48f - 0.45f, true, Porte.Verrou.Aucun);
        Poser("Caisse un peu plus loin", g, new Vector3(47.72f, 0f, 0.85f), new Vector3(0.4f, 0.8f, 0.5f), beton);
    }

    /// <summary>La rampe de l'escalier, à gauche en montant : main courante à 92 cm au-dessus des marches.</summary>
    private static void ElementRampe()
    {
        var metal = Matiere("Metal", new Color(0.32f, 0.33f, 0.35f));
        var g = Groupe("Rampe d'escalier", new Vector3(54.72f, 1.01f, 0f));
        var r = g.gameObject.AddComponent<Rampe>();
        r.arrivee = new Vector3(0f, 2.88f, 4.8f);
        void Tube(string nom, Vector3 a, Vector3 b, float rayon)
        {
            var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            o.name = nom;
            Object.DestroyImmediate(o.GetComponent<Collider>());
            o.transform.SetParent(g, false);
            o.transform.localPosition = (a + b) * 0.5f;
            o.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            o.transform.localScale = new Vector3(rayon * 2f, Vector3.Distance(a, b) * 0.5f, rayon * 2f);
            o.GetComponent<Renderer>().sharedMaterial = metal;
        }
        Tube("Main courante", Vector3.zero, r.arrivee, r.rayon);
        for (int i = 0; i <= 4; i++) Tube("Poteau", r.arrivee * (i / 4f), r.arrivee * (i / 4f) + Vector3.down * 0.95f, 0.015f);
    }

    /// <summary>Monté le temps d'un essai : une terrasse à 3 m avec une porte, une rue de 6 m, une autre terrasse avec un mur où se cacher.</summary>
    public static GameObject Parcours(Vector3 origine)
    {
        var beton = Matiere("Beton", new Color(0.55f, 0.54f, 0.52f), 2f);
        var g = Groupe("Parcours", origine);
        Poser("Terrasse", g, new Vector3(0f, 0f, 15f), new Vector3(5f, 3f, 30f), beton);
        Poser("Terrasse d'en face", g, new Vector3(0f, 0f, 46f), new Vector3(5f, 3f, 20f), beton);
        Poser("Mur", g, new Vector3(0f, 3f, 51f), new Vector3(4f, 2.2f, 0.3f), beton);
        var haut = Groupe("Porte du parcours", origine + new Vector3(0f, 3f, 12f));
        haut.SetParent(g, true);
        Encadrer(haut, 0f, 0.9f, beton);
        PoserPorte("Porte", haut, -0.45f, true, Porte.Verrou.Aucun);
        Physics.SyncTransforms();
        return g.gameObject;
    }

    // Un mur de 5 m avec une ouverture de cette largeur
    private static void Encadrer(Transform g, float x, float ouverture, Material m)
    {
        float cote = (5f - ouverture) * 0.5f;
        Poser("Mur", g, new Vector3(x - (ouverture + cote) * 0.5f, 0f, 0f), new Vector3(cote, 3f, 0.16f), m);
        Poser("Mur", g, new Vector3(x + (ouverture + cote) * 0.5f, 0f, 0f), new Vector3(cote, 3f, 0.16f), m);
        Bloc("Linteau", g, new Vector3(x, 2.58f, 0f), new Vector3(ouverture, 0.84f, 0.16f), m);
    }

    /// <summary>gauche : gonds à gauche quand on la pousse. Elle s'ouvre toujours vers +z.</summary>
    private static Porte PoserPorte(string nom, Transform parent, float gonds, bool gauche, Porte.Verrou verrou)
    {
        var bois = Matiere("Bois", new Color(0.36f, 0.23f, 0.14f));
        var laiton = Matiere("Laiton", new Color(0.75f, 0.62f, 0.32f));
        var o = new GameObject(nom).transform;
        o.SetParent(parent, false);
        o.localPosition = new Vector3(gonds, 0f, 0.05f);
        o.localRotation = Quaternion.Euler(0f, gauche ? 0f : 180f, 0f);
        var p = o.gameObject.AddComponent<Porte>();
        p.ouvreVersLAvant = gauche;
        p.verrou = verrou;
        var battant = new GameObject("Battant").transform;
        battant.SetParent(o, false);
        var corps = battant.gameObject.AddComponent<Rigidbody>();
        corps.isKinematic = true;
        Bloc("Panneau", battant, new Vector3(p.largeur * 0.5f, p.hauteur * 0.5f + 0.02f, 0f), new Vector3(p.largeur - 0.02f, p.hauteur, p.epaisseur), bois);
        for (int c = -1; c <= 1; c += 2)
            Object.DestroyImmediate(Bloc("Poignée", battant, new Vector3(p.largeur - 0.1f, p.hauteurPoignee, c * 0.05f), new Vector3(0.13f, 0.022f, 0.022f), laiton).GetComponent<Collider>());
        p.battant = battant;
        return p;
    }
}
