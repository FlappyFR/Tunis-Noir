# planches_tout.sh secondes FAM... : planches finales à 0 / 0,4 / 1, reprend tout seul
T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; R=C:/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; S=$(date +%s); L=$1; shift
for f in "$@"; do while true; do
 [ $(( $(date +%s)-S )) -gt $L ] && { echo pause $f; exit; }
 [ -f $T/avant.sh ] && { mv $T/avant.sh $T/avant_run.sh; bash $T/avant_run.sh $T; }
 if [ -f $T/doux ]; then G=0; D=1; else G=1; D=0; fi
 TN_GPU=$G TN_DOUX=$D "$B" -b --factory-startup -P $R/Outils/planche.py -- $R/Pieces/$f.blend --pxm=${PXM:-100} --larg=1800 --ech=16 --usure=0,0.4,1 --suite=1 > $T/plf_$f.txt 2>&1
 grep "Error" $T/plf_$f.txt && break; grep -q "^PLANCHE " $T/plf_$f.txt || { echo "$f fini"; break; }
done; done; echo FINI
