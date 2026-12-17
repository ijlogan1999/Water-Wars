"""Water toys, held in hands (first person and on other kids).
Run: blender -b -P toys.py   (add  -- render  to also draw a contact sheet)
Each toy: barrel points -Y (its front), +Z up, origin = where the hand holds it, real size in meters.
The material 'Main' is tinted in the game with the toy's color (ToyDef.ViewColor)."""
import sys, os, math
sys.path.insert(0, os.path.dirname(__file__))
from common import *

X90 = (math.pi / 2, 0, 0)      # a cylinder lying along Y

def mats():
    return dict(
        main=mat('Main', (0.3, 0.8, 0.25), 0.35),
        acc=mat('Accent', (0.45, 0.2, 0.75), 0.4),
        trim=mat('Trim', (1.0, 0.5, 0.08), 0.4),
        tank=mat('Tank', (0.55, 0.8, 1.0), 0.1),
        dark=mat('Dark', (0.12, 0.12, 0.14), 0.6),
        white=mat('White', (0.93, 0.93, 0.9), 0.5),
        tape=mat('Tape', (0.62, 0.62, 0.6), 0.7),
        wood=mat('Wood', (0.55, 0.38, 0.2), 0.8),
    )

def tube(name, y0, y1, r, m, z=0.0, x=0.0, verts=16):
    """A cylinder from y0 to y1 (y1 further forward = more negative)."""
    return cyl(name, (x, (y0 + y1) / 2, z), r, abs(y1 - y0), m, rot=X90, verts=verts, bevel=min(0.006, r * 0.3))

def grip(M, m, z=-0.07, y=0.0, h=0.13, tilt=15):
    box('Grip', (0, y + 0.02, z), (0.04, 0.05, h), m, bevel=0.01, rot=(math.radians(-tilt), 0, 0))
    box('Trigger', (0, y - 0.035, z + 0.04), (0.014, 0.014, 0.045), M['trim'], bevel=0.004)
    box('Guard', (0, y - 0.04, z + 0.005), (0.012, 0.06, 0.01), m, bevel=0.003)

# ---- the toys ----------------------------------------------------------------
def squirt_pistol(M, L=0.22, m=None, nozzle=None):
    m = m or M['main']
    box('Body', (0, -L * 0.3, 0.02), (0.045, L * 0.75, 0.06), m, bevel=0.012)
    tube('Barrel', -L * 0.6, -L * 0.95, 0.012, nozzle or M['trim'], z=0.03)
    ball('Tip', (0, -L * 0.96, 0.03), 0.014, M['acc'])
    box('Cap', (0, -L * 0.15, 0.06), (0.03, 0.05, 0.02), M['acc'], bevel=0.006)
    grip(M, m)

def twin(M): squirt_pistol(M, 0.18)
def double(M): squirt_pistol(M, 0.18)

def spy(M):
    squirt_pistol(M, 0.2, nozzle=M['dark'])
    tube('Silencer', -0.17, -0.3, 0.02, M['dark'], z=0.03)

def laser(M):
    squirt_pistol(M, 0.24)
    tube('Laser', -0.04, -0.17, 0.012, M['dark'], z=-0.015, x=0.03)
    ball('LaserDot', (0.03, -0.175, -0.015), 0.009, mat('Red', (1, 0.05, 0.05), 0.3))
    box('TapeWrap', (0.015, -0.1, 0.0), (0.05, 0.02, 0.05), M['tape'], bevel=0.003)

def princess(M):
    squirt_pistol(M, 0.24, nozzle=M['white'])
    for i, (x, y) in enumerate([(0.026, -0.05), (-0.026, -0.12), (0.026, -0.17)]):
        ball('Gem%d' % i, (x, y, 0.025), 0.01, mat('Gem', (0.7, 0.4, 1.0), 0.05))
    # a little star on top
    poly('Star', [(0.012 * math.cos(a) * (2 if k % 2 == 0 else 1), -0.12, 0.08 + 0.012 * math.sin(a) * (2 if k % 2 == 0 else 1))
                  for k, a in enumerate([math.radians(90 + 36 * j) for j in range(10)])], mat('Gold', (1, 0.8, 0.2), 0.3), 0.01)

