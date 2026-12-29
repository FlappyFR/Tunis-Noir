"""Écrit une image depuis un tableau (ligne 0 en bas), dans Blender."""
import bpy
import numpy as np


def ecrire(p, a, bits=8, q=94):
    H, W = a.shape[:2]
    i = bpy.data.images.new("x", W, H, alpha=False, float_buffer=False)
    i.colorspace_settings.name = "Non-Color"
    b = np.ones((H, W, 4), np.float32)
    b[..., :3] = a if a.ndim == 3 else a[..., None]
    i.pixels.foreach_set(b.ravel())
    i.filepath_raw, i.file_format = p, "PNG" if p.endswith("png") else "JPEG"
    i.save(quality=q)
    bpy.data.images.remove(i)


def prolonger(a, al):
    """Remplit le vide autour des feuilles avec la couleur du bord (moyennes de plus en plus larges)."""
    P = [(a * al[..., None], al.copy())]
    while min(P[-1][1].shape) > 2:
        c, w = P[-1]
        h, l = (w.shape[0] // 2) * 2, (w.shape[1] // 2) * 2
        P.append((c[:h, :l].reshape(h // 2, 2, l // 2, 2, -1).sum((1, 3)), w[:h, :l].reshape(h // 2, 2, l // 2, 2).sum((1, 3))))
    f = P[-1][0] / np.maximum(P[-1][1], 1e-6)[..., None]
    for c, w in P[-2::-1]:
        g = np.repeat(np.repeat(f, 2, 0), 2, 1)
        g = np.pad(g, ((0, max(0, c.shape[0] - g.shape[0])), (0, max(0, c.shape[1] - g.shape[1])), (0, 0)), "edge")[:c.shape[0], :c.shape[1]]
        k = np.clip(w, 0, 1)[..., None]
        f = np.where(w[..., None] > 1e-3, c / np.maximum(w, 1e-3)[..., None] * k + g * (1 - k), g)
    return f
