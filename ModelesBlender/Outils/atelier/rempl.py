"""Remplacements sûrs : rempl.py fichier < blocs  (@@@ ancien === nouveau) ; tout ou rien. @@@F nom : remplace la fonction entière."""
import sys,re
p=sys.argv[1]; s=open(p,encoding="utf-8").read()
B=re.split(r"^@@@",sys.stdin.buffer.read().decode("utf-8").replace("\r\n","\n"),flags=re.M)[1:]
for b in B:
    tete,reste=b.split("\n",1)
    if tete.startswith("F "):
        nom=tete[2:].strip(); neuf=reste.rstrip("\n")
        m=re.search(r"^( *)def "+re.escape(nom)+r"\(",s,flags=re.M); assert m,nom
        ind=len(m.group(1)); i=m.start(); j=s.index("\n",i)+1
        while j<len(s):
            k=s.find("\n",j); k=len(s) if k<0 else k+1
            l=s[j:k]
            if l.strip() and (len(l)-len(l.lstrip(" ")))<=ind and not l.lstrip().startswith(")"): break
            j=k
        fin=s[i:j]; vide=len(fin)-len(fin.rstrip("\n"))
        s=s[:i]+neuf+"\n"*vide+s[j:]
    else:
        a,n=reste.split("\n===\n",1); n=n.rstrip("\n"); a=a.rstrip("\n")
        assert s.count(a)==1,(s.count(a),a[:90]); s=s.replace(a,n)
open(p,"w",encoding="utf-8").write(s); print("ok",p,len(B))
