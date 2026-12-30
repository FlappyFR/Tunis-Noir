import sys
def patch(p, L):
    b=open(p,encoding="utf-8",newline="").read(); crlf="\r\n" in b; s=b.replace("\r\n","\n")
    for a,c in L:
        assert s.count(a)==1,(p,s.count(a),a); s=s.replace(a,c)
    open(p,"w",encoding="utf-8",newline="").write(s.replace("\n","\r\n") if crlf else s)
# ÉTAPE 5 : usure coupée en deux, dégradation et saleté. À lancer seulement quand aucune pièce n'est en cours.
patch("groupes.py",[
('def _intensite():\n    g, a, z = _groupe("Intensite", [], [(k, "Float") for k in ("Force", "Douce", "Base", "Plus", "Seuil")])\n    n = N(g)\n    t = n._n("ShaderNodeAttribute")\n    t.attribute_type, t.attribute_name = "OBJECT", "usure"\n',
'''REGLAGES = {"degradation": "Peinture écaillée, rouille, coulures. 0 : propre. 0,4 : normal. 1 : abandonné", "salete": "Poussière, crasse, eau. 0 : propre. 0,4 : normal. 1 : abandonné"}


def regler(o, k=None, salete=None):
    """Pose les deux réglages d'un objet (0 à 1). Un seul nombre : le même pour les deux."""
    k = NORMALE if k is None else float(k)
    o["degradation"], o["salete"] = k, k if salete is None else float(salete)


def _intensite():
    """Dégradation : Force, Douce, Base, Plus, Seuil. Saleté : Sale (0 ; 1 à 0,4 ; 2,2 à 1), Sale douce (0 ; 1 ; 1,6)."""
    g, a, z = _groupe("Intensite", [], [(k, "Float") for k in ("Force", "Douce", "Base", "Plus", "Seuil", "Sale", "Sale douce")])
    n = N(g)
    t = n._n("ShaderNodeAttribute")
    t.attribute_type, t.attribute_name = "OBJECT", "salete"
    s = n.math("ADD", t.outputs["Fac"], 0.0, borne=True)
    b, q = n.math("MULTIPLY", s, 1 / NORMALE, borne=True), n.math("DIVIDE", n.math("SUBTRACT", s, NORMALE), 1 - NORMALE, borne=True)
    n._l(n.math("MULTIPLY_ADD", q, 1.2, b), z.inputs["Sale"])
    n._l(n.math("MULTIPLY_ADD", q, 0.6, b), z.inputs["Sale douce"])
    t = n._n("ShaderNodeAttribute")
    t.attribute_type, t.attribute_name = "OBJECT", "degradation"
'''),
# murs : la force de la pièce était écrasée par la variable de boucle, la saleté du mur ne suivait pas le réglage
('    force = n.math("MULTIPLY", i["Force"], I["Force"])\n','    force = n.math("MULTIPLY", i["Force"], I["Force"])\n    sale = n.math("MULTIPLY", i["Force"], I["Sale"])\n'),
('    for canal, teinte, force, dr, lo in (','    for canal, teinte, part, dr, lo in ('),
('        m = n.math("MULTIPLY", sep.outputs[canal], force)\n','        m = n.math("MULTIPLY", sep.outputs[canal], n.math("MULTIPLY", sale, part))\n'),
('n.math("MULTIPLY", n.pas(m, 0.03, 0.35), force))','n.math("MULTIPLY", n.pas(m, 0.03, 0.35), part))'),
('n.math("MULTIPLY", i["Poussiere"], I["Douce"])','n.math("MULTIPLY", i["Poussiere"], I["Sale douce"])'),
('n.math("MULTIPLY", i["Crasse"], I["Force"])','n.math("MULTIPLY", i["Crasse"], I["Sale"])'),
('n.math("MULTIPLY", i["Humide"], I["Force"])','n.math("MULTIPLY", i["Humide"], I["Sale"])'),
('n.math("MULTIPLY", i["Poussiere"], I["Force"])','n.math("MULTIPLY", i["Poussiere"], I["Sale"])'),
('    o["usure"] = NORMALE\n','    regler(o)\n')])
import re
s=open("matieres_pieces.py",encoding="utf-8").read()
def rep(a,b,n=1):
    global s
    assert s.count(a)==n,(a,s.count(a)); s=s.replace(a,b)
