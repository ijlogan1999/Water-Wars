# Map Builder

`map-editor.html` is a top-down editor for the letter-drawing maps in `Tools/newmaps.py`.
Open it in any web browser (double-click the file). No install needed.

- **Open a map** loads any map from newmaps.py. **New map** starts a blank one.
- Pick a letter on the left (house, hedge, street, car, start, site...) and paint.
  Tools: Brush, Box (drag a rectangle), Line, Fill, Pick. Right-click picks up a letter.
- The right side shows live checks (the same rules `blueprint.py` uses) and walking distances
  between the starts and sites, next to the ranges seen on real tactical-shooter maps.
- **Copy out for the game** gives the map as a block for newmaps.py. Paste it to Claude in the
  project, or paste it into `MAPS` in place of the map with the same name, then run
  `python3 blueprint.py "<name>"` and `python3 maps5.py && python3 export_cs.py`.
- Climbing: `c` climb crates (1 m) are one jump up from the ground, `C` tall climb crates (2.1 m)
  one jump up from `c`, a shed (3.2 m) one more, and a hedge (4.2 m) one more (a jump is 1.1 m).
  Each step has to touch the next. `n` is a chain-link fence: see and shoot through, no way through.
- Dead ends (a yard or path with one way in and no way through) are shaded yellow and listed in
  the checks. Climb crates in the pocket count as a way out.
- Your work is kept in the browser between visits.

After maps change in newmaps.py, rebuild the editor's list of maps:
`python3 map-editor/build.py` (from Tools). Edit `src.html`, not `map-editor.html`.
