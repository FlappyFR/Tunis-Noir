# Cherche dans une moulure les bords ouverts, les faces retournées et les normales trop écartées de leur face.
import bpy,sys,bmesh,math
from collections import Counter
a=sys.argv[sys.argv.index("--")+1:]
for p in a:
    bpy.ops.wm.open_mainfile(filepath=p)
    for o in bpy.data.objects:
        if o.type!="MESH" or "LOD1" in o.name or "LOD2" in o.name or "Trace" in o.name or "COL" in o.name.upper(): continue
        me=o.data; bm=bmesh.new(); bm.from_mesh(me)
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=1e-5)
        b=[e for e in bm.edges if len(e.link_faces)==1 and e.calc_length()>0.05]
        print("OBJ",o.name,len(me.polygons),"bords ouverts",len(b))
        for e in sorted(b,key=lambda e:-e.calc_length())[:14]:
            print("   bord",[tuple(round(x,4) for x in v.co) for v in e.verts])
        n=0
        for f in me.polygons:
            k=[math.degrees(f.normal.angle(me.corner_normals[i].vector,0)) for i in f.loop_indices]
            if max(k)>60 and f.area>2e-4:
                n+=1
                if n<9: print("   normale",round(max(k)),tuple(round(x,3) for x in f.center),tuple(round(x,2) for x in f.normal),round(f.area,5))
        print("   normales écartées",n); bm.free()