rep('n.math("MULTIPLY", I["Douce"], 0.42)','n.math("MULTIPLY", I["Sale douce"], 0.42)')
rep('n.mixf(tendu, 0.03, 0.13)), I["Douce"])','n.mixf(tendu, 0.03, 0.13)), I["Sale douce"])')
rep('n.mixf(tendu, 0.12, 0.34)), I["Douce"])','n.mixf(tendu, 0.12, 0.34)), I["Sale douce"])')
rep('trace = n.math("MULTIPLY", I["Douce"], eau_, borne=True)','trace = n.math("MULTIPLY", I["Sale douce"], eau_, borne=True)')
rep('grp(n, groupes.intensite()).outputs["Douce"], borne=True)      # crasse et pluie','grp(n, groupes.intensite()).outputs["Sale douce"], borne=True)      # crasse et pluie')
rep('n.math("MULTIPLY", I["Douce"], 0.55)','n.math("MULTIPLY", I["Sale douce"], 0.55)'); rep('n.math("MULTIPLY", I["Douce"], 0.35)','n.math("MULTIPLY", I["Sale douce"], 0.35)')
rep('n.math("MULTIPLY", I["Force"], 0.22)','n.math("MULTIPLY", I["Sale"], 0.22)'); rep('n.math("MULTIPLY", I["Force"], 0.15)','n.math("MULTIPLY", I["Sale"], 0.15)')
rep('aur, I["Douce"], borne=True)','aur, I["Sale douce"], borne=True)'); rep('grp(n, groupes.intensite()).outputs["Douce"], n.mixf(bruit','grp(n, groupes.intensite()).outputs["Sale douce"], n.mixf(bruit')
open("matieres_pieces.py","w",encoding="utf-8",newline="\n").write(s)
patch("panneau.py",[('ob["usure"] = groupes.NORMALE','groupes.regler(ob)')])
patch("photographier.py",[('def regler(objs, k):\n    """Usure de la pièce entière, de 0 à 1 (le mur d\'essai garde la sienne)."""','def regler(objs, k, salete=None):\n    """Dégradation et saleté de la pièce entière, de 0 à 1 (le mur d\'essai garde les siennes)."""'),
('            if "usure" in q:\n                q["usure"] = float(k)\n','            if "degradation" in q:\n                groupes.regler(q, k, salete)\n'),
('    o["usure"] = groupes.NORMALE\n','    groupes.regler(o)\n'),
('''            for k in (0.0, 0.4, 1.0):
                regler(objs, k)
                for c in ("3m", "50cm"):
                    P.append(ch[:-4] + f"_{c}_{k}.jpg")
                    temps[f"usure {k} {c}"] = rendre(sc, cams[c], P[-1])
            regler(objs, groupes.NORMALE)
            assembler(P, 3, ch)''','''            for k, s in ((0.0, 0.0), (0.4, 0.4), (1.0, 1.0), (1.0, 0.0), (0.0, 1.0)):      # propre, normal, abandonné ; puis dégradé sans saleté, sale sans dégradation
                regler(objs, k, s)
                for c in ("3m", "50cm"):
                    P.append(ch[:-4] + f"_{c}_{k}_{s}.jpg")
                    temps[f"usure {k} {s} {c}"] = rendre(sc, cams[c], P[-1])
            regler(objs, groupes.NORMALE)
            assembler(P, 5, ch)''')])
patch("controle_modele.py",[('        k = x.get("usure")\n        if k is None or not 0 <= k <= 1:\n            R.append(f"réglage d\'usure absent : {x.name}")\n        elif x is not o and not (x.animation_data and x.animation_data.drivers):',
'        k = [x.get(q) for q in ("degradation", "salete")]\n        if any(q is None or not 0 <= q <= 1 for q in k):\n            R.append(f"réglage de dégradation ou de saleté absent : {x.name}")\n        elif x is not o and not (x.animation_data and len(x.animation_data.drivers) >= 2):')])
patch("refaire.py",[('        o["usure"] = groupes.NORMALE\n        o.id_properties_ui("usure").update(min=0.0, max=1.0, soft_min=0.0, soft_max=1.0, default=groupes.NORMALE, description="0 : propre. 0,4 : normal. 1 : abandonne")\n',
'        groupes.regler(o)\n        for k, d in groupes.REGLAGES.items():\n            o.id_properties_ui(k).update(min=0.0, max=1.0, soft_min=0.0, soft_max=1.0, default=groupes.NORMALE, description=d)\n'),
('''            d = o.driver_add('["usure"]').driver
            d.type = "SUM"
            v = d.variables.new()
            v.type = "SINGLE_PROP"
            v.targets[0].id, v.targets[0].data_path = r, '["usure"]'
''','''            for k in groupes.REGLAGES:
                d = o.driver_add(f'["{k}"]').driver
                d.type = "SUM"
                v = d.variables.new()
                v.type = "SINGLE_PROP"
                v.targets[0].id, v.targets[0].data_path = r, f'["{k}"]'
''')])
print("étape 5 écrite")
