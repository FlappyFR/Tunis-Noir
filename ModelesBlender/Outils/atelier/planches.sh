# planches.sh : les planches de toutes les familles, UN seul Blender, une rangée par processus ; reprend où ça s'est arrêté
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; P="/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
R=/c/Users/alike/Documents/GitHub/Tunis-Noir; W=$(cygpath -m $R/ModelesBlender)/Pieces; S=$(cygpath -m $R/docs/Planches_Realistes); cd $R/ModelesBlender
libre() { powershell.exe -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'; }
until mkdir $T/verrou 2>/dev/null; do sleep 2; done; trap "rmdir $T/verrou" EXIT
for f in ${@:-AWN RUIN SITE LIFE LAND GARAGE PORT TERR FENCE SIGN RAIL BALC SHUT DET STREET PLANT ROOF DOOR WIN SHOP FACADE}; do
  case $f in DET|LIFE) x=260;; SHOP|RAIL|SIGN) x=200;; *) x=150;; esac; t0=$(date +%s)
  while :; do for i in $(seq 60); do [ "$(libre)" -ge 3000 ] && break; sleep 15; done
    TN_GPU=1 "$B" -b --factory-startup -P Outils/planche.py -- $W/$f.blend --sortie=$S --ech=20 --pxm=$x --suite=1 > $T/pl.txt 2>&1
    grep -q "^PLANCHE " $T/pl.txt || { grep "Error" $T/pl.txt; break; }; done
  echo "$(date +%H:%M) $f $(( $(date +%s)-t0 )) s $(grep '^PLANCHES' $T/pl.txt)"; "$P" -X utf8 Outils/planche_toutes.py > /dev/null
done; "$P" -X utf8 Outils/planche_toutes.py; echo TOUT FINI
