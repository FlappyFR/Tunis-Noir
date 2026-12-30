# un seul Blender à la fois : attend la matière métal, refait les familles touchées, contrôle, puis photos officielles
T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad; O=/c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender/Outils
SORTIES="$1 $2"
for i in $(seq 1 90); do grep -q "^metal_peint .* s" "$1" && ! tasklist //FI "IMAGENAME eq blender.exe" | grep -qi blender.exe && break; sleep 10; done
tail -n 2 "$1"
bash $T/fam.sh GARAGE FENCE DET TERR RAIL STREET WIN SHUT ROOF AWN DOOR SHOP BALC
cd $O; "/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe" -X utf8 tissus_composer.py
echo RECONSTRUIT; grep "^ROOF_Parapet\|^FACADE" $T/faites.txt > $T/f0; cp $T/f0 $T/faites.txt
bash $T/lot3.sh 14000
