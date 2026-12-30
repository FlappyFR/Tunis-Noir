# tout2.sh : reconstruction complète, contrôle complet, puis toutes les photos officielles
T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad; cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"
"/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -I -X utf8 Outils/tout_refaire.py "$(cygpath -m "$B")" --n=2 2>&1 | tail -30 | cut -c1-170
"$B" -b --factory-startup -P Outils/controle_modele.py -- WIN DOOR SHUT FACADE BALC RAIL ROOF STREET PLANT SHOP SIGN DET FENCE TERR PORT GARAGE LAND LIFE SITE AWN RUIN 2>&1 | grep "CONTROLE\|REFUS\|TOTAL" | cut -c1-200
