# lot4.sh FAM:NOM ... : refait chaque pièce seule, puis ses 5 photos pour le juge (VUES=fil,sans,propre3 : les 3 preuves, une fois validée) en un seul lancement. Un seul Blender à la fois ; reprend d'après f4.txt.
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; W=$(cygpath -m $T)/ess; mkdir -p $T/ess; touch $T/f4.txt
until mkdir $T/verrou 2>/dev/null; do sleep 2; done; trap "rmdir $T/verrou" EXIT      # verrou : un second lancement attend que le premier ait fini
cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"
for x in "$@"; do f=${x%%:*}; n=${x#*:}; grep -qx "$n" $T/f4.txt && continue
 "$B" -b --factory-startup -P Outils/refaire.py -- $f "--noms=^$n\$" --sortie=$W/$n.blend > $T/ess/$n.log 2>&1
 grep -q "^PIECE $n" $T/ess/$n.log || { echo "RATE construction $n"; grep "Error\|Traceback" $T/ess/$n.log; continue; }
 TN_GPU=1 "$B" -b --factory-startup -P Outils/photographier.py -- $W/$n.blend $n --vues=${VUES:-50cm,3m,15m,gris,propre50} --px=${PX:-800} --ech=${ECH:-24} > $T/ph_$n.txt 2>&1
 if grep -q "^PHOTO" $T/ph_$n.txt; then echo $n >> $T/f4.txt; echo "PRET $(grep "^PIECE $n" $T/ess/$n.log)"; else echo "RATE photos $n"; grep "Error" $T/ph_$n.txt; fi
done; echo FINI
