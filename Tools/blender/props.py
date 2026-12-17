"""Vehicles, sheds, garages, fences, hedges, trees and other props for Water Wars.
   blender -b -P Tools/blender/props.py
Every model's front is -Y in Blender (+Z in Unity after ArtKit turns it). Vehicles: the
material "Paint" is tinted per car in the game; trucks also tint "Cab"."""
import sys, os, math, random
sys.path.insert(0, os.path.dirname(__file__))
from common import *

def wheel(x, y, r=0.34, w=0.24):
    T = mat('Tire', (0.08, 0.08, 0.09), 0.9); H = mat('Hubcap', (0.75, 0.75, 0.78), 0.3, 1)
    cyl('Tire', (x, y, r), r, w, T, rot=(0, math.pi / 2, 0), verts=20, bevel=0.06)
    cyl('Hub', (x + (0.13 if x > 0 else -0.13), y, r), r * 0.55, 0.03, H, rot=(0, math.pi / 2, 0), verts=16, bevel=0)

def lights(halfw, front_y, back_y, z):
    HL = mat('Headlight', (1, 0.97, 0.85), 0.1); TL = mat('Taillight', (0.8, 0.1, 0.08), 0.2)
    for s in (-1, 1):
        box('Headlight', (s * (halfw - 0.3), front_y, z), (0.35, 0.06, 0.16), HL, 0.02)
        box('Taillight', (s * (halfw - 0.25), back_y, z), (0.3, 0.06, 0.14), TL, 0.02)

def car():
    P = mat('Paint', (0.8, 0.2, 0.2), 0.35); G = mat('Window', (0.15, 0.22, 0.3), 0.08); K = mat('Bumper', (0.18, 0.18, 0.2), 0.6)
    box('Body', (0, 0, 0.62), (1.85, 4.5, 0.62), P, 0.12)
    box('Cabin', (0, 0.25, 1.17), (1.62, 2.3, 0.56), G, 0.1)
    box('Roof', (0, 0.25, 1.47), (1.6, 1.9, 0.08), P, 0.03)
    for s in (-1, 1): box('Pillar', (0, 0.25 + s * 1.12, 1.17), (1.64, 0.1, 0.56), P, 0.02)
    box('BumperF', (0, -2.27, 0.45), (1.9, 0.12, 0.22), K, 0.04); box('BumperB', (0, 2.27, 0.45), (1.9, 0.12, 0.22), K, 0.04)
    for x in (-0.86, 0.86):
        for y in (-1.45, 1.4): wheel(x, y)
    lights(0.92, -2.26, 2.26, 0.7)
    export('Car_Sedan')

def van():
    P = mat('Paint', (0.92, 0.9, 0.84), 0.4); G = mat('Window', (0.15, 0.22, 0.3), 0.08); S = mat('Stripe', (0.2, 0.45, 0.75), 0.4)
    box('Body', (0, 0.25, 1.3), (2.1, 4.7, 1.9), P, 0.15)
    box('Nose', (0, -2.3, 0.85), (2.1, 0.8, 1.0), P, 0.15)
    box('Windshield', (0, -1.95, 1.75), (1.9, 0.1, 0.75), G, 0.02)
    for s in (-1, 1): box('SideWindow', (s * 1.06, -1.3, 1.75), (0.04, 0.9, 0.6), G, 0)
    box('Stripe', (0, 0.25, 1.15), (2.13, 4.72, 0.25), S, 0)
    for x in (-0.95, 0.95):
        for y in (-1.8, 1.7): wheel(x, y, 0.38)
    lights(1.05, -2.72, 2.62, 0.85)
    export('Van')

