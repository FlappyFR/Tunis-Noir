# planches.sh : les planches de toutes les familles, UN seul Blender, une rangée par processus ; reprend où ça s'est arrêté
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; P="/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
R=/c/Users/alike/Documents/GitHub/Tunis-Noir; W=$(cygpath -m $R/ModelesBlender)/Pieces; S=$(cygpath -m $R/docs/Planches_Realistes); cd $R/ModelesBlender
libre() { powershell.exe -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'; }
until mkdir $T/verrou 2>/dev/null; do sleep 2; done; trap "rmdir $T/verrou" EXIT
for f in ${@:-AWN RUIN SITE LIFE LAND GARAGE PORT TERR FENCE SIGN RAIL BALC SHUT DET STREET PLANT ROOF DOOR WIN SHOP FACADE}; do
  case $f in ITEM) x=330 k=1024;; DET|LIFE) x=260 k=1024;; SHOP|RAIL|SIGN) x=200 k=1024;; *) x=150 k=1024;; esac; t0=$(date +%s)
  while :; do for i in $(seq 120); do [ "$(libre)" -ge 3500 ] && break; sleep 15; done; [ "$(libre)" -ge 3300 ] || { echo "$f Error : pas lancée, mémoire trop juste"; exit 1; }
    kk=$k; [ "$(libre)" -lt 3900 ] && kk=1024      # mémoire juste : textures réduites
    TN_GPU=1 "$B" -b --factory-startup -P Outils/planche.py -- $W/$f.blend --sortie=$S --ech=20 --pxm=$x --tex=$kk --suite=1 $PLUS > $T/pl.txt 2>&1
    grep -q "^PLANCHE " $T/pl.txt || { grep "Error" $T/pl.txt; break; }; done
  echo "$(date +%H:%M) $f $(( $(date +%s)-t0 )) s $(grep '^PLANCHES' $T/pl.txt)"; "$P" -X utf8 Outils/planche_toutes.py > /dev/null
done; "$P" -X utf8 Outils/planche_toutes.py; echo TOUT FINI
