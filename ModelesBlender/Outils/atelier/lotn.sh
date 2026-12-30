# lotn.sh dossier NOM REF : prépare un dossier à noter (REF = - : pas de photo de référence)
T=/c/Users/alike/AppData/Local/Temp/claude/s/518255803894/scratchpad; P=/c/Users/alike/Documents/GitHub/Tunis-Noir/docs/Preuves
mkdir -p $T/noter/$1; cp $P/$2/{2_50cm,3_3m,4_15m,5_gris,11_propre_50cm}.jpg $T/noter/$1/; [ "$3" = - ] || cp $T/noter/ref_$3.jpg $T/noter/$1/photo.jpg; ls $T/noter/$1 | wc -l
