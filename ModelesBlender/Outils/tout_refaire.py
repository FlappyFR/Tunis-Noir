"""Refait toutes les familles, trois Blender à la fois (les plus longues d'abord).

    python -I tout_refaire.py <blender.exe> [CODE ...] [--n=3]
Journal de chaque famille : Pieces/<CODE>.log.txt
"""
import concurrent.futures as cf
import os
import re
import subprocess
import sys
import time

ICI = os.path.dirname(os.path.abspath(__file__))
P = os.path.join(os.path.dirname(ICI), "Pieces")
ORDRE = "WIN DOOR SHUT FACADE BALC RAIL ROOF STREET PLANT SHOP SIGN DET FENCE TERR PORT GARAGE LAND LIFE SITE AWN RUIN".split()


def une(code, exe):
    t = time.time()
    j = os.path.join(P, code + ".log.txt")
    with open(j, "w", encoding="utf-8", errors="replace") as f:
        subprocess.run([exe, "-b", "--factory-startup", "-P", os.path.join(ICI, "refaire.py"), "--", code], stdout=f, stderr=subprocess.STDOUT)
    s = open(j, encoding="utf-8", errors="replace").read()
    fin = re.findall(r"^FAMILLE .*$", s, re.M)
    man = re.findall(r"^MANQUE .*$", s, re.M)
    err = re.findall(r"^\w*Error.*$", s, re.M)
    gros = re.findall(r"^PIECE (\S+) .*DEPASSE", s, re.M)
    print(code, round(time.time() - t), "s", *(fin or ["ECHEC"]), *(man or []), *err[:2], "au-dessus du budget :", len(gros), gros[:12], flush=True)


if __name__ == "__main__":
    a = sys.argv[1:]
    n = int(next((x[4:] for x in a if x.startswith("--n=")), 3))
    exe, codes = a[0], [x for x in a[1:] if not x.startswith("--")] or ORDRE
    os.makedirs(P, exist_ok=True)
    with cf.ThreadPoolExecutor(n) as ex:
        list(ex.map(lambda c: une(c, exe), codes))
