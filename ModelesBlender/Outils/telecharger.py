"""Télécharge des matières scannées (Poly Haven, ambientCG ; toutes CC0), une par dossier.

    python -I telecharger.py <dossier Sources> ph:brick_wall_006 ac:Tiles131 hdri:palermo_sidewalk modele:exterior_aircon_unit [--res 4k]

Cartes gardées : couleur, normale (OpenGL), hauteur 16 bits, rugosité, occlusion, métal. Écrit source.json (lien, licence, taille réelle).
"""
import json, os, sys, urllib.request, zipfile
from concurrent.futures import ThreadPoolExecutor
UA = {"User-Agent": "asset-lookup-script/1.0"}
dst, *ids = [a for a in sys.argv[1:] if not a.startswith("--")]
RES = next((a.split("=")[1] for a in sys.argv if a.startswith("--res=")), "4k")


def lire(u):
    return urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=120).read()


def ecrire(p, u, taille=None):
    if os.path.exists(p) and (not taille or os.path.getsize(p) == taille):
        return
    os.makedirs(os.path.dirname(p), exist_ok=True)
    b = lire(u)
    if taille and len(b) != taille:
        raise IOError(f"taille inattendue {len(b)} au lieu de {taille} : {u}")
    with open(p + ".part", "wb") as f:
        f.write(b)
    os.replace(p + ".part", p)


def un(i):
    k, n = i.split(":")
    d = os.path.join(dst, n)
    fini = os.path.join(d, "source.json")
    if os.path.exists(fini):
        return f"{n} déjà là"
    if k == "ph":
        F = json.loads(lire(f"https://api.polyhaven.com/files/{n}"))
        I = json.loads(lire(f"https://api.polyhaven.com/info/{n}"))
        for role, carte, ext in (("couleur", "Diffuse", "jpg"), ("normale", "nor_gl", "exr"), ("hauteur", "Displacement", "png"), ("rugosite", "Rough", "jpg"),
                                 ("occlusion", "AO", "jpg"), ("metal", "Metal", "jpg"), ("opacite", "Mask", "png")):
            if carte in F:
                r = RES if RES in F[carte] else sorted(F[carte], key=lambda s: int(s[:-1]))[-1]
                e = F[carte][r].get(ext) or list(F[carte][r].values())[0]
                ecrire(os.path.join(d, role + "." + e["url"].rsplit(".", 1)[1]), e["url"], e["size"])
        s = dict(site="Poly Haven", id=n, lien=f"https://polyhaven.com/a/{n}", licence="CC0", type="scan", taille_m=[x / 1000 for x in I.get("dimensions", [])], auteurs=list(I.get("authors", {})))
    elif k == "hdri":
        F = json.loads(lire(f"https://api.polyhaven.com/files/{n}"))["hdri"][RES]["hdr"]
        ecrire(os.path.join(d, n + ".hdr"), F["url"], F["size"])
        s = dict(site="Poly Haven", id=n, lien=f"https://polyhaven.com/a/{n}", licence="CC0", type="hdri")
    elif k == "modele":
        F = json.loads(lire(f"https://api.polyhaven.com/files/{n}"))
        e = F["blend"][RES if RES in F["blend"] else list(F["blend"])[0]]["blend"]
        ecrire(os.path.join(d, n + ".blend"), e["url"], e["size"])
        for p, f in e.get("include", {}).items():
            q = os.path.normpath(os.path.join(d, p))
            if not q.startswith(os.path.normpath(d) + os.sep):
                raise IOError("chemin refusé " + p)
            ecrire(q, f["url"], f["size"])
        I = json.loads(lire(f"https://api.polyhaven.com/info/{n}"))
        s = dict(site="Poly Haven", id=n, lien=f"https://polyhaven.com/a/{n}", licence="CC0", type="modele", triangles=I.get("polycount"), auteurs=list(I.get("authors", {})))
    else:
        z = os.path.join(d, "tout.zip")
        ecrire(z, f"https://ambientcg.com/get?file={n}_{RES.upper()}-JPG.zip")
        noms = {"Color": "couleur", "NormalGL": "normale", "Displacement": "hauteur", "Roughness": "rugosite", "AmbientOcclusion": "occlusion", "Metalness": "metal", "Opacity": "opacite"}
        with zipfile.ZipFile(z) as a:
            for m in a.namelist():
                q = os.path.splitext(os.path.basename(m))[0].split("_")[-1]
                if q in noms and m.lower().endswith((".jpg", ".png")):
                    with a.open(m) as f, open(os.path.join(d, noms[q] + os.path.splitext(m)[1].lower()), "wb") as g:
                        g.write(f.read())
        os.remove(z)
        I = json.loads(lire(f"https://ambientcg.com/api/v2/full_json?id={n}&include=dimensionsData,displayData"))["foundAssets"][0]
        s = dict(site="ambientCG", id=n, lien=f"https://ambientcg.com/a/{n}", licence="CC0", type=I.get("creationMethod"), taille_m=[(I.get("dimensionX") or 0) / 100, (I.get("dimensionY") or 0) / 100])
    with open(fini, "w", encoding="utf-8") as f:
        json.dump(s, f, ensure_ascii=False, indent=1)
    return f"{n} {sum(os.path.getsize(os.path.join(r, x)) for r, _, fs in os.walk(d) for x in fs) / 1e6:.0f} Mo {s.get('taille_m', '')} {s['type']}"


def sur(i):
    try:
        return un(i)
    except Exception as e:                                                # noqa: BLE001
        return f"ECHEC {i} {e!r}"


with ThreadPoolExecutor(4) as e:
    for r in e.map(sur, ids):
        print(r, flush=True)
