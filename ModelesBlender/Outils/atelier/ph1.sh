# ph.sh VUES px ech  puis lignes FAM:NOM[:options]  ; un seul rendu à la fois (mémoire)
cd "/c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender"; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad
if [ -f $T/avant.sh ]; then mv $T/avant.sh $T/avant_run.sh; bash $T/avant_run.sh $T; fi
R="C:/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender"; V=$1; PX=$2; E=$3; shift 3
un(){ IFS=: read f n o <<< "$1"; TN_GPU=${GPU:-1} TN_DOUX=${DOUX:-0} "$B" -b --factory-startup -P Outils/photographier.py -- "$R/Pieces/$f.blend" "$n" ${SORTIE:+--sortie=$SORTIE} --vues=$V --px=$PX --ech=$E $o > $T/ph_$n.txt 2>&1; grep -H "Error:\|Traceback" $T/ph_$n.txt; }

S=$(date +%s); for x in "$@"; do un "$x"; done; echo "$(( $(date +%s)-S )) s"
