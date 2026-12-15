"""
Vérifie que les scripts du jeu compilent, sans passer par l'éditeur Unity
(utile quand l'éditeur est ouvert ou pas encore rafraîchi).

Utilise le compilateur C# (Roslyn) livré avec Unity et les références du fichier
Assembly-CSharp.csproj généré par Unity. Aucun fichier n'est écrit dans le projet.

    python -I Tools/compile_check.py
"""
import glob
import os
import re
import subprocess
import sys
import tempfile

UNITY_DATA = "C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Data"
DOTNET = UNITY_DATA + "/NetCoreRuntime/dotnet.exe"
CSC = UNITY_DATA + "/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll"

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def main():
    csproj = os.path.join(ROOT, "Assembly-CSharp.csproj")
    if not os.path.exists(csproj):
        print("Ouvre le projet une fois dans Unity pour générer Assembly-CSharp.csproj")
        return 2
    text = open(csproj, encoding="utf-8").read()
    refs = re.findall(r"<HintPath>([^<]+)</HintPath>", text)
    defines = re.search(r"<DefineConstants>([^<]*)", text).group(1)

    sources = []
    for path in glob.glob(os.path.join(ROOT, "Assets", "**", "*.cs"), recursive=True):
        path = path.replace("\\", "/")
        if "/Editor/" in path:
            continue
        sources.append(path)

    tmp = tempfile.mkdtemp(prefix="compile_check_")
    rsp = os.path.join(tmp, "csc.rsp")
    with open(rsp, "w", encoding="utf-8") as out:
        out.write("-nologo\n-target:library\n-nostdlib+\n-langversion:9.0\n")
        out.write("-nowarn:0169,0414,0649\n")
        out.write('-out:"%s"\n' % os.path.join(tmp, "check.dll"))
        out.write("-define:%s\n" % defines)
        for ref in refs:
            out.write('-r:"%s"\n' % ref)
        for src in sources:
            out.write('"%s"\n' % src)

    result = subprocess.run([DOTNET, CSC, "@" + rsp], capture_output=True, text=True, errors="replace")
    output = (result.stdout + result.stderr).strip()
    if output:
        print(output)
    print("compile_check: %d fichiers, code %d" % (len(sources), result.returncode))
    return result.returncode


if __name__ == "__main__":
    sys.exit(main())
