import sys,numpy as np,OpenImageIO as o
# rogne.py sortie x y l h zoom image
s,x,y,l,h,z,p=sys.argv[1],*map(int,sys.argv[2:7]),sys.argv[7]
a=o.ImageBuf(p).get_pixels(o.UINT8)[...,:3]; print(a.shape); a=a[y:y+h,x:x+l].repeat(z,0).repeat(z,1)
b=o.ImageBuf(o.ImageSpec(a.shape[1],a.shape[0],3,o.UINT8)); b.set_pixels(o.ROI(),a.copy()); b.write(s)
