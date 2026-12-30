T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad
for x in "$@"; do m=$(powershell.exe -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1024)" | tr -d '\r'); [ "$m" -gt 3500 ] || { echo "PAS ASSEZ DE MEMOIRE $m, arrêt avant $x"; exit 1; }
sed -i "/^${x#*:}$/d" $T/f4.txt; VUES=50cm,3m bash $T/lot5.sh $x | grep -v FINI | cut -c1-200; done