def truck():
    C = mat('Cab', (0.95, 0.55, 0.15), 0.4); P = mat('Paint', (0.92, 0.9, 0.85), 0.5); G = mat('Window', (0.15, 0.22, 0.3), 0.08)
    K = mat('Bumper', (0.18, 0.18, 0.2), 0.6)
    box('Box', (0, 1.0, 2.1), (2.5, 6.6, 3.0), P, 0.06)
    box('Cab', (0, -3.1, 1.45), (2.4, 2.0, 2.1), C, 0.15)
    box('Windshield', (0, -4.1, 1.95), (2.1, 0.08, 0.8), G, 0.02)
    box('Bumper', (0, -4.15, 0.6), (2.45, 0.15, 0.3), K, 0.04)
    box('Frame', (0, -0.2, 0.55), (1.6, 8, 0.3), K, 0)
    for x in (-1.05, 1.05):
        for y in (-3.0, 1.8, 3.1): wheel(x, y, 0.45, 0.3)
    lights(1.2, -4.12, 4.32, 0.9)
    export('Truck_Box')

def bus():
    Y = mat('Paint', (0.98, 0.75, 0.1), 0.4); G = mat('Window', (0.15, 0.22, 0.3), 0.08); K = mat('Bumper', (0.1, 0.1, 0.1), 0.6)
    box('Body', (0, 0.4, 1.75), (2.5, 9.2, 2.4), Y, 0.12)
    box('Hood', (0, -4.6, 1.1), (2.3, 1.2, 1.1), Y, 0.12)
    for s in (-1, 1): box('Windows', (s * 1.26, 0.6, 2.35), (0.03, 8.2, 0.7), G, 0)
    box('Windshield', (0, -4.17, 2.35), (2.2, 0.05, 0.8), G, 0)
    for s in (-1, 1): box('Stripe', (s * 1.26, 0.4, 1.45), (0.03, 9.2, 0.12), K, 0)
    box('Bumper', (0, -5.25, 0.6), (2.5, 0.15, 0.3), K, 0.03)
    for x in (-1.1, 1.1):
        for y in (-3.6, 3.2): wheel(x, y, 0.5, 0.3)
    lights(1.2, -5.22, 5.05, 0.9)
    export('Bus')

def rv():
    P = mat('Paint', (0.95, 0.93, 0.86), 0.4); S = mat('Stripe', (0.75, 0.45, 0.2), 0.4); G = mat('Window', (0.15, 0.22, 0.3), 0.08)
    box('Body', (0, 0.4, 2.0), (2.6, 9.2, 2.9), P, 0.18)
    box('Overcab', (0, -4.4, 2.9), (2.5, 1.4, 1.0), P, 0.2)
    box('Nose', (0, -4.6, 1.0), (2.5, 1.0, 1.2), P, 0.15)
    box('Windshield', (0, -4.25, 1.95), (2.2, 0.08, 0.8), G, 0.02)
    for s in (-1, 1):
        box('Stripe', (s * 1.31, 0.4, 1.5), (0.03, 9.2, 0.3), S, 0)
        for y in (-1.5, 1.5): box('SideWindow', (s * 1.31, y, 2.5), (0.03, 1.2, 0.7), G, 0)
    box('Door', (1.31, -2.6, 1.6), (0.03, 0.8, 1.9), S, 0)
    for x in (-1.15, 1.15):
        for y in (-3.4, 3.3): wheel(x, y, 0.48, 0.3)
    lights(1.25, -5.12, 5.02, 0.9)
    export('RV')

def dumpster():
    B = mat('Paint', (0.15, 0.4, 0.55), 0.5); K = mat('Lid', (0.1, 0.25, 0.35), 0.5)
    box('Bin', (0, 0, 0.7), (2.0, 1.4, 1.2), B, 0.06)
    box('Lid', (0, 0.05, 1.36), (2.05, 1.5, 0.1), K, 0.03)
    for s in (-1, 1): box('Rail', (s * 1.04, 0, 0.75), (0.06, 1.2, 0.12), K, 0.01)
    for x in (-0.8, 0.8):
        for y in (-0.55, 0.55): cyl('Caster', (x, y, 0.06), 0.06, 0.05, K, rot=(0, math.pi / 2, 0), verts=10, bevel=0)
    export('Dumpster')

