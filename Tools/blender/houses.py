"""Houses for Water Wars, one model per footprint the maps use.
   blender -b -P Tools/blender/houses.py            (all sizes in SIZES)
Each is House_<width>x<depth>_<storeys>: width along X, depth along Y, front door on -Y.
The game tints the material called "Siding" a different color per house."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from common import *

# (width, depth, storeys): every house footprint on the maps (meters). Others are scaled from the nearest.
SIZES = [(16,8,2),(16,8,1),(12,10,1),(14,8,1),(14,14,2),(16,10,2),(20,8,2),(14,12,1),(16,12,2),(12,10,2),(18,8,2),(18,8,1),
         (20,8,1),(14,10,2),(6,4,1),(8,4,1),(4,4,1),(10,12,1),(18,6,2),(18,14,2),(12,8,1),(10,8,2),(18,12,2),(14,12,2),
         (16,12,1),(14,10,1),(10,10,2),(10,20,2),(14,8,2),(34,8,2),(8,8,1),(8,8,2),(10,10,1),(12,12,2),(12,12,1),(6,6,1),(6,6,2)]

def house(W, D, storeys, preview_at=None):
    SIDING = mat('Siding', (0.85, 0.85, 0.85)); TRIM = mat('Trim', (0.95, 0.94, 0.9)); ROOF = mat('Roof', (0.24, 0.24, 0.28), 0.9)
    GLASS = mat('Glass', (0.22, 0.36, 0.5), 0.1); DOOR = mat('Door', (0.7, 0.15, 0.12), 0.6); SHUT = mat('Shutter', (0.16, 0.24, 0.32))
    BRICK = mat('Brick', (0.6, 0.3, 0.22), 0.9); CONC = mat('Concrete', (0.75, 0.74, 0.7), 0.9)
    H = 5.6 if storeys == 2 else 2.9
    ridgeX = W >= D                       # ridge runs the long way
    span = D if ridgeX else W
    rh = min(3.2 if storeys == 2 else 2.6, span * 0.38)
    over = 0.45
    # walls: lap siding, alternate boards proud so the lines show
    board = 0.3
    for i in range(int(H / board + 0.5)):
        e = 0.05 * (i % 2)
        box('Lap', (0, 0, i * board + board / 2), (W + 0.04 + e, D + 0.04 + e, board * 1.02), SIDING, 0)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box('Corner', (sx * (W / 2 + 0.03), sy * (D / 2 + 0.03), H / 2), (0.22, 0.22, H), TRIM, 0.015)
    if storeys == 2: box('Band', (0, 0, H / 2 - 0.05), (W + 0.2, D + 0.2, 0.16), TRIM, 0.02)
    box('Fascia', (0, 0, H + 0.06), (W + 0.25, D + 0.25, 0.18), TRIM, 0.02)
    box('Foundation', (0, 0, 0.15), (W + 0.16, D + 0.16, 0.3), CONC, 0.02)
    # roof: two slopes plus the gable triangles
    L = (W if ridgeX else D) / 2 + over
    e = span / 2 + over; drop = over * rh / (span / 2)
    for side in (-1, 1):
        if ridgeX:
            pts = [(-L, 0, H + rh + 0.12), (L, 0, H + rh + 0.12), (L, side * e, H - drop + 0.12), (-L, side * e, H - drop + 0.12)]
        else:
            pts = [(0, -L, H + rh + 0.12), (0, L, H + rh + 0.12), (side * e, L, H - drop + 0.12), (side * e, -L, H - drop + 0.12)]
        if (side > 0) != ridgeX: pts = pts[::-1]
        poly('Roof', pts, ROOF, 0.2)
        if ridgeX: poly('Gable', [(side * W / 2, -D / 2, H), (side * W / 2, D / 2, H), (side * W / 2, 0, H + rh)], SIDING, 0.1)
        else: poly('Gable', [(-W / 2, side * D / 2, H), (W / 2, side * D / 2, H), (0, side * D / 2, H + rh)], SIDING, 0.1)
    box('Ridge', (0, 0, H + rh + 0.2), ((2 * L) if ridgeX else 0.3, 0.3 if ridgeX else 2 * L, 0.14), ROOF, 0.03)
    if W >= 8 and D >= 6:
        cx = (W / 2 - 1.6) if ridgeX else (W / 4)
        cy = 0.9 if ridgeX else (D / 2 - 1.8)
        box('Chimney', (cx, cy, H + rh * 0.7), (0.9, 0.9, rh * 1.4 + 0.6), BRICK, 0.02)
        box('ChimneyCap', (cx, cy, H + rh * 1.4 + 0.05), (1.1, 1.1, 0.1), CONC, 0.01)

    def window(x, y, z, face, alongX, w=1.2, h=1.4):
        """face: which way it looks (-1/+1 on Y if alongX else on X)."""
        def at(a, out, zz=None):
            zz = z if zz is None else zz
            return (a, y + face * out, zz) if alongX else (x + face * out, a, zz)
        def sz(a, t, b): return (a, t, b) if alongX else (t, a, b)
        a = x if alongX else y
        box('Frame', at(a, 0.04), sz(w + 0.22, 0.1, h + 0.22), TRIM, 0.02)
        box('Glass', at(a, 0.07), sz(w, 0.08, h), GLASS, 0)
        box('Mullion', at(a, 0.1), sz(0.05, 0.04, h), TRIM, 0); box('Mullion', at(a, 0.1), sz(w, 0.04, 0.05), TRIM, 0)
        box('Sill', at(a, 0.12, z - h / 2 - 0.08), sz(w + 0.35, 0.18, 0.07), TRIM, 0.01)
        for s in (-1, 1):
            box('Shutter', at(a + s * (w / 2 + 0.3), 0.06), sz(0.38, 0.05, h + 0.08), SHUT, 0.01)

    floors = [1.6] if storeys == 1 else [1.6, 4.25]
    # front and back: a window every ~3 m, door in the middle of the front
    nf = max(1, int((W - 1.5) // 3))
    xs = [(-W / 2 + W * (i + 0.5) / nf) for i in range(nf)]
    for z in floors:
        for x in xs:
            for face in (-1, 1):
                if face == -1 and z == floors[0] and abs(x) < 1.4 and W >= 6: continue   # the door goes here
                window(x, face * D / 2, z, face, True)
    nd = max(0, int((D - 2.5) // 3.2))
    ys = [(-D / 2 + D * (i + 0.5) / nd) for i in range(nd)]
    for z in floors:
        for y in ys:
            for face in (-1, 1): window(face * W / 2, y, z, face, False)
    if W >= 6:
        box('DoorFrame', (0, -D / 2 - 0.05, 1.15), (1.35, 0.12, 2.4), TRIM, 0.02)
        box('Door', (0, -D / 2 - 0.1, 1.1), (1.0, 0.08, 2.1), DOOR, 0.01)
        box('Knob', (0.33, -D / 2 - 0.16, 1.05), (0.07, 0.05, 0.07), mat('Brass', (0.85, 0.7, 0.3), 0.3, 1), 0)
        pw = min(4.2, W - 1.5)
        box('Stoop', (0, -D / 2 - 0.7, 0.15), (pw * 0.6, 1.3, 0.3), CONC, 0.02)
        box('PorchRoof', (0, -D / 2 - 0.8, 2.75), (pw, 1.7, 0.14), ROOF, 0.03)
        for sx in (-1, 1): box('Bracket', (sx * (pw / 2 - 0.15), -D / 2 - 0.3, 2.45), (0.12, 0.6, 0.12), TRIM, 0.01)
    name = 'House_%dx%d_%d' % (W, D, storeys)
    return name

if __name__ == '__main__':
    only = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    for (w, d, s) in SIZES:
        reset()
        n = house(w, d, s)
        if only and n not in only: continue
        export(n)
        print('exported', n)
