# lotn.sh dossier NOM REF : prépare un dossier à noter
T=/c/Users/alike/AppData/Local/Temp/claude/s/432029106130/scratchpad; P=/c/Users/alike/Documents/GitHub/Tunis-Noir/docs/Preuves
mkdir -p $T/noter/$1; cp $P/$2/{2_50cm,3_3m,4_15m,5_gris,6_fil_de_fer,7_sans_relief,11_propre_50cm,11_propre_3m}.jpg $T/noter/$1/; cp $T/noter/ref_$3.jpg $T/noter/$1/photo.jpg; ls $T/noter/$1 | wc -l