def spray_bottle(M):
    cyl('Bottle', (0, 0.02, -0.08), 0.042, 0.16, M['tank'], verts=20)
    cyl('Neck', (0, 0.02, 0.01), 0.022, 0.03, M['main'])
    box('Head', (0, -0.01, 0.045), (0.04, 0.09, 0.04), M['main'], bevel=0.01)
    box('Lever', (0, -0.04, 0.0), (0.02, 0.015, 0.06), M['acc'], bevel=0.004)
    tube('Nozzle', -0.055, -0.075, 0.01, M['trim'], z=0.05)

def bulb(M):
    squirt_pistol(M, 0.3)
    ball('Bulb', (0, -0.08, 0.09), 0.055, M['tank'], scale=(1, 1.2, 0.9))
    cyl('BulbNeck', (0, -0.08, 0.055), 0.015, 0.03, M['acc'])

def motor(M, L=0.42):
    box('Body', (0, -L * 0.3, 0.02), (0.06, L * 0.8, 0.08), M['main'], bevel=0.015)
    tube('Barrel', -L * 0.7, -L * 1.0, 0.016, M['trim'], z=0.03)
    cyl('Drum', (0, -L * 0.2, -0.06), 0.05, 0.05, M['tank'], rot=(0, math.pi / 2, 0), verts=24)
    box('Motor', (0, -L * 0.5, -0.02), (0.05, 0.08, 0.05), M['dark'], bevel=0.01)
    box('Stock', (0, 0.1, 0.01), (0.04, 0.12, 0.06), M['acc'], bevel=0.01)
    grip(M, M['acc'])

def motorized(M): motor(M, 0.36)

def bottle_rocket(M):
    motor(M, 0.45)
    cyl('Soda', (0, -0.12, 0.12), 0.04, 0.2, mat('Soda', (0.4, 0.9, 0.5), 0.05), rot=X90, verts=20)
    cyl('SodaCap', (0, -0.235, 0.12), 0.018, 0.03, M['trim'], rot=X90)
    for i, y in enumerate([-0.07, -0.17]):
        box('Strap%d' % i, (0, y, 0.09), (0.07, 0.015, 0.03), M['tape'], bevel=0.003)

def pump_soaker(M, L=0.6, stock=True):
    k = L / 0.6
    tube('Body', 0.12 * k, -0.3 * k, 0.045, M['main'])
    tube('Ring', -0.1 * k, -0.13 * k, 0.05, M['acc'])
    tube('Barrel', -0.3 * k, -0.42 * k, 0.022, M['trim'])
    tube('Nozzle', -0.42 * k, -0.45 * k, 0.03, M['acc'])
    tube('Pump', -0.12 * k, -0.3 * k, 0.03, M['trim'], z=-0.065)
    box('PumpGrip', (0, -0.21 * k, -0.065), (0.07, 0.09, 0.06), M['acc'], bevel=0.01)
    cyl('Tank', (0, -0.02 * k, 0.085), 0.055, 0.24 * k, M['tank'], rot=X90, verts=20)
    tube('TankCap', 0.1 * k, 0.13 * k, 0.04, M['acc'], z=0.085)
    if stock: box('Stock', (0, 0.25 * k, -0.02), (0.05, 0.12, 0.09), M['main'], bevel=0.012)
    grip(M, M['acc'], y=0.12 * k, z=-0.08)

def swiped(M): pump_soaker(M, 0.5)

def pressure_rifle(M):
    pump_soaker(M, 0.65)
    box('Gauge', (0.04, -0.05, 0.03), (0.01, 0.04, 0.04), M['white'], bevel=0.004)
    cyl('Tank2', (0, 0.03, 0.15), 0.04, 0.2, M['tank'], rot=X90, verts=20)

