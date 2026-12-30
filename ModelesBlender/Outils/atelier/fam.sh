# fam.sh FAM... : refait et contrôle des familles, une par une
cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad
for f in "$@"; do "$B" -b --factory-startup -P Outils/refaire.py -- $f > Pieces/$f.log.txt 2>&1; grep "DEPASSE\|Traceback\|Error\|MANQUE" Pieces/$f.log.txt | cut -c1-160; "$B" -b --factory-startup -P Outils/controle_modele.py -- $f | grep "CONTROLE\|REFUS" | cut -c1-200; done
