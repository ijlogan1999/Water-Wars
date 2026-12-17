"""The kids: one chunky stylized kid, in parts the game swings while running.
   blender -b -P Tools/blender/kid.py
Parts: Torso (origin at the hips), Head (neck), ArmL/ArmR (shoulders), LegL/LegR (hips), Cap.
Materials the game recolors: Shirt (crew color, gets wet), Pants, Skin, Hair, Cap (hero color)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from common import *

def kid():
    SHIRT = mat('Shirt', (1, 0.5, 0.1), 0.8); PANTS = mat('Pants', (0.25, 0.33, 0.55), 0.85); SKIN = mat('Skin', (0.96, 0.78, 0.64), 0.6)
    HAIR = mat('Hair', (0.35, 0.22, 0.12), 0.9); SHOE = mat('Shoe', (0.95, 0.95, 0.95), 0.6); SOLE = mat('Sole', (0.2, 0.2, 0.22), 0.8)
    EYE = mat('Eye', (0.08, 0.08, 0.1), 0.2); CAP = mat('Cap', (0.9, 0.9, 0.9), 0.7)
    parts = {}
    # legs: hip at z 0.74
    for side, nm in ((-1, 'LegL'), (1, 'LegR')):
        x = side * 0.11
        a = cyl('Thigh', (x, 0, 0.47), 0.1, 0.56, PANTS, verts=12, bevel=0.02)
        b = box('Shoe', (x, -0.05, 0.08), (0.16, 0.3, 0.14), SHOE, 0.05)
        c = box('Sole', (x, -0.05, 0.02), (0.17, 0.31, 0.04), SOLE, 0.015)
        d = box('Stripe', (x + side * 0.081, -0.05, 0.09), (0.01, 0.18, 0.04), SHIRT, 0)
        parts[nm] = ([a, b, c, d], (x, 0, 0.74))
    # torso: hips 0.72 to shoulders 1.22
    t1 = box('Shirt', (0, 0, 0.98), (0.42, 0.26, 0.52), SHIRT, 0.09)
    t2 = box('Belt', (0, 0, 0.74), (0.4, 0.25, 0.08), PANTS, 0.03)
    t3 = box('Collar', (0, -0.02, 1.235), (0.2, 0.16, 0.04), SHIRT, 0.02)
    t4 = box('Pocket', (0.1, -0.135, 1.05), (0.09, 0.01, 0.1), PANTS, 0)
    parts['Torso'] = ([t1, t2, t3, t4], (0, 0, 0.72))
    # head: neck at 1.25
    h1 = cyl('Neck', (0, 0, 1.28), 0.06, 0.08, SKIN, verts=10, bevel=0)
    h2 = ball('Head', (0, 0, 1.47), 0.19, SKIN, scale=(1, 0.95, 1.05), subdiv=3)
    bpy.ops.object.shade_smooth()
    h3 = ball('Hair', (0, 0.025, 1.52), 0.195, HAIR, scale=(1.02, 0.98, 0.9), subdiv=3)
    bpy.ops.object.shade_smooth()
    h4 = ball('EyeL', (-0.065, -0.17, 1.48), 0.025, EYE, subdiv=1); h5 = ball('EyeR', (0.065, -0.17, 1.48), 0.025, EYE, subdiv=1)
    h6 = ball('Nose', (0, -0.19, 1.44), 0.025, SKIN, subdiv=1)
    h7 = ball('EarL', (-0.19, 0, 1.46), 0.04, SKIN, scale=(0.5, 1, 1), subdiv=1); h8 = ball('EarR', (0.19, 0, 1.46), 0.04, SKIN, scale=(0.5, 1, 1), subdiv=1)
    h9 = box('Smile', (0, -0.175, 1.385), (0.07, 0.01, 0.015), EYE, 0)
    parts['Head'] = ([h1, h2, h3, h4, h5, h6, h7, h8, h9], (0, 0, 1.25))
    # cap (hero color): sits on the head, same joint
    c1 = ball('Crown', (0, 0.01, 1.56), 0.2, CAP, scale=(1.02, 1.05, 0.75), subdiv=3)
    bpy.ops.object.shade_smooth()
    c2 = box('Brim', (0, -0.22, 1.56), (0.3, 0.2, 0.025), CAP, 0.02)
    parts['Cap'] = ([c1, c2], (0, 0, 1.25))
    # arms: shoulder at z 1.17, hanging down
    for side, nm in ((-1, 'ArmL'), (1, 'ArmR')):
        x = side * 0.27
        a = cyl('Sleeve', (x, 0, 1.08), 0.075, 0.2, SHIRT, verts=10, bevel=0.02)
        b = cyl('Arm', (x, 0, 0.88), 0.055, 0.3, SKIN, verts=10, bevel=0.01)
        c = ball('Hand', (x, 0, 0.7), 0.065, SKIN, subdiv=2)
        parts[nm] = ([a, b, c], (x, 0, 1.17))
    export_parts('Kid', parts)

if __name__ == '__main__':
    reset(); kid()
    # preview
    reset(); kid()
    for o in bpy.context.scene.objects: pass
    print('kid done')
