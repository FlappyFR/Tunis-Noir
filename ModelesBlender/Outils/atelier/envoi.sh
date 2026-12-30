# Découpe le commit local non publié en tranches d'environ 1 Mo, même contenu final ; ne touche ni aux fichiers ni à l'index.
set -e; cd /c/Users/alike/Documents/GitHub/Tunis-Noir
B=gameplay-personnage-pietons-armes; BASE=$(git rev-parse origin/$B); FIN=$(git rev-parse HEAD)
[ "$(git rev-parse HEAD^)" = "$BASE" ] && [ "$(git rev-parse --abbrev-ref HEAD)" = "$B" ] || { echo "état inattendu, rien fait"; exit 1; }
export GIT_INDEX_FILE=$1/index_envoi; rm -f "$GIT_INDEX_FILE"; git read-tree $BASE
git log -1 --format=%B $FIN > $1/msg_fin.txt
P=$BASE; n=0; t=0; : > $1/tranche.txt; : > $1/tranches.txt
commit() { git update-index --index-info < $1/tranche.txt; n=$((n+1)); { echo "Preuves en images, envoi partiel $n"; echo; echo "Co-Authored-By: Claude Opus 5.6 <noreply@anthropic.com>"; } > $1/msg.txt; P=$(git commit-tree $(git write-tree) -p $P -F $1/msg.txt); echo $P >> $1/tranches.txt; : > $1/tranche.txt; t=0; }
while IFS=$'\t' read -r meta f; do
  set -- "$1" $meta; m=$3; h=$5
  [ "$m" = 000000 ] && continue
  s=$(git cat-file -s $h); printf '%s %s\t%s\n' $m $h "$f" >> $1/tranche.txt; t=$((t+s))
  [ $t -gt 1000000 ] && commit "$1"
done < <(git -c core.quotepath=off diff-tree -r --no-renames $BASE $FIN -- docs/Preuves)
P=$(git commit-tree $FIN^{tree} -p $P -F $1/msg_fin.txt); echo $P >> $1/tranches.txt
git diff --quiet $FIN $P || { echo "contenu différent, rien fait"; exit 1; }
unset GIT_INDEX_FILE
git update-ref -m "commit non publié découpé" refs/heads/$B $P $FIN
for c in $(cat $1/tranches.txt); do ok=; for i in 1 2 3; do git push -q origin $c:refs/heads/$B && ok=1 && break; sleep 10; done; [ $ok ] && echo "reçu $c" || { echo "échec à $c"; break; }; done
echo "local $(git rev-parse HEAD) / GitHub $(git ls-remote origin $B)"; git status -sb | head -1