def pool_tube(M):
    tube('Tube', 0.15, -0.8, 0.05, M['main'], verts=20)
    tube('Plunger', 0.15, 0.35, 0.015, M['white'])
    box('Handle', (0, 0.36, 0), (0.14, 0.03, 0.03), M['acc'], bevel=0.008)
    tube('ScopeTube', 0.0, -0.18, 0.018, M['dark'], z=0.08)
    box('ScopeMount', (0, -0.09, 0.055), (0.02, 0.05, 0.02), M['dark'], bevel=0.004)
    grip(M, M['acc'], y=-0.15, z=-0.08)

def cannon(M):
    tube('Body', 0.15, -0.55, 0.06, M['main'], verts=24)
    tube('Muzzle', -0.55, -0.72, 0.04, M['trim'])
    tube('MuzzleRing', -0.7, -0.74, 0.05, M['acc'])
    cyl('Tank', (0, -0.05, 0.12), 0.065, 0.3, M['tank'], rot=X90, verts=24)
    tube('ScopeTube', -0.1, -0.3, 0.02, M['dark'], z=0.21, x=0.0)
    box('Stock', (0, 0.28, -0.02), (0.055, 0.15, 0.1), M['acc'], bevel=0.015)
    box('PumpGrip', (0, -0.35, -0.07), (0.07, 0.1, 0.05), M['acc'], bevel=0.01)
    grip(M, M['acc'], y=0.1, z=-0.09)

def watering_can(M):
    cyl('Can', (0, 0.0, 0.0), 0.08, 0.16, M['main'], verts=24)
    cyl('Lid', (0, 0.0, 0.085), 0.07, 0.015, M['acc'], verts=24)
    spout = cyl('Spout', (0, -0.13, 0.04), 0.014, 0.22, M['main'], rot=(math.radians(55), 0, 0))
    cyl('Rose', (0, -0.22, 0.1), 0.03, 0.02, M['trim'], rot=(math.radians(55), 0, 0), verts=20)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.07, minor_radius=0.012, location=(0, 0.02, 0.1), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.name = 'Handle'; o.scale = (1, 1, 0.8); o.data.materials.append(M['acc'])

def bucket(M):
    bpy.ops.mesh.primitive_cone_add(vertices=24, radius1=0.1, radius2=0.13, depth=0.2, location=(0, -0.05, 0))
    o = bpy.context.object; o.name = 'Bucket'; o.data.materials.append(M['main'])
    md = o.modifiers.new('s', 'SOLIDIFY'); md.thickness = 0.008
    # keep the open top: delete the top face
    import bmesh as _b
    me = o.data; bmm = _b.new(); bmm.from_mesh(me)
    top = [f for f in bmm.faces if f.calc_center_median().z > 0.09]
    _b.ops.delete(bmm, geom=top, context='FACES'); bmm.to_mesh(me); bmm.free()
    cyl('Water', (0, -0.05, 0.07), 0.118, 0.01, M['tank'], verts=24)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.12, minor_radius=0.006, location=(0, -0.05, 0.1), rotation=(0, math.pi / 2, 0))
    o = bpy.context.object; o.name = 'Handle'; o.data.materials.append(M['dark'])

def hose(M, L=0.3):
    box('Body', (0, -0.06, 0.02), (0.045, 0.16, 0.05), M['main'], bevel=0.012)
    tube('Head', -0.14, -0.2, 0.025, M['acc'])
    tube('Tip', -0.2, -0.23, 0.015, M['trim'])
    box('Lever', (0, -0.04, -0.05), (0.02, 0.02, 0.1), M['trim'], bevel=0.005, rot=(math.radians(20), 0, 0))
    grip(M, M['main'], y=0.04, z=-0.07, h=0.12)
    tube('HoseEnd', 0.06, 0.16, 0.02, mat('Hose', (0.15, 0.55, 0.2), 0.5), z=-0.12)

