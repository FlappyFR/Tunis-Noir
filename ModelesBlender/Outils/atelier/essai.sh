# essai.sh sortie.jpg pxm FAM:expr FAM:expr … : construit les pièces dans un dossier d'essai et les photographie, sans toucher aux familles
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; W=$(cygpath -m $T); B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"; P="/c/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe"
cd /c/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender; o=$1; x=$2; shift 2; rm -rf $T/pt; mkdir -p $T/pt
until mkdir $T/verrou 2>/dev/null; do sleep 1; done; trap "rmdir $T/verrou" EXIT
for a in "$@"; do f=${a%%:*}; e=${a#*:}
 "$B" -b --factory-startup -P Outils/refaire.py -- $f "--noms=^${f}_($e)" --sortie=$W/pt/$f.blend > $T/pt/$f.txt 2>&1; grep "^PIECE\|^\w*Error" $T/pt/$f.txt | cut -c1-140
 TN_GPU=1 "$B" -b --factory-startup -P Outils/planche.py -- $W/pt/$f.blend --sortie=$W/pt --ech=14 --pxm=$x --tex=1024 2>&1 | grep "Traceback\|^\w*Error"; done
"$P" -I - $W $o <<'Q'
import sys,glob,OpenImageIO as o
W=sys.argv[1]; I=[o.ImageBuf(x) for x in sorted(glob.glob(W+"/pt/*.jpg"))]; I=[o.ImageBufAlgo.resize(b,roi=o.ROI(0,1400,0,int(1400*b.spec().height/b.spec().width))) if b.spec().width>1400 else b for b in I]
R=o.ImageBuf(o.ImageSpec(1400,sum(b.spec().height+6 for b in I),3,"uint8")); y=0
for b in I: o.ImageBufAlgo.paste(R,0,y,0,0,b); y+=b.spec().height+6
R.write(W+"/"+sys.argv[2]); print("hauteur",y)
Q
