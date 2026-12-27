using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Vibration et réglages du joueur (docs/FLOU_DE_VITESSE.md, parties 8 et 10).</summary>
public static class EssaisVibration
{
    [Essai("Vibration", 1060)]
    public static async Awaitable Vibration(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -165f);
        var vib = Object.FindAnyObjectByType<VibrationVitesse>();
        var vue = vib.GetComponent<CarCamera>();
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>();
        void Depart() { h.transform.position = new Vector3(-110f, h.transform.position.y, -160f); Physics.SyncTransforms(); }
        // Le plus grand écart, la force moyenne dans la manette, et le nombre d'oscillations par seconde
        async Awaitable<(float angle, float manette, float rythme, float saut)> Mesurer(float kmh)
        {
            Depart(); roule.kmh = kmh; await b.Attendre(0.8f);
            float max = 0f, manette = 0f, saut = 0f, avant = 0f, duree = 0f; int passages = 0; Vector2 derniere = vib.Angle;
            for (; duree < 3f && h.transform.position.z < 100f; duree += Time.deltaTime)
            {
                await b.FinImage();
                max = Mathf.Max(max, vib.Angle.magnitude, vue.Tremble.magnitude); manette = Mathf.Max(manette, vib.Manette.x);
                saut = Mathf.Max(saut, (vib.Angle - derniere).magnitude);
                float s = Vector2.Dot(vib.Angle, derniere) < 0f ? -1f : 1f; if (s < 0f) passages++;
                (derniere, avant) = (vib.Angle, s);
            }
            return (max, manette, passages * 0.5f / duree, saut);
        }
        var a = await Mesurer(55f);
        b.Vrai("sous 60 km/h : rien", a.angle == 0f && a.manette == 0f, $"{a.angle:0.000}°, {a.manette:P0}");
        a = await Mesurer(90f);
        b.Vrai("à 90 km/h : 0,03° et 3 %", a.angle > 0.018f && a.angle <= 0.0305f && Mathf.Abs(a.manette - 0.03f) < 0.003f, $"{a.angle:0.000}°, {a.manette:P1}");
        a = await Mesurer(130f);
        b.Vrai("à 130 km/h : jamais plus de 0,08° ni de 8 %", a.angle > 0.05f && a.angle <= 0.08f && a.manette <= 0.0801f && a.manette > 0.07f, $"{a.angle:0.000}°, {a.manette:P1}");
        b.Vrai("environ 8 vibrations par seconde, sans saut", a.rythme > 6f && a.rythme < 10f && a.saut < 0.08f, $"{a.rythme:0.0} par seconde, {a.saut:0.000}° au plus d'une image à l'autre");
        a = await Mesurer(170f);
        b.Vrai("plus vite encore : toujours 0,08° au plus", a.angle <= 0.08f, $"{a.angle:0.000}°");
        OptionsDuJoueur.Actuelles.vibration = 0; a = await Mesurer(130f);
        b.Vrai("curseur à 0 : tout est coupé", a.angle == 0f && a.manette == 0f && vib.Manette.y == 0f);
        OptionsDuJoueur.Actuelles.vibration = 100;

