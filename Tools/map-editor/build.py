# build.py: makes map-editor.html, the top-down map builder, with every map in newmaps.py
# ready to open. Run it after the maps change:   python3 map-editor/build.py   (from Tools)
import json, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.dirname(HERE))
import newmaps

out = []
for m in newmaps.MAPS:
    rows = [ln.split()[0] for ln in m['grid'].strip('\n').split('\n') if ln.strip()]
    d = {k: m[k] for k in ('name', 'start', 'A', 'B', 'note', 'radius') if k in m}
    d['mode'] = m.get('mode', 'plant'); d['rows'] = rows
    out.append(d)
src = open(os.path.join(HERE, 'src.html'), encoding='utf-8').read()
data = json.dumps(out, separators=(',', ':')).replace('</', '<\\/')
open(os.path.join(HERE, 'map-editor.html'), 'w', encoding='utf-8').write(src.replace('/*MAPS*/[]', data, 1))
print('wrote map-editor.html with %d maps' % len(out))