def shed():
    W_ = mat('ShedWall', (0.55, 0.62, 0.5), 0.8); T = mat('Trim', (0.95, 0.94, 0.9)); R = mat('Roof', (0.3, 0.25, 0.22), 0.9)
    box('Walls', (0, 0, 1.1), (3, 3, 2.2), W_, 0.03)
    for i in range(14): box('Board', (-1.5 + 3 * (i + 0.5) / 14, -1.51, 1.1), (0.04, 0.02, 2.2), W_, 0)
    for side in (-1, 1):
        poly('Roof', [(-1.75, 0, 3.2), (1.75, 0, 3.2), (1.75, side * 1.75, 2.1), (-1.75, side * 1.75, 2.1)][:: (1 if side > 0 else -1)], R, 0.1)
        poly('Gable', [(side * 1.5, -1.5, 2.2), (side * 1.5, 1.5, 2.2), (side * 1.5, 0, 3.15)], W_, 0.06)
    box('Door', (0, -1.53, 0.95), (1.4, 0.06, 1.9), T, 0.02)
    box('DoorX', (0, -1.57, 0.95), (1.3, 0.03, 0.1), W_, 0, rot=(0, math.radians(54), 0))
    export('Shed')

def garage():
    W_ = mat('Siding', (0.82, 0.82, 0.8), 0.8); T = mat('Trim', (0.95, 0.94, 0.9)); R = mat('Roof', (0.24, 0.24, 0.28), 0.9)
    D_ = mat('GarageDoor', (0.93, 0.93, 0.9), 0.5); G = mat('Window', (0.15, 0.22, 0.3), 0.08)
    box('Walls', (0, 0, 1.6), (6.6, 6.6, 3.2), W_, 0.03)
    for side in (-1, 1):
        poly('Roof', [(-3.6, 0, 4.4), (3.6, 0, 4.4), (3.6, side * 3.6, 3.0), (-3.6, side * 3.6, 3.0)][:: (1 if side > 0 else -1)], R, 0.15)
        poly('Gable', [(side * 3.3, -3.3, 3.2), (side * 3.3, 3.3, 3.2), (side * 3.3, 0, 4.35)], W_, 0.08)
    box('DoorFrame', (0, -3.32, 1.3), (5.2, 0.1, 2.6), T, 0.02)
    for i in range(5): box('Panel', (0, -3.38, 0.27 + i * 0.5), (4.9, 0.06, 0.46), D_, 0.015)
    for x in (-1.6, -0.55, 0.55, 1.6): box('DoorWindow', (x, -3.42, 2.27), (0.8, 0.03, 0.3), G, 0)
    for s in (-1, 1): box('Corner', (s * 3.32, -3.32, 1.6), (0.18, 0.18, 3.2), T, 0.01)
    export('Garage_Shut')

def crates():
    C = mat('Crate', (0.75, 0.56, 0.36), 0.8); K = mat('CrateDark', (0.55, 0.38, 0.22), 0.8)
    random.seed(3)
    for (x, y, z, s) in [(-0.35, -0.3, 0, 0.65), (0.35, -0.25, 0, 0.65), (0, 0.35, 0, 0.62), (-0.05, -0.2, 0.65, 0.6)]:
        box('Crate', (x, y, z + s / 2), (s, s, s), C, 0.02, rot=(0, 0, math.radians(random.uniform(-8, 8))))
        for k in (-1, 1): box('Slat', (x, y - s / 2 - 0.01, z + s / 2 + k * s * 0.3), (s * 0.95, 0.03, 0.08), K, 0)
    export('Crates')

def logs():
    B = mat('Bark', (0.4, 0.27, 0.16), 0.95); E = mat('LogEnd', (0.85, 0.7, 0.48), 0.9)
    for (x, z) in [(-0.33, 0.3), (0.33, 0.3), (0, 0.85)]:
        cyl('Log', (x, 0, z), 0.31, 4.0, B, rot=(math.pi / 2, 0, 0), verts=10, bevel=0.03)
        for s in (-1, 1): cyl('End', (x, s * 2.0, z), 0.27, 0.03, E, rot=(math.pi / 2, 0, 0), verts=10, bevel=0)
    export('Logs')