        // Une bosse de 5 cm sous les roues
        var bosse = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bosse.transform.position = new Vector3(-110f, 0f, -120f); bosse.transform.localScale = new Vector3(4f, 0.1f, 0.5f);
        Depart(); roule.kmh = 40f;
        float fort = 0f, plat = 0f, duree = 0f, plusLongue = 0f;
        for (float t = 0f; t < 6f && h.transform.position.z < -110f; t += Time.deltaTime)
        {
            await b.FinImage();
            float x = vib.Manette.y; bool dessus = h.transform.position.z > -124f;
            if (!dessus && t > 0.6f) plat = Mathf.Max(plat, x); if (dessus) fort = Mathf.Max(fort, x);
            duree = x > 0f ? duree + Time.deltaTime : 0f; plusLongue = Mathf.Max(plusLongue, duree);
        }
        b.Vrai("une bosse : une impulsion courte, 15 % au plus", plat == 0f && fort > 0.05f && fort <= 0.1501f && plusLongue < 0.2f, $"{fort:P0}, {plusLongue:0.00} s ; {plat:P0} sur le plat");
        Object.Destroy(bosse); Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }

    [Essai("ReglagesConduite", 1061)]
    public static async Awaitable Reglages(Banc b)
    {
        var tel = await EssaisEcranTelephone.Sorti(b);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new OptionsDuJoueur()), OptionsDuJoueur.Actuelles);
        tel.Ouvrir("reglages"); await b.Attendre(0.4f);
        async Awaitable<bool> Vers(string texte)
        {
            for (int i = 0; i < 50; i++)
            {
                var z = tel.Ecran.Choisi?.zone;
                if (z != null && z.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == texte)) return true;
                await b.Taper(i < 16 ? Key.UpArrow : Key.DownArrow);
            }
            return false;
        }
        bool la = await Vers("En voiture"); await b.Taper(Key.Enter); await b.Attendre(0.5f);
        b.Vrai("la page « En voiture » s'ouvre", la && await Vers("Flou de vitesse"));
        await EssaisEcranTelephone.Copier(b, tel, "reglages_conduite");
        var o = OptionsDuJoueur.Actuelles;
        b.Vrai("au départ : flou 70 %, coupé en tournant, le reste entier", o.flou == 70 && !o.flouEnTournant && o.vibration == 100 && o.trainees && o.mouvements == 100);
        for (int i = 0; i < 9; i++) await b.Taper(Key.LeftArrow);
        b.Egal("flou : jusqu'à 0", OptionsDuJoueur.Actuelles.flou, 0);
        await Vers("Flou en tournant"); await b.Taper(Key.RightArrow);
        await Vers("Vibration"); for (int i = 0; i < 3; i++) await b.Taper(Key.LeftArrow);
        await Vers("Traînées de lumière"); await b.Taper(Key.LeftArrow);
        await Vers("Moteur"); await b.Taper(Key.LeftArrow);
        o = OptionsDuJoueur.Actuelles;
        b.Vrai("chaque ligne change son réglage", o.flouEnTournant && o.vibration == 70 && !o.trainees && o.moteur == 9 && o.pneus == 10, $"{o.flouEnTournant}, {o.vibration}, {o.trainees}, {o.moteur}");
        await EssaisEcranTelephone.Copier(b, tel, "reglages_conduite_2");
        EtatTelephone.Enregistrer(); EtatTelephone.Charger();
        o = OptionsDuJoueur.Actuelles;
        b.Vrai("tout se retrouve après une sauvegarde", o.flou == 0 && o.flouEnTournant && o.vibration == 70 && !o.trainees && o.moteur == 9);
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new OptionsDuJoueur()), OptionsDuJoueur.Actuelles);
        EtatTelephone.Enregistrer();
    }

    [Essai("ReglagesConduite", 1062)]
    public static async Awaitable FlouAZero(Banc b)
    {
        var h = await EssaisVitesse.AuVolant(b, -160f);
        var flou = FlouVitesse.DuJoueur;
        var roule = h.gameObject.AddComponent<EssaisVitesse.Rouler>(); roule.kmh = 80f;
        await b.Attendre(1f);
        bool avant = flou.Allume && EffetsImage.Allumes && h.GetComponent<VecteursVehicule>().Nette;
        OptionsDuJoueur.Actuelles.flou = 0; await b.Attendre(0.3f); await b.FinImage();
        bool volume = Object.FindObjectsByType<UnityEngine.Rendering.Volume>().Any(v => v.isActiveAndEnabled && v.name == "Flou de vitesse");
        b.Vrai("à 0 % : ni effet, ni passe d'image, ni travail sur la voiture", avant && !flou.Allume && flou.Intensite == 0f && !EffetsImage.Allumes && !volume && !h.GetComponent<VecteursVehicule>().Nette, $"{avant}, {flou.Allume}, {EffetsImage.Allumes}, {volume}");
        OptionsDuJoueur.Actuelles.flou = 70; await b.Attendre(0.3f);
        b.Vrai("remis à 70 % : il revient", flou.Allume && flou.Intensite > 0.1f);
        Object.Destroy(roule); await b.Image();
        EssaisVoiture.Ranger(b, h);
    }
}
