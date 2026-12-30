import bpy,bmesh,math,sys
f,nom=sys.argv[-1].split(":")
bpy.ops.wm.open_mainfile(filepath=f"C:/Users/alike/Documents/GitHub/Tunis-Noir/ModelesBlender/Pieces/{f}.blend")
for o in bpy.data.objects:
    if o.type!="MESH" or not (o.name.startswith(nom)) or "LOD1" in o.name or "LOD2" in o.name: continue
    bm=bmesh.new(); bm.from_mesh(o.data)
    n0=sum(len(x.verts)-2 for x in bm.faces); av=[(x.calc_center_median().copy(),x.normal.copy(),x.calc_area()) for x in bm.faces]
    vivantes=set()
    bmesh.ops.dissolve_limit(bm,angle_limit=math.radians(0.3),use_dissolve_boundaries=False,verts=bm.verts[:],edges=bm.edges[:],delimit={"MATERIAL","UV"})
    n1=sum(len(x.verts)-2 for x in bm.faces)
    print("FUS",o.name,n0,n1)
    if n0-n1>8:
        ap={tuple(round(c,4) for c in x.calc_center_median()) for x in bm.faces}
        for c,n,a in av:
            if tuple(round(q,4) for q in c) not in ap: print("   ",[round(q,3) for q in c],[round(q,1) for q in n],round(a,5))