def camelbak(M):
    hose(M)
    tube('Bladder', 0.05, 0.25, 0.03, M['tank'], z=-0.12)

def pole_gun(M):
    squirt_pistol(M, 0.22)
    tube('Pole', 0.25, -0.75, 0.014, M['wood'], z=-0.03, x=0.03)
    for i, y in enumerate([-0.05, -0.17]):
        box('Tape%d' % i, (0.015, y, 0.0), (0.06, 0.03, 0.07), M['tape'], bevel=0.003)

def duck(M):
    ball('Body', (0, 0, 0), 0.06, M['main'], scale=(0.9, 1.25, 0.8), subdiv=3)
    ball('Head', (0, -0.05, 0.07), 0.04, M['main'], subdiv=3)
    box('Beak', (0, -0.095, 0.065), (0.04, 0.03, 0.015), M['trim'], bevel=0.007)
    for x in (-0.022, 0.022): ball('Eye', (x, -0.08, 0.085), 0.007, M['dark'])
    poly('Tail', [(0, 0.06, 0.0), (0.025, 0.09, 0.05), (-0.025, 0.09, 0.05)], M['main'], 0.01)

def flower(M):
    cyl('Stem', (0, 0.0, 0.0), 0.006, 0.06, mat('Leaf', (0.2, 0.6, 0.2), 0.5), rot=X90)
    ball('Center', (0, -0.04, 0), 0.016, mat('Gold', (1, 0.8, 0.2), 0.3))
    for i in range(6):
        a = i * math.pi / 3
        ball('Petal%d' % i, (0.028 * math.cos(a), -0.038, 0.028 * math.sin(a)), 0.016, M['main'], scale=(1, 0.4, 1))
    ball('Squeeze', (0, 0.08, -0.03), 0.03, M['acc'])
    tube('Tube', 0.0, 0.07, 0.004, M['tank'], z=-0.015)

def homemade(M):
    cyl('Soda', (0, -0.05, 0.02), 0.045, 0.26, mat('Soda', (0.4, 0.9, 0.5), 0.05), rot=X90, verts=20)
    cyl('Cap', (0, -0.19, 0.02), 0.02, 0.025, M['trim'], rot=X90)
    tube('Nozzle', -0.2, -0.26, 0.006, M['dark'], z=0.02)
    tube('BikePump', 0.0, 0.18, 0.018, M['main'], z=-0.05)
    box('PumpHandle', (0, 0.19, -0.05), (0.12, 0.025, 0.025), M['dark'], bevel=0.008)
    for i, y in enumerate([-0.12, 0.03]):
        box('Tape%d' % i, (0, y, -0.01), (0.1, 0.03, 0.1), M['tape'], bevel=0.004)
    grip(M, M['acc'], y=0.05, z=-0.1, h=0.1)

TOYS = {
    'SquirtPistol': squirt_pistol, 'TwinSquirters': twin, 'SprayBottle': spray_bottle, 'BulbBlaster': bulb,
    'MotorSquirter': motor, 'BottleRocketBlaster': bottle_rocket, 'WateringCan': watering_can, 'BucketToss': bucket,
    'PumpActionSoaker': pump_soaker, 'PressureRifle': pressure_rifle, 'PoolTube': pool_tube, 'PressureCannon': cannon,
    'GardenHoseNozzle': hose,
    'MotorizedBlaster': motorized, 'PoleGun': pole_gun, 'SwipedSoaker': swiped, 'DoubleSquirters': double,
    'CamelbakSprayer': camelbak, 'PrincessSoaker': princess, 'RubberDuckySquirter': duck, 'SpySoaker': spy,
    'SquirtingFlower': flower, 'LaserPointerSquirter': laser, 'HomemadeWaterGun': homemade,
}

if __name__ == '__main__':
    for name, build in TOYS.items():
        reset(); M = mats(); build(M)
        export('Toy_' + name, origin=(0, 0, 0))
    print('exported', len(TOYS), 'toys')
