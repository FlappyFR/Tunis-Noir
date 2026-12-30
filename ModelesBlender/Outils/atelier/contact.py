"""planche de contact : python -I contact.py sortie colonnes taille image..."""
import sys, OpenImageIO as o, numpy as np
out, col, t = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); L = sys.argv[4:]
R = []
for p in L:
    b = o.ImageBuf(p); s = b.spec(); k = t / max(s.width, s.height)
    r = o.ImageBufAlgo.resize(b, roi=o.ROI(0, max(1, int(s.width*k)), 0, max(1, int(s.height*k))))
    a = np.asarray(r.get_pixels(o.FLOAT)); a = a[..., :3] if a.shape[-1] >= 3 else np.repeat(a[..., :1], 3, -1)
    c = np.zeros((t, t, 3), np.float32); c[:a.shape[0], :a.shape[1]] = a; R.append(c)
while len(R) % col: R.append(np.zeros((t, t, 3), np.float32))
I = np.concatenate([np.concatenate(R[i:i+col], 1) for i in range(0, len(R), col)], 0)
s = o.ImageSpec(I.shape[1], I.shape[0], 3, o.UINT8); w = o.ImageOutput.create(out); w.open(out, s); w.write_image(np.ascontiguousarray(np.clip(I, 0, 1))); w.close()
for i, p in enumerate(L): print(i // col, i % col, p.split("/")[-1])
