# lotp.sh secondes : d'abord les 6 vues que le juge regarde, pour tous les modèles ; les photos d'usure 0 / 0,4 / 1 à la fin. Reprend tout seul.
T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad; D=/c/Users/alike/Documents/GitHub/Tunis-Noir/docs/Preuves; F=$T/faites.txt; touch $F
eval "$(grep '^L=' $T/preuves.sh)"; unset SORTIE; S=$(date +%s)
for tour in juge usure; do for x in $L; do n=${x#*:}
 if [ $tour = juge ]; then VV="50cm,3m,15m gris,fil,sans propre"; else VV=usure; fi
 for v in $VV; do
  grep -q "^$n $v$" $F && continue
  [ $(( $(date +%s)-S )) -gt $1 ] && { echo "pause, $(wc -l < $F) lots faits"; exit; }
  if [ -f $T/doux ]; then export GPU=0 DOUX=1; else export GPU=1 DOUX=0; fi
  if [ $GPU = 1 ]; then p=900; e=40; else p=800; e=28; fi; [ $v = usure ] && p=600 && e=20
  bash $T/ph1.sh $v $p $e $x > $T/lp.txt; grep Error $T/lp.txt; grep -q "^PHOTO" $T/ph_$n.txt && echo "$n $v" >> $F && echo "$n $v $(tail -1 $T/lp.txt)"
 done
done; done; echo FINI