def fence():
    """2.4 m of board fence, 3 m tall, running along Y."""
    F = mat('FenceWood', (0.62, 0.45, 0.3), 0.9); K = mat('FencePost', (0.5, 0.36, 0.24), 0.9)
    n = 16
    for i in range(n):
        y = -1.2 + 2.4 * (i + 0.5) / n
        h = 3.0 - 0.05 * (i % 2)
        box('Board', (0, y, h / 2), (0.05, 2.4 / n - 0.012, h), F, 0.008)
        box('Tip', (0, y, h), (0.05, 2.4 / n * 0.7, 0.08), F, 0.01, rot=(math.radians(45), 0, 0))
    for z in (0.5, 2.5): box('Rail', (0.07, 0, z), (0.08, 2.4, 0.12), K, 0.01)
    box('Post', (0.07, -1.15, 1.5), (0.12, 0.12, 3.0), K, 0.01)
    export('Fence_Segment')

def hedge():
    """A 2 m block of hedge, 4.2 m tall, 1 m thick, running along Y: a box of leaf clumps."""
    L1 = mat('Leaf', (0.2, 0.45, 0.18), 0.9); L2 = mat('LeafDark', (0.16, 0.36, 0.15), 0.9)
    box('Core', (0, 0, 2.05), (0.8, 2.0, 4.1), L2, 0)
    random.seed(7)
    for i in range(22):
        y = random.uniform(-0.95, 0.95); z = random.uniform(0.4, 4.0); x = random.choice((-1, 1)) * 0.38
        ball('Clump', (x, y, z), random.uniform(0.3, 0.42), random.choice((L1, L2)), subdiv=1)
    for i in range(5): ball('Top', (random.uniform(-0.2, 0.2), -0.8 + i * 0.4, 4.1), 0.4, L1, subdiv=1)
    export('Hedge_Segment')

def tree(name, seed, pine=False):
    B = mat('Bark', (0.4, 0.27, 0.16), 0.95)
    L = [mat('Leaf', (0.24, 0.5, 0.2), 0.9), mat('LeafDark', (0.17, 0.38, 0.15), 0.9), mat('LeafLight', (0.38, 0.6, 0.24), 0.9)]
    random.seed(seed)
    if pine:
        cyl('Trunk', (0, 0, 1.5), 0.22, 3.0, B, verts=8, bevel=0, smooth=False)
        for i, (r, z) in enumerate([(2.2, 1.6), (1.8, 2.9), (1.35, 4.1), (0.9, 5.2)]):
            bpy.ops.mesh.primitive_cone_add(vertices=9, radius1=r, depth=2.0, location=(0, 0, z + 1)); o = bpy.context.object
            o.data.materials.append(L[1 if i % 2 else 0])
    else:
        cyl('Trunk', (0, 0, 1.6), 0.25, 3.2, B, verts=8, bevel=0, smooth=False)
        for a in (0.7, 2.6, 4.6): cyl('Branch', (math.cos(a) * 0.5, math.sin(a) * 0.5, 3.0), 0.1, 1.4, B, rot=(math.cos(a) * 0.7, math.sin(a) * -0.7, 0), verts=6, bevel=0, smooth=False)
        for i in range(9):
            a = random.uniform(0, 6.28); d = random.uniform(0.3, 1.4)
            ball('Leaves', (math.cos(a) * d, math.sin(a) * d, random.uniform(3.6, 5.2)), random.uniform(1.0, 1.5), random.choice(L), subdiv=1)
        ball('Leaves', (0, 0, 5.2), 1.5, L[0], subdiv=1)
    export(name)

def bush():
    L = [mat('Leaf', (0.24, 0.5, 0.2), 0.9), mat('LeafDark', (0.17, 0.38, 0.15), 0.9)]
    random.seed(11)
    for i in range(6):
        ball('Bush', (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0.5, 0.8)), random.uniform(0.5, 0.7), random.choice(L), subdiv=1)
    export('Bush')

ALL = [car, van, truck, bus, rv, dumpster, shed, garage, crates, logs, fence, hedge, bush,
       lambda: tree('Tree_Round', 1), lambda: tree('Tree_Round2', 5), lambda: tree('Tree_Pine', 2, True)]

if __name__ == '__main__':
    for f in ALL:
        reset(); f()
    print('props done')
