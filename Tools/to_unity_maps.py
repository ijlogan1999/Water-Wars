"""Write every drawing in newmaps.py as a text map Unity reads (Assets/WaterWars/Resources/Maps).
From now on those text files are the maps; edit them in Unity (Water Wars > Map Painter)."""
import os, re, newmaps, blueprint
OUT = os.path.join(os.path.dirname(__file__), '..', 'Assets', 'WaterWars', 'Resources', 'Maps')
os.makedirs(OUT, exist_ok=True)
for bp in newmaps.MAPS:
    rows = blueprint.rows_of(bp)
    lines = ['name: ' + bp['name']]
    if bp.get('start'): lines.append('start: ' + bp['start'])
    if bp.get('mode'): lines.append('mode: ' + bp['mode'])
    lines += ['A: ' + bp['A'], 'B: ' + bp['B'], 'radius: %g' % float(bp.get('radius', 8))]
    if bp.get('note'): lines.append('note: ' + bp['note'].replace('\n', ' '))
    lines.append('grid:')
    lines += ['%s  %02d' % (r, i) for i, r in enumerate(rows)]
    fn = re.sub(r'[^A-Za-z0-9]+', '-', bp['name']).strip('-').lower() + '.txt'
    open(os.path.join(OUT, fn), 'w').write('\n'.join(lines) + '\n')
    print('wrote', fn)
