T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; R=/c/Users/alike/Documents/GitHub/Tunis-Noir; W=$(cygpath -m $T)/ess; i=90
until mkdir $T/verrou 2>/dev/null; do sleep 2; done; trap "rmdir $T/verrou" EXIT; cd $R/ModelesBlender
for n in $(sed 's/.*://' $T/choix2.txt); do i=$((i+1)); D=$R/docs/Preuves/$n
 if [ ! -s $D/11_propre_50cm.jpg ]; then
  for k in 1 2 3 4 5 6; do m=$(powershell.exe -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'); [ "$m" -gt 3500 ] && break; sleep 20; done
  [ "$m" -gt 3500 ] || { echo "ARRET mémoire $m avant $n"; exit 1; }
  TN_GPU=1 "$B" -b --factory-startup -P Outils/photographier.py -- $W/$n.blend $n --vues=15m,gris,propre50 --px=800 --ech=24 > $T/ph_$n.txt 2>&1
 fi
 mkdir -p $T/noter/c$i; cp $D/{2_50cm,3_3m,4_15m,5_gris,11_propre_50cm}.jpg $T/noter/c$i/ && echo "c$i $n $(ls $T/noter/c$i | wc -l) $(date +%H:%M:%S)"
done; echo FINI
