using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Configure le prefab Carthago406 en voiture pilotable : WheelColliders, roues du CarController,
/// masse, Box Collider et centre de gravité. Se lance tout seul une fois si le prefab n'est pas encore
/// configuré ; relançable par le menu Outils → Tunis Noir → Configurer la Carthago406.
/// </summary>
[InitializeOnLoad]
public static class CarthagoSetup
{
    private const string PrefabPath = "Assets/Vehicles/Carthago406/Carthago406.prefab";
    private static readonly string[] Corners = { "FL", "FR", "RL", "RR" };

    static CarthagoSetup()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) return;
            var car = prefab.GetComponent<CarController>();
            if (car == null) return;
            var wheels = new SerializedObject(car).FindProperty("wheels");
            bool configured = wheels.arraySize == 4 &&
                              wheels.GetArrayElementAtIndex(0).FindPropertyRelative("collider").objectReferenceValue != null;
            if (!configured) Configure();
            if (prefab.GetComponent<VehicleDeformation>() == null) ConfigureDamage();
            if (prefab.GetComponent<VehicleDamageManager>() == null) ConfigurePartsAndGlass();
        };
    }

    [MenuItem("Tools/Tunis Noir/Configurer la Carthago406")]
    public static void Configure()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var car = GetOrAdd<CarController>(root.gameObject);

            // --- Rigidbody : masse d'une berline ---
            var rb = GetOrAdd<Rigidbody>(root.gameObject);
            rb.mass = 1350f;

            // --- Box Collider de carrosserie (ajusté plus bas par le CarController) ---
            var box = GetOrAdd<BoxCollider>(root.gameObject);

            // --- WheelColliders ---
            Transform holder = root.transform.Find("WheelColliders");
            if (holder == null)
            {
                holder = new GameObject("WheelColliders").transform;
                holder.SetParent(root.transform, false);
            }

            var so = new SerializedObject(car);
            var wheels = so.FindProperty("wheels");
            wheels.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                string c = Corners[i];
                Transform t = holder.Find(c);
                if (t == null)
                {
                    t = new GameObject(c).transform;
                    t.SetParent(holder, false);
                }
                var wc = GetOrAdd<WheelCollider>(t.gameObject);
                wc.mass = 20f;

                Transform brake = FindDeep(root.transform, c + "_Brake");
                Transform hub = FindDeep(root.transform, c + "_Hub");
                if (hub == null || brake == null)
                    Debug.LogError($"Carthago406 : {c}_Hub ou {c}_Brake introuvable dans le modèle.");

                bool front = c[0] == 'F';
                var e = wheels.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("collider").objectReferenceValue = wc;
                e.FindPropertyRelative("mesh").objectReferenceValue = hub;
                e.FindPropertyRelative("brakeMesh").objectReferenceValue = brake;
                e.FindPropertyRelative("steer").boolValue = front;
                e.FindPropertyRelative("motor").boolValue = front;   // traction avant, comme une 406
            }

            so.FindProperty("fitCollidersToModel").boolValue = true;
            so.FindProperty("maxSpeedKmh").floatValue = 190f;
            so.FindProperty("zeroTo100Time").floatValue = 9f;
            so.ApplyModifiedPropertiesWithoutUndo();

            // --- Placer les WheelColliders et le Box Collider sur le modèle, et l'enregistrer ---
            Invoke(car, "ApplySuspensionGeometry");
            Invoke(car, "FitCollidersToModel");

            // --- Centre de gravité sur le point prévu par le modèle ---
            Transform com = FindDeep(root.transform, "Point_CenterOfMass");
            if (com != null)
            {
                Vector3 local = root.transform.InverseTransformPoint(com.position);
                so.Update();
                so.FindProperty("centerOfMassOffset").vector3Value = local - box.center;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"Carthago406 configurée : roues FL/FR/RL/RR, masse {rb.mass} kg, " +
                      $"Box Collider {box.size} à {box.center}, centre de gravité décalé de " +
                      $"{new SerializedObject(car).FindProperty("centerOfMassOffset").vector3Value}.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private const string ModelPath = "Assets/Vehicles/Carthago406/Carthago406.fbx";
    private const string CollidersPath = "Assets/Vehicles/Carthago406/Carthago406_Colliders.fbx";
    private const string ColliderPrefix = "COL_";

    // Formes de collision utilisées : tout l'extérieur. Les roues ont leurs WheelColliders ; l'intérieur n'en a pas besoin.
    private static readonly string[] CollisionParts =
    {
        "Body_Cabin", "Body_Floor", "Body_Front", "Body_Rear", "Bumper_F", "Bumper_R", "Door_L", "Door_R", "Hood", "Trunk",
        "Mirror_L", "Mirror_R", "Headlight_L", "Headlight_R", "Taillight_L", "Taillight_R"
    };

    // Jamais froissés (avec tout ce qu'ils contiennent)
    private static readonly string[] RigidParts =
    {
        "FL_Brake", "FR_Brake", "RL_Brake", "RR_Brake", "Seat_Driver", "Seat_Passenger", "Seat_Rear", "SteeringWheel"
    };

    /// <summary>Étape 1 des dégâts : une forme de collision par pièce, et la carrosserie qui se froisse.</summary>
    [MenuItem("Tools/Tunis Noir/Configurer les dégâts de la Carthago406")]
    public static void ConfigureDamage()
    {
        MakeReadable(ModelPath);
        MakeReadable(CollidersPath);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            Transform car = root.transform;
            Transform source = AssetDatabase.LoadAssetAtPath<GameObject>(CollidersPath).transform;
            int added = 0;
            foreach (string part in CollisionParts)
            {
                string colliderName = ColliderPrefix + part;
                Transform shape = FindDeep(source, colliderName);
                // Les quatre morceaux de la caisse vont tous sur "Body"
                Transform target = FindDeep(car, part.StartsWith("Body_") ? "Body" : part);
                if (shape == null || target == null)
                {
                    Debug.LogError($"Carthago406 : forme {colliderName} ou pièce correspondante introuvable.");
                    continue;
                }
                Transform t = FindDeep(car, colliderName);
                if (t == null) t = new GameObject(colliderName).transform;
                t.SetParent(car, false);
                Matrix4x4 m = source.worldToLocalMatrix * shape.localToWorldMatrix;
                t.localPosition = m.GetColumn(3);
                t.localRotation = m.rotation;
                t.localScale = m.lossyScale;
                t.SetParent(target, true); // suivra sa pièce quand elle se détachera

                var mc = GetOrAdd<MeshCollider>(t.gameObject);
                mc.convex = true;
                mc.sharedMesh = shape.GetComponent<MeshFilter>().sharedMesh;
                added++;
            }

            // La boîte ne sert plus aux collisions, mais donne encore ses dimensions aux autres scripts
            root.GetComponent<BoxCollider>().enabled = false;
            // À grande vitesse, la voiture ne doit pas entrer dans un mur avant que le choc soit détecté
            root.GetComponent<Rigidbody>().collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            var so = new SerializedObject(GetOrAdd<VehicleDeformation>(root));
            so.FindProperty("advancedCrush").boolValue = true;
            var rigid = so.FindProperty("doNotDeform");
            rigid.arraySize = RigidParts.Length;
            for (int i = 0; i < RigidParts.Length; i++)
                rigid.GetArrayElementAtIndex(i).objectReferenceValue = FindDeep(car, RigidParts[i]);
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"Dégâts de la Carthago406 configurés : {added} formes de collision, froissement activé.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private const string DebrisPath = "Assets/Vehicles/Carthago406/Carthago406_Debris.fbx";
    private const string DamageDataPath = "Assets/Vehicles/Carthago406/Carthago406_Damage.asset";

    /// <summary>Étapes 2 et 3 des dégâts : pièces détachables et vitres. Remet les réglages du fichier à leurs valeurs de départ.</summary>
    [MenuItem("Tools/Tunis Noir/Configurer les pièces et vitres de la Carthago406")]
    public static void ConfigurePartsAndGlass()
    {
        MakeReadable(DebrisPath);

        var data = AssetDatabase.LoadAssetAtPath<VehicleDamageData>(DamageDataPath);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<VehicleDamageData>();
            AssetDatabase.CreateAsset(data, DamageDataPath);
        }
        data.parts = DefaultParts();
        data.glass = DefaultGlass();
        data.debrisModel = AssetDatabase.LoadAssetAtPath<GameObject>(DebrisPath);
        data.genericShardGroup = "Shards_Quarter_L";
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);

        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            GetOrAdd<VehicleDetachableParts>(root);
            GetOrAdd<VehicleGlassDamage>(root);
            var so = new SerializedObject(GetOrAdd<VehicleDamageManager>(root));
            so.FindProperty("data").objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Debug.Log($"Carthago406 : {data.parts.Length} pièces détachables et {data.glass.Length} vitres configurées.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static DetachablePartSettings[] DefaultParts() => new[]
    {
        new DetachablePartSettings { partName = "Mirror_L", plastic = true, mass = 1.2f, detachSpeed = 4f, fragile = true },
        new DetachablePartSettings { partName = "Mirror_R", plastic = true, mass = 1.2f, detachSpeed = 4f, fragile = true },
        new DetachablePartSettings { partName = "Bumper_F", plastic = true, mass = 9f, loosenSpeed = 7f, detachSpeed = 13f, hangFromFarEnd = true, hingeAxis = Vector3.forward, minAngle = 0f, maxAngle = 14f },
        new DetachablePartSettings { partName = "Bumper_R", plastic = true, mass = 9f, loosenSpeed = 7f, detachSpeed = 13f, hangFromFarEnd = true, hingeAxis = Vector3.forward, minAngle = 0f, maxAngle = 14f },
        // Capot : charnière près du pare-brise, l'avant se lève (rotation négative autour de X)
        new DetachablePartSettings { partName = "Hood", mass = 18f, loosenSpeed = 9f, detachSpeed = 20f, hingeAxis = Vector3.right, minAngle = -62f, maxAngle = -8f, windArea = 1.6f },
        new DetachablePartSettings { partName = "Trunk", mass = 14f, loosenSpeed = 8f, detachSpeed = 19f, hingeAxis = Vector3.right, minAngle = 8f, maxAngle = 70f },
        new DetachablePartSettings { partName = "Door_L", mass = 32f, loosenSpeed = 6f, detachSpeed = 13f, hingeAxis = Vector3.up, minAngle = 3f, maxAngle = 68f },
        new DetachablePartSettings { partName = "Door_R", mass = 32f, loosenSpeed = 6f, detachSpeed = 13f, hingeAxis = Vector3.up, minAngle = -68f, maxAngle = -3f },
        new DetachablePartSettings { partName = "Headlight_L", mass = 2.5f, detachSpeed = 15f },
        new DetachablePartSettings { partName = "Headlight_R", mass = 2.5f, detachSpeed = 15f },
        new DetachablePartSettings { partName = "Taillight_L", mass = 1.5f, detachSpeed = 15f },
        new DetachablePartSettings { partName = "Taillight_R", mass = 1.5f, detachSpeed = 15f }
    };

    private static GlassSettings[] DefaultGlass() => new[]
    {
        // Pare-brise feuilleté : il s'étoile et blanchit, et ne cède qu'à un choc extrême. Les autres vitres sont en verre trempé :
        // mini-fissures partout, puis petits grains.
        new GlassSettings { glassName = "Glass_Windshield", kind = GlassKind.Laminated, crackSpeed = 3.5f, breakSpeed = 26f, shardGroup = "Shards_Windshield" },
        new GlassSettings { glassName = "Glass_Rear", kind = GlassKind.Tempered, crackSpeed = 4.5f, breakSpeed = 6.5f },
        new GlassSettings { glassName = "Glass_Door_L", kind = GlassKind.Tempered, crackSpeed = 4.5f, breakSpeed = 6.5f },
        new GlassSettings { glassName = "Glass_Door_R", kind = GlassKind.Tempered, crackSpeed = 4.5f, breakSpeed = 6.5f },
        new GlassSettings { glassName = "Glass_Quarter_L", kind = GlassKind.Tempered, crackSpeed = 5f, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Quarter_R", kind = GlassKind.Tempered, crackSpeed = 5f, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Headlight_L", kind = GlassKind.Lens, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Headlight_R", kind = GlassKind.Lens, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Taillight_L", kind = GlassKind.Lens, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Taillight_R", kind = GlassKind.Lens, breakSpeed = 7f },
        new GlassSettings { glassName = "Glass_Fog_L", kind = GlassKind.Lens, breakSpeed = 6f },
        new GlassSettings { glassName = "Glass_Fog_R", kind = GlassKind.Lens, breakSpeed = 6f },
    };

    // Read/Write : sans lui, le code ne peut pas lire les sommets du modèle
    private static void MakeReadable(string path)
    {
        if (AssetImporter.GetAtPath(path) is ModelImporter importer && !importer.isReadable)
        {
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    // Pas de "??" : dans l'éditeur, GetComponent renvoie un faux null que "??" ne détecte pas
    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        var c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static void Invoke(CarController car, string method)
    {
        typeof(CarController).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(car, null);
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (var t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
}
