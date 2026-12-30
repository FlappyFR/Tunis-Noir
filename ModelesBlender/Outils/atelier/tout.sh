# tout.sh : toute la bibliothèque, une famille à la fois, UN seul Blender ; reprend d'après familles.txt ; attend 3,5 Go libres
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; B="C:/Program Files/Blender Foundation/Blender 5.3/blender.exe"; P="/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
until mkdir $T/verrou 2>/dev/null; do sleep 2; done; trap "rmdir $T/verrou" EXIT
cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; touch $T/familles.txt
libre() { powershell.exe -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'; }
for f in ${@:-AWN RUIN SITE LIFE LAND GARAGE PORT TERR FENCE SIGN RAIL BALC SHUT DET STREET PLANT ROOF FACADE DOOR WIN SHOP}; do
  grep -qx $f $T/familles.txt && continue
  ok=; for i in $(seq 60); do m=$(libre); [ "$m" -ge 3500 ] && ok=1 && break; sleep 15; done; [ $ok ] || { echo "$f pas lancée : $m Mo libres"; exit 1; }
  l=$("$P" -I -X utf8 Outils/tout_refaire.py "$B" $f --n=1); echo "$(date +%H:%M) $l"
  echo "$l" | grep -q "ECHEC\|Error\|MANQUE" || echo $f >> $T/familles.txt
done; echo TOUT FINI
