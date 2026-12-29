# Data formats shared by the art scripts (B1) and the floor code (B2)

B1 writes these files with the scripts in `ArtSource/blender`. B2 reads them in `Scripts/Floor` and `Scripts/EditorArt`. Source: `docs/designs/speed-runner/UNITY_PLAN.md` (PLAN) sections 3.4, 4 and 7. **[A]** marks what PLAN left open and lane A decided here. Ask lane A before you change a name, a unit or an axis. Numbers marked "start value" may be tuned by lane B without asking.

| File, below `Assets/Game/Data` | Schema | Written by | Read by |
| --- | --- | --- | --- |
| `Keys/keys-{hall,plaza,zone1 to zone9,crown}.json` | `speedrunner.keys/1` | `sr_key_layout.py` | `KeyData` (Contracts) |
| `Art/keycaps.json` | `speedrunner.keycaps/1` | `sr_keycaps.py` | `KeycapsData` (Floor) |
| `Art/legend-cells.json` | `speedrunner.legend-cells/1` | `sr_legend_atlas.py` | `LegendCellsData` (Floor) |
| `Art/sr-palette.json` | `speedrunner.palette/1` | `sr_common.py` | `PaletteData` (Floor) |
| `Art/snow-tiers.json` | `speedrunner.snow/1` | `sr_vfx_atlas.py` | `SnowTiersData` (Floor) |
| `Art/vfx-cells.json` | `speedrunner.vfx/1` | `sr_vfx_atlas.py` | `VfxCellsData` (Floor) |
| `Art/characters.json` | `speedrunner.characters/1` | the character scripts | `CharactersFile` (EditorArt), builders of lane A |
| `Art/clips.json` | `speedrunner.clips/1` | the animation scripts | `ClipsFile` (EditorArt), builders of lane A |
| `ArtSource/art-manifest.json` (below P) | | all art scripts | `Audit` (lane A) |

## 1. Rules for every file

- **`JsonUtility` reads them.** No array inside an array, no `null`, no free key names, no C# keyword as a name. Every object of a list has the same names. A missing or misspelt name is read as 0 or empty without an error, so B1 writes every name every time and B2 checks `schema` and all array lengths on load.
- UTF-8, "." as decimal point, at most 4 decimals, same bytes on a second run. Colours are `"#RRGGBB"` in sRGB; the shader converts them.
- **Unity axes** in everything that is a shape: X right, Y up, Z forward along the road, metres, left-handed. Triangles are listed **clockwise seen from outside**, which is Unity's front side. Blender is Z up and right-handed: Blender (x, y, z) becomes Unity (x, z, y), and the order of each triangle is turned round.
- **Area axes** in the key files: `m` along the road, `u` across with **plus on the left**. In the hall `m` = y and `u` = -x of the hall coordinates **[A]**, so one conversion holds for every area.

**From area to world.** PLAN 6.1 gives this to `ICourse`, but `Floor` may not reference `Domain` and `IKeyFloor.Load` gets no course. So `Keys` holds its own copy of exactly this rule **[A]**, and lane A compares the two in a test:

| Area | X | Z | Y |
| --- | --- | --- | --- |
| a zone without `ramp` | `-u` | `originZ + m` | start + climb(m) |
| zones 3 and 9, `m` up to `ramp.from` | `-u` | `originZ + m` | start + climb(m) |
| zones 3 and 9, on the ramp | `-u` | `originZ + from + (m - from) x cos 17°` | start + climb(m) + `(m - from) x sin 17°` |
| zones 3 and 9, from `ramp.to` | `-u` | `originZ + from + run + (m - to)` | start + climb(m) + `rise` |
| plazas 1 to 8 | `-u` | end of the zone before it + `m` | height of that end |
| the Crown | `-u` | `originZ + m` | height of the end of zone 9 |

"start" is the height at which the zone before it ended: 0 for zones 1 to 3, 43.271 for zones 4 to 7, 68.271 for zones 8 and 9. "climb(m)" is `climb` (zones 7 and 9), straight between its points; it is 0 without that block and slows nobody, unlike `ramp`.

`plaza.json` leaves `originZ` at 0 because the file is used eight times; the start is `originZ + length` of the zone, and with a ramp `originZ + from + run + (length - to)`. A plaza exists only when the file of its zone does.

**Zones of parts [A], order SR-40.** `parts` of zones 4 to 9 follow one another without a gap; row i of a part covers m `m[0] + 2i` to `m[0] + 2i + 2`. The letters of `rows` and the meaning of every name stand in `PartData` of `Contracts.cs`. `bends` is the centre line: keys and ground of a row are shifted by its value at the middle of the row and never turned; everything that moves follows the line itself. `u` is always measured from the axis u 0, not from the centre line. `light.turn`, `light.height` as for the old zones. Zones 4, 5, 6 and 8 are level, as zones 1 and 2 were built, although LEVEL_DESIGN.md section 2 proposes small climbs for them.

**Where a build ends [A].** `zone2.json` `closedAt`: metre of the shut fence at which the yard ends; 0 builds the whole yard with its arch, and that is the value since SR-10. `plaza.json` `go.shutFrom`: number of the first plaza whose Go gate is shut, because the zone behind it is not built; 0 since zone 9 stands, for the road is open to the Crown. Behind a shut gate there is no floor and no way on, although the files of the later zones exist.

**Wind and huts of zone 4 [A], order SR-41.** `zone4.json` `wind`: column k (from 0) covers m `from + every k` to `from + every k + length`; the rest up to the next column is a pocket without wind. All columns follow one clock: `gust` seconds of wind, then `calm` + `spin` seconds without. In `spin` the fans run up, which is the warning. `push` has one entry for each column: the sign of the `u` it blows to; its fans stand on the other side. The first `railed` columns have a railing. `huts`: middle of the floor of each snow hut, on a balcony beside the road; its doorway faces the road.

**Presses of zone 5 [A], order SR-42.** `zone5.json` `press`: pair k (from 0) covers m `from + every k` to `from + every k + length`; the rest up to the next pair is a rest without danger. Each pair has `heads` heads of equal length, one behind the other, that move together. One cycle is `open` + `shake` + `drop` + `down` seconds; one may pass in `open` and `shake`. Pair k runs `lag x k` seconds later than the first. The clock starts as Tavi crosses the Go line of the plaza before. With `shutter` a bar at m 0 stays shut for the first cycle.

**Belts of zone 6 [A], order SR-43.** `zone6.json` `belts`: each block covers m `m` to `m + length` and has as many belts side by side as the part has lanes, lane 1 on the left (hill side). Its first `slot` metres are the roller, whose top is `roller` metres high; a runner touches it within 0.7 m of the middle of the slot. One belt of a block helps and carries at `forward` m/s, all others run back at `back` m/s. `order` names the lane that helps, one entry after the other for `period` seconds each, over and over; one entry means that it never changes. The lamp of the next one blinks for the last `warn` seconds. The clock starts with Tavi's first step onto a belt. `crew.entryM`: metres of the hatches in the rests, 4.9 m to the left and to the right of the middle.

**Fall of zone 7 [A], order SR-44.** `zone7.json` `fade`: each of the `sections` covers m `from` to `to`, on the borders of the rows (even metres); the rest of the zone is solid. A section sleeps until Tavi steps on it. Its row i (from 0) falls `wait + 2i / speed` seconds after that step, and a key that Tavi has touched falls `touched` seconds after the first touch if that is earlier. All rows of a section are back `back` seconds after Tavi has solid ground under him, and at once when he returns to a beacon. The sections do not know of each other. A key that has begun to fall carries nobody, and one that rises carries again only when it is up. A head start and the free return lead into the gate of the plaza before, so that the first step is always Tavi's own.

**Bolsters of zone 8 [A], order SR-45.** `zone8.json` `swing`: each of the `groups` sweeps m `from` to `to`, on the borders of the rows, with a bolster over each m of `bolsters`; between the groups are rests. A bolster hangs on an arm of `arm` metres from a pivot `pivot` metres above the road, is `length` metres long along the road and `thick` metres thick, and swings `degrees` to each side; over and back takes `period` seconds. All bolsters of a group move as one. A group blocks the way while the middle of its bolsters is nearer than `half` metres to the middle of the road, twice in a period. The first group opens `first` seconds after the start of the clock, and each one `lag` seconds later than the one before it. A sign warns `warn` seconds before a group blocks the way. The clock starts as Tavi enters the zone and waits for nobody.

**Zone 9 [A].** `zone9.json` has the blocks of the zones before, each for its beat, and in them the same names mean the same; the numbers are its own. What is different there:
- `tyres`: no `lanes` and no `shelters`. The lanes are those of the part on which the ramp lies (5 of 5 m). `grabM` 0: no grabber, a row rolls down to the foot of the ramp. A row may be a single tyre.
- `wind.first`: seconds of calm before the first gust, 0 in zone 4.
- `beacons`: `m` of the pillars, one pair before each beat and one before the chase; `back`: m on the middle of the road at which Tavi comes back, a run-up before the pillars; `bars`: hits that he has in the zone. In a zone with beacons **every clock stands until Tavi leaves the last beacon before its danger**, and stands again after every return. The belts then wait for the first step onto them, as in zone 6.
- `chase`: from the moment in which Tavi passes m `from`, Klonk's place moves up the middle of the road from m `from - behind` on at `speed` m/s; `stride`: metres between two steps of his. A ball leaves his glove, `glove` metres above his place, each time Tavi reaches an m of `throws`; it flies for `flight` seconds in a bow that rises `arc` metres over the straight line, and lands in a ring of radius `ring`.

**The Crown [A].** `crown.json`, 24 m long, begins where zone 9 ends: no Bank key, no Go gate. m 0 is the finish. `steps`: `count` steps of `depth` and `rise` metres begin at m `steps.m`; for whoever runs they are a wall at that m. `backBarrierM` as for a plaza: over the line there is no way back. No `light`: the light of zone 9 stays.

## 2. `keys-*.json`

Class `KeyData` in `Contracts.cs`: fifteen names, frozen. All arrays have `count` entries. Counts: hall 364, zone1 296, plaza 78, zone2 675 (always the whole yard; B2 builds only up to `closedAt`, and all of it since that is 0), zone3 791, zone4 225, zone5 550, zone6 640, zone7 342, zone8 380, zone9 1,677, crown 90. `check_layout.py` tests every file it finds here.

| Name | Unit | Meaning |
| --- | --- | --- |
| `m`, `u` | m | Middle of the cap **as it is drawn**. A cap that grew at an edge has its middle 0.06 m further out **[A]** |
| `halfM`, `halfU` | m | Half size along m and along u. A step is 0.88, 0.88. Bent caps: `halfM` = half the depth towards the centre, `halfU` = half the arc length on the middle circle **[A]** |
| `kind` | | 0 step, 1 wide, 2 tall, 3 bar, 4 Go bar, 5 Bank, 6 loop, 7 rim |
| `bend` | m | 0: straight, sides parallel to m and u. Above 0: radius of the middle circle round `deck.centre`; the cap's outward side points away from that centre **[A]** |
| `glyph` | | Cell of the atlas (section 4), -1 none. The picture at rest; a threat (cell 35) is set by the code |
| `turn` | degrees | Turn of the legend on the cap, **counter-clockwise seen from above**; 0 = its top points to +m. Not relative to `bend` **[A]** |
| `tiltM`, `tiltU` | degrees | Above 0: the side at higher m, or at higher u (left), is **higher**. -0.5 to 0.5 **[A]** |
| `lift` | **m** | -0.010 to 0.008, plus is up **[A]** |

**Growing edges [A].** A side of a cap grows by 0.12 m when it lies on the outline of its deck: all four sides of an island, plaza and ramp strip, and the left and right side of the yard (its first and last row lie 1 m inside, behind the threshold). Nothing grows in the hall. In zone 3 the side at a lane seam **gives up** another 0.08 m (caps 1.68 and 2.68 m wide), which clears the 0.40 m seam. In a zone of parts the left and right side of every row grow, also where the rows are shifted or where a hole cuts one short; the near and the far side only where no ground at all lies behind that side, or two grown caps would touch where a narrow part meets a wide one; at both ends of the zone every cap grows, as in zone 3. No cap grows into a hole of zone 7; it stops 0.12 m before it. A lane seam gives up 0.08 m as in zone 3.

**Order [A].** Row after row with rising m, inside a row from left to right, that is with falling u. `KeyMap` may build its row table from this order and needs no rule of its own for the row patterns. After the rows:
- hall: the field (246), then the loop (64), the rim (48) and the alcoves (6). A circle starts at +m (towards Gate 1) and goes **clockwise seen from above**. Alcoves: left one first (dynamo, u +17.3), then the right one, each clockwise.
- plaza: the Go bar stands in its place in the last row, the Bank key is the last entry (index 77).
- zone 3: a shelter bar stands in its place in its row.

**Circles.** Loop: `bend` 20.5, halfM 1.13, halfU 0.8863. Rim: `bend` 22.875, halfM 1.005, halfU 1.3772. Alcove **[A]**: `bend` 25.1, kind 0, halfM = halfU = 0.88, at 44.67° and 44.67° ± 4.565° on both sides of +m. Loop key 1 for a check: m 27.4013, u -2.0094.

**Loop and rim letters: `turn` 0 [A]**, all tops towards Gate 1, as in the approved hall picture (`s_hub.py`, `run="north"`). `world.py` would turn them along the lap. Changing it later is a change of data only: `turn` = 90 minus the clockwise angle of the key.

Example, the first and the third key of island 1 and its early return key (not a whole file):

```json
{ "schema": "speedrunner.keys/1", "area": "zone1", "seed": 1, "count": 3,
  "m": [1.44, 1.44, 4], "u": [4.06, 0, 0], "halfM": [1.44, 1.44, 0.88], "halfU": [0.94, 0.88, 0.88],
  "kind": [2, 2, 0], "bend": [0, 0, 0], "glyph": [-1, -1, 7], "turn": [0, 0, 0],
  "tiltM": [0.2, 0, -0.35], "tiltU": [-0.1, 0.3, 0], "lift": [0.004, -0.008, 0] }
```

### Which picture, in which colour

The file holds only the cell. Colour and the look of the cap follow from this table, so no colour is stored **[A]**.

| Keys | `glyph` | Picture | Cap |
| --- | --- | --- | --- |
| Ordinary step, wide, loop, rim, alcove | 0 to 25 | cream, mixed into the top | zone colours |
| Hall, five arrows at y 4, 8, 12, 16, 20 | 26 | white | zone colours |
| Landing row of an island with `landing` "chevron" | 26 | aqua, cream outline | zone colours |
| Landing row "plain" (island 1); take-off row "plain" (island 6) | -1 | | zone colours |
| Take-off row "amber" (island 1) | 27 | ink | amber top |
| Take-off row "lip" (islands 2 to 5) | -1 | | shoulder of the far (+m) side cream. Cell 28 stays free for a trial |
| Return key with `hook` | 31 | aqua, cream outline | zone colours |
| Plaza chevron keys: rows 6, 8, 10 **counted from 1**, u centres 1, -1, -3, -5 | 26 | aqua, cream outline | hall colours |
| Go bar | 33 | aqua, cream outline | aqua top edge |
| Bank key | 32 | ink | amber top, ink band, cream shoulder |
| Yard: box line rows (m 6, 32, 58, 84) | 37 | white | zone colours |
| Yard: keeper spots and practice mark | 36 | white | zone colours |
| Shelter bars | 34 | aqua, cream outline | zone colours |
| Zones 4 and 9: first and last row of a fan column, the way `wind.push` points | 29 to the left, 30 to the right | white | zone colours |
| Crown: first row, the finish line | 27 | ink | amber top |
| Threat, at run time | 35 | white | coral top, ink edge 0.08 m |

## 3. `keycaps.json`

One template is one cap shape at one detail level. Each vertex stores a sign and an offset, so one template fits every size:

`x = signX x halfU + offX`, `y = offY`, `z = signZ x halfM + offZ`

**Local axes: +x is right (falling u), +z is forward (rising m), y 0 is the top of the cap's flat part.** `signX`, `signZ` lie in -1 to 1 and may be fractions (centre points of a bar).

| Name in `templates` | Meaning |
| --- | --- |
| `id` | `"cap"`, `"bar"`, `"gobar"`, `"bank"`, `"cap-far"`, `"bank-far"`, `"seam"` |
| `kinds` | Kinds (section 2) that use it |
| `level` | 0 near, 1 far |
| `signX`, `signZ`, `offX`, `offY`, `offZ` | One entry a vertex, metres |
| `normalX`, `normalY`, `normalZ` | Unit normal of the flat, unbent cap |
| `part` | Goes to the vertex stream: 0 skirt, 1 shoulder, 2 top, 3 dish centre, 4 seam snow |
| `tint` | Colour of the vertex: 0 skirt, 1 shoulder, 2 top, 3 dish, 4 seam snow, 5 ink **[A]** |
| `triangles` | Three vertex numbers each, clockwise from outside |

| Template | Triangles | Vertices | Built from |
| --- | --- | --- | --- |
| `cap` (kinds 0, 1, 2, 6, 7) | 80 | 81 | 16 outline points: skirt 32, shoulder 32, fan 16 round 1 centre. With 12 points the caps looked like octagons in the first captures |
| `bar` (3) | 88 | 85 | the same with 5 centre points in a row along x **[A]** |
| `gobar` (4) | 96 | 89 | the same with 9 centre points **[A]** |
| `bank` (5) | 168 | 169 | 24 sides: skirt 48, shoulder 48, ink band 48 (`part` 2, `tint` 5), fan 24. Use halfM = halfU = 2.5 |
| `cap-far` (all but 5) | 22 | 24 | 8 outline points: shoulder 16, top 6, no skirt |
| `bank-far` (5) | 22 | 24 | the same on a circle **[A]** |
| `seam` (0 to 4, 6, 7) | 12 | 12 | snow ring: outer 4 points 0.12 m outside the cap, inner 8 points 0.02 m inside it, y -0.062 |

Heights: skirt from -0.30 to -0.07; shoulder from -0.07 at the edge to 0 at 0.14 m inwards; dish centre -0.04. Corner radius 0.30 m. Triangle counts without the seam ring are test B1. The outer points of the seam ring stay where they are when a cap grew at an edge: B2 pulls them back to the cap's edge there, so no snow hangs over a gap **[A]**.

**What B2 does with a vertex, in this order [A]:**
1. stretch it with the formula above;
2. bent cap: `a = x / bend`, then `x' = (bend + z) sin a`, `z' = (bend + z) cos a - bend`; turn the normal by `a` clockwise from above; then turn the cap so that its +z points away from `deck.centre`;
3. legend coordinates for the stream: take the offset from the cap's middle in area directions (x right, z forward) and turn it by `-turn`. They are stored as "local x, local z", so the shader never needs `turn`;
4. tilt, `lift`, then the place in the world; on the ramp first turn the cap with the slope.

The seam ring gets steps 1, 2 and 4 without tilt, lift and press.

```json
{ "schema": "speedrunner.keycaps/1", "capHeight": 0.3, "cornerRadius": 0.3, "press": 0.07,
  "templates": [
    { "id": "example-one-triangle", "kinds": [0], "level": 0,
      "signX": [-1, 1, 0], "signZ": [1, 1, 0], "offX": [0.14, -0.14, 0], "offY": [0, 0, -0.04], "offZ": [-0.14, -0.14, 0],
      "normalX": [0, 0, 0], "normalY": [1, 1, 1], "normalZ": [0, 0, 0], "part": [2, 2, 3], "tint": [2, 2, 3], "triangles": [0, 1, 2] } ] }
```

## 4. `legend-cells.json` and `Art/Textures/tex-key-legends.png`

512 x 512, one channel, linear, 8 x 8 cells of 64 px. **Cell 0 is at the bottom left in Unity's UV [A]:** column = cell % 8, row = cell / 8, lower left corner = (column / 8, row / 8). In the PNG, whose first line is at the top, cell 0 therefore covers the lines 448 to 511. A picture stands upright: +U is right, +V is forward.

Distance field: value = 0.5 - d / 3.2, d = distance to the outline in glyph units, minus inside, clamped to 0 to 1.

| Name | Meaning |
| --- | --- |
| `name`, `group` | One entry a cell. Groups: `letter`, `signal`, `block`, `emblem`, `sign` |
| `metres` | Side of the **whole cell** on the key, in metres |
| `range` | Metres on the key for a change of 1.0 in value. An outline of 0.08 m ends at 0.5 - 0.08 / `range` **[A]** |

Lookup for a legend coordinate (x, z): `uv = corner + (x / metres + 0.5, z / metres + 0.5) / 8`; outside 0 to 1 inside the cell there is nothing. The middle of the cap is unit (4, 4) of the 8 x 8 grid.

| Cells | Content | `metres` | `range` |
| --- | --- | --- | --- |
| 0 to 25 | A to Z | 1.0 | 0.32 |
| 26 to 37 | chevron, chevron2, lipbar, arrow_left, arrow_right, hook, bank, go, roof, zigzag, ring, line | 1.0; **bank 2.0** (picture 1.6 m); **go 2.2 [A]** (`s_way.py` `go_mark`) | 0.32; 0.64; 0.704 |
| 38 | block: window of 15 units, drawn 1.2 m. The key shader no longer uses it: from afar a block looked like a broken key, so a picture now fades between 13 and 19 m (times its size) and the key takes a part of its colour (`_Picture` of SR/KeyCap) | 1.5 | 0.32 |
| 39 to 46 | emblems in roster order **[A]**: bax, tabbo, enta, tilda, uppa, altie, eski, asti | 1.0 | 0.32 |
| 47 to 60 | signs **[A]**: 0 to 9, then `+`, `'`, `!`, `-`. Never on a key | 1.0 | 0.32 |
| 61 to 63 | pictures of the timing lamps: tick, hourglass, cross (`SR/Lamp`). Never on a key. With them the atlas is full | 1.0 | 0.32 |

The co-player's number in `CrewView.Id` is the emblem's cell minus 39.

```json
{ "schema": "speedrunner.legend-cells/1", "texture": "tex-key-legends", "size": 512, "columns": 8, "count": 3,
  "name": ["A", "B", "C"], "group": ["letter", "letter", "letter"], "metres": [1, 1, 1], "range": [0.32, 0.32, 0.32] }
```

## 5. `sr-palette.json`

The one source of colours for Blender and C#. `groups` has ten entries, `hall` and `zone1` to `zone9`; an area uses the one named in its `palette`, so every plaza uses `hall`. Test T13 compares the ten tops. Those of zones 4 to 9 are the table in section 2 of the approved design `zones-4-9`.

| Group | `top` | `dish` | `shoulder` | `farStrip` | `snowShade` |
| --- | --- | --- | --- | --- | --- |
| hall | `#5B62B8` | `#6B72BF` | `#C0B6FC` | `#787ACC` | `#C3C4F6` |
| zone1 | `#1A78C4` | `#3186CA` | `#7ACFEB` | `#3691CF` | `#B4CAF2` |
| zone2 | `#14876B` | `#2C937A` | `#7CD8BA` | `#329E82` | `#B4CCE7` |
| zone3 | `#9A4FCB` | `#A461D0` | `#D1C1F9` | `#AA70D8` | `#C7C7F5` |
| zone4 | `#0F7D89` | `#278A95` | `#6BD3DF` | `#2A96A2` | `#B0CBEF` |
| zone5 | `#8B6A5B` | `#97796B` | `#DAC7BC` | `#A28577` | `#C9C8E8` |
| zone6 | `#C23898` | `#C84CA2` | `#EDB6DC` | `#CE5DAC` | `#CDC4EF` |
| zone7 | `#5C7390` | `#6C819B` | `#BCC9DA` | `#788CA5` | `#C2C9EE` |
| zone8 | `#617A15` | `#71872C` | `#B9D072` | `#7B9330` | `#C2CAD7` |
| zone9 | `#725DD9` | `#806DDD` | `#CAC1F6` | `#8C7AE1` | `#C5C7F5` |

`colours` is a list of `id` and `hex`: `skirt #372B8C`, `cream #FFF4DE`, `snow #F3F7FF`, `snowShade #C9CDF5`, `snowSoft #D9E2F2`, `track #9591C6`, `aqua #1FC8E3`, `amber #FFA412`, `letterLit #FFE066`, `coral #FF4F4A`, `ink #221A55`, `white #FFFFFF`, `crater #6A64B1`, `farHaze #E4EAFB`, and since SR-41 `snowGolden #F3E0DF` and `cloudGolden #F8E4CF` for the slope and the clouds beside zone 4, since SR-44 `cloudDusk #A3B2FF` for the clouds under zone 7, since SR-45 the dyes of the night `cloudNight #6A5DBC` and `townNight #6F61C6` from zone 8 on, `snowNight #6258B2` and `woodNight #8679D0` from plaza 8 on (they multiply the colour of a model). Further ones (jackets, props) may be added; none is renamed. Attention: `amber` here is `#FFA412`, not the `amber` of `kit.py`.

`lights` has one entry for each area with a `light` block (`hall` and the nine zones). Height, direction and the colour of the upper sky come from the area file. **All of this is [A], start values.**

| Name | Meaning |
| --- | --- |
| `sun`, `sunStrength` | Colour, and factor on the linear colour |
| `ambientUp`, `ambientSide`, `ambientDown` | Light without the sun on a face that looks up, sideways and down |
| `horizon`, `fog`, `fogFrom`, `fogTo` | Lower sky; fog colour; linear fog in metres from the camera |
| `skyReach` | Since SR-41: sine of the height above the horizon at which the sky has the colour of the area file, 1 = straight above. A picture of a run shows only the lowest ten degrees of the sky. 0.33 in zone 4, 1 elsewhere until each zone is built |
| `mist` | Since SR-44: exponent on the sine of the depth below the horizon with which the sky goes over into `fog`. 0.8 where snow covers it; 0.15 in zone 7, where it is a sheet of mist that hides the feet of the town |

**The rule behind the numbers, not to be broken:** on a face that looks up, `sunStrength x sin(height) x sun + ambientUp` is 1.00 ± 0.05 in every linear channel, so a key top shows the owner's colour in every light (V17). In the hall and zones 1 to 3 the sun gives 55% of the red channel; `ambientSide` is 80% and `ambientDown` 50% of `ambientUp`, in linear values. Zone 3 alone has a violet side light of its own since SR-03. In zones 4 to 9 the sun's share is smaller, because a low sun strikes the walls almost squarely: 28, 45, 11, 12, 45 and 18% (of the blue channel in zones 7 and 9), so that a wall facing the sun gets at most 1.40. `sr_common.py` checks all of it.

| Area | `sun` | `sunStrength` | `ambientUp` | `ambientSide` | `ambientDown` | `horizon` | `fog` | `fogFrom`, `fogTo` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| hall, 50° | `#FFE7C2` | 0.718 | `#B3C5DA` | `#A2B3C6` | `#8290A0` | `#D3EAFF` | `#D3E8FF` | 46, 200 |
| zone1, 35° | `#FFE7C2` | 0.959 | `#B3C5DA` | `#A2B3C6` | `#8290A0` | `#D9F1FF` | `#D3E8FF` | 42, 170 |
| zone2, 65° | `#FFEFD0` | 0.607 | `#B3C0D3` | `#A2ADBF` | `#828C9B` | `#C6E9FF` | `#CFE6FF` | 44, 175 |
| zone3, 30° | `#FFDCAE` | 1.1 | `#B3CCE3` | `#C6B6D2` | `#A690B2` | `#FFD2C6` | `#FFD8C8` | 50, 190 |
| zone4, 20° | `#FFC987` | 0.819 | `#DFEAF5` | `#CAD4DE` | `#A4ACB4` | `#FFD19A` | `#FFDDB4` | 48, 190 |
| zone5, 50° | `#FFEBC4` | 0.587 | `#C5CCE5` | `#B3B8CF` | `#9095A8` | `#6A66C4` | `#9279B6` | 50, 170 |
| zone6, 10° | `#FFB08A` | 0.633 | `#F5F7FD` | `#DEE0E5` | `#B4B6BA` | `#FFA9C6` | `#F6A9C8` | 50, 200 |
| zone7, 45° | `#C4D6FF` | 0.17 | `#F3F4F5` | `#DCDDDE` | `#B3B3B4` | `#D9C6FF` | `#8490EA` | 50, 200 |
| zone8, 85° | `#FFF2DC` | 0.452 | `#C4C8DB` | `#B1B5C6` | `#8F92A0` | `#6A4CB8` | `#5B46AE` | 50, 200 |
| zone9, 22° | `#AEB9FF` | 0.481 | `#F2F2EE` | `#DBDBD8` | `#B2B2AF` | `#553498` | `#4B369C` | 50, 200 |

Sun, horizon and fog colours are read from `s_hub.py`, `s_way.py`, `s_yard.py` and `s_hill.py`, for zones 4 to 9 from the scene scripts in `zones-4-9/source`. Three differ from the scripts: the sun of zone 5 is pale gold and not orange, so that no key looks coral, its fog lies between the indigo and the mauve of the picture, and the fog of zone 7 is the blue mist below the bridge, measured on picture 31, so that the deck lies bright over a dark drop. Zones 4 to 9 are start values until each zone is built beside its picture.

```json
{ "schema": "speedrunner.palette/1",
  "groups": [ { "id": "hall", "top": "#5B62B8", "dish": "#6B72BF", "shoulder": "#C0B6FC", "farStrip": "#787ACC", "snowShade": "#C3C4F6" } ],
  "colours": [ { "id": "skirt", "hex": "#372B8C" }, { "id": "cream", "hex": "#FFF4DE" } ],
  "lights": [ { "id": "hall", "sun": "#FFE7C2", "sunStrength": 0.718, "ambientUp": "#B3C5DA", "ambientSide": "#A2B3C6", "ambientDown": "#8290A0",
                "horizon": "#D3EAFF", "fog": "#D3E8FF", "fogFrom": 46, "fogTo": 200 } ] }
```

## 6. `snow-tiers.json`

Numbers: PLAN 4.5. **Who reads it [A]:** lane A's builder fills `Assets/Game/Settings/SnowTuning.asset` from this file through `SnowTuning.Fill(SnowTiersData)` (B2 writes both classes); at run time `SnowKick` reads only the asset. So a person can turn a value there, and the file stays the record of the design.

`sets` holds `default` (active) and `soft` (only for the comparison at Gate A). Both have the same `triggers` and `pieces`.

| Top level | Value | Meaning |
| --- | --- | --- |
| `pool`, `flakes` | 128, 24 | Kick-up pieces and flakes alive at once: 152 together. UNITY_PLAN.md 4.5 began with 64 and 24; the stronger snow of Gate A needs 128 when nine runners step together (`sr_snow_tiers.py`, `demand`) |
| `speedLow`, `speedHigh` | 6, 24 | m/s. f = clamp((v - low) / (high - low), 0, 1); every pair "Low, High" below is blended with f, counts are rounded |
| `lifeMost`, `lifeShare` | 0.7, 0.8 | No piece of a kick-up lives longer than 0.7 s, nor than 0.8 x camera distance / speed |

| In `triggers` | Unit | Meaning |
| --- | --- | --- |
| `id` | | `step-tavi`, `step-near`, `step-far`, `take-off`, `land`, `land-short`, `poof`, `poof-out`, `tumble`, `arrival-drop`, `arrival-hop`, `stomp-ring`, `stomp-cloud`, `bank`, `spin-ring`, `tyre`. The ids after `step-far` up to `bank` are the values of `SnowBurst`; `Stomp` starts both `stomp-` entries |
| `pops`, `puffsLow`, `puffsHigh`, `clodsLow`, `clodsHigh`, `streaksLow`, `streaksHigh` | pieces | Pops come from the four seams, as many from each. A streak is powder that a fast heel draws out behind itself |
| `puff`, `clod` | | `id` of the piece, empty when there is none. Pops always use `pop`, streaks `streak` |
| `within` | m | Only nearer than this to Tavi; 0 = no limit |
| `every` | s | Repeats while it lasts; 0 = once |
| `spread` | s | The pieces start evenly over this time; 0 = all at once |
| `radius`, `outward` | m, m/s | Circle they start on, and speed away from its middle |

| In `pieces` | Unit | Meaning |
| --- | --- | --- |
| `startMin`, `startMax` | m, **diameter** | Random size at the start |
| `endLow`, `endHigh` | m, diameter | Size at the end; 0 = keeps its size and shrinks away in the last 0.1 s |
| `life` | s | |
| `upMin`, `upMax`, `side` | m/s | Random speed upwards; largest random speed to each side |
| `carryMin`, `carryMax` | share | Random share of the runner's velocity over the ground |
| `gravity` | m/s² | 0 or 9.8 |
| `opacity` | | At the start, 0 to 1. Within 1.0 m of a coral mark at most 0.4 |

**`default`, triggers.** `radius` and `outward` are the prototype's values. Not in the table: streaks are 0, 3 for step-tavi, 0, 1 for step-near and 0 for all others. Twelve larger pops instead of the design's four of 0.18 to 0.30 m, and the streaks, came from the comparison with concepts 21 and 22 at Gate A.

| `id` | pops | puffs | clods | `puff`, `clod` | `within` | `every` | `spread` | `radius` | `outward` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| step-tavi | 12 | 4, 7 | 6, 9 | puff-tavi, clod-tavi | 0 | 0 | 0 | 0 | 0 |
| step-near | 0 | 2, 2 | 3, 3 | puff-near, clod-near | 12 | 0 | 0 | 0 | 0 |
| step-far | 0 | 1, 1 | 1, 1 | puff-far, clod-far | 30 | 0 | 0 | 0 | 0 |
| take-off | 0 | 6, 6 | 0 | puff-takeoff | 0 | 0 | 0 | 0.7 | 1.4 |
| land | 0 | 12, 12 | 6, 6 | puff-land, clod-burst | 0 | 0 | 0 | 0.7 | 1.4 |
| land-short | 0 | 8, 8 | 3, 3 | puff-land, clod-burst | 0 | 0 | 0 | 0.7 | 1.4 |
| poof | 0 | 16, 16 | 8, 8 | puff-deep, clod-burst | 0 | 0 | 0 | 1.1 | 1.4 |
| poof-out | 0 | 8, 8 | 0 | puff-land | 0 | 0 | 0 | 0.7 | 1.4 |
| tumble | 0 | 8, 8 | 0 | puff-land | 0 | 0 | 0 | 0.7 | 1.4 |
| arrival-drop | 0 | 8, 8 | 0 | puff-land | 0 | 0 | 0 | 0.9 | 1.4 |
| arrival-hop | 0 | 8, 8 | 4, 4 | puff-land, clod-burst | 0 | 0 | 0 | 0.8 | 1.4 |
| stomp-ring | 0 | 24, 24 | 0 | puff-deep | 0 | 0 | 0 | 3.0 | 2.6 |
| stomp-cloud | 0 | 12, 12 | 0 | puff-deep | 0 | 0 | 1.8 | 2.2 | 0.15 |
| bank | 0 | 12, 12 | 0 | puff-land | 0 | 0 | 0 | 2.2 | 1.4 |
| spin-ring | 0 | 1, 1 | 0 | puff-land | 0 | 0.25 | 0 | 0.5 | 0 |
| tyre | 0 | 1, 1 | 0 | puff-land | 30 | 0.1 | 0 | 0.5 | 0 |

The cloud of a stuck boot lasts 1.8 s in the prototype. It is made here from pieces of 0.5 s that start one after the other, so the limit of 0.7 s holds **[A]**.

**`default`, pieces**

| `id` | start | end | `life` | up | `side` | carry | `gravity` | `opacity` |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| pop | 0.26, 0.40 | 0.46, 0.66 | 0.42 | 0.9, 2.0 | 0.25 | 0.05, 0.12 | 0 | 1 |
| streak | 0.90, 1.30 | 1.70, 2.60 | 0.34 | 0.3, 0.7 | 0.5 | 0.3, 0.5 | 0 | 0.85 |
| puff-tavi | 0.32, 0.32 | 0.80, 1.00 | 0.45 | 1.5, 2.7 | 0.8 | 0.55, 0.55 | 0 | 1 |
| clod-tavi | 0.15, 0.26 | 0, 0 | 0.70 | 3.4, 5.6 | 1.8 | 0.3, 0.7 | 9.8 | 1 |
| puff-near | 0.30, 0.30 | 0.72, 0.72 | 0.42 | 1.5, 2.7 | 0.7 | 0.55, 0.55 | 0 | 1 |
| clod-near | 0.14, 0.22 | 0, 0 | 0.65 | 3.2, 4.8 | 1.5 | 0.3, 0.7 | 9.8 | 1 |
| puff-far | 0.30, 0.30 | 0.64, 0.64 | 0.40 | 1.5, 2.7 | 0 | 0.55, 0.55 | 0 | 1 |
| clod-far | 0.16, 0.16 | 0, 0 | 0.60 | 3.0, 4.0 | 1.2 | 0.45, 0.45 | 9.8 | 1 |
| puff-takeoff | 0.28, 0.28 | 0.60, 0.60 | 0.35 | 1.6, 1.6 | 0 | 0, 0 | 0 | 0.9 |
| puff-land | 0.28, 0.28 | 0.60, 0.60 | 0.40 | 1.6, 1.6 | 0 | 0, 0 | 0 | 0.9 |
| puff-deep | 0.28, 0.28 | 0.60, 0.60 | 0.50 | 1.6, 1.6 | 0 | 0, 0 | 0 | 0.9 |
| clod-burst | 0.10, 0.16 | 0, 0 | 0.60 | 2.5, 3.5 | 2.0 | 0, 0 | 9.8 | 1 |
| flake | 0.07, 0.07 | 0.07, 0.07 | 4.0 | -0.8, -0.8 | 0 | 0, 0 | 0 | 0.7 |

A flake is no kick-up: `lifeMost` and `lifeShare` do not apply to it.

**`soft`** is the same but for: step-tavi pops 4, puffs 3, 6, clods 3, 4 and no streaks; pop as in the design (start 0.18, end 0.30, life 0.30, up 1.2, side 0, carry 0.1, opacity 0.9); step-near clods 1, 1 and no streaks; step-far clods 0, 0 and `clod` empty; puff-tavi, puff-near and puff-far start 0.25, end 0.55, 0.70, life 0.35, up 1.6, 1.6, carry 0.1, 0.1; clod-tavi and clod-near start 0.10, 0.16, life 0.60, up 2.5, 3.5, carry 0.1, 0.1.

```json
{ "schema": "speedrunner.snow/1", "pool": 64, "flakes": 24, "speedLow": 6, "speedHigh": 24, "lifeMost": 0.7, "lifeShare": 0.8,
  "sets": [ { "id": "default",
    "triggers": [ { "id": "step-tavi", "pops": 12, "puffsLow": 4, "puffsHigh": 7, "clodsLow": 6, "clodsHigh": 9, "streaksLow": 0, "streaksHigh": 3, "puff": "puff-tavi", "clod": "clod-tavi",
                    "within": 0, "every": 0, "spread": 0, "radius": 0, "outward": 0 } ],
    "pieces": [ { "id": "clod-tavi", "startMin": 0.15, "startMax": 0.26, "endLow": 0, "endHigh": 0, "life": 0.7, "upMin": 3.4, "upMax": 5.6, "side": 1.8,
                  "carryMin": 0.3, "carryMax": 0.7, "gravity": 9.8, "opacity": 1 } ] } ] }
```

## 7. `vfx-cells.json`, `characters.json`, `clips.json`

- **vfx-cells:** atlas `Art/Textures/tex-vfx.png`, `columns` x `rows` cells of `cellPixels`, of which `gutterPixels` on each side stay empty. Cell 0 is the bottom left one in Unity's texture axes, then to the right and row by row upwards. `name[i]` and `tint[i]` belong to cell i: tint 0 is snow and takes the snow light, 1 takes the colour of the piece.
- **characters:** one entry a runner. `crewId` is the number in the roster, -1 for Tavi. `scale` goes on the prefab; `height`, `top`, `tagAnchor` and `chest` are metres above the soles **after** that scale, but for `top` in the import check, which divides by it. `far` 1: the file has a second mesh for far runners.
- **clips:** `firstFrame` to `lastFrame` of the only take of `file` at `framesPerSecond`. `leftStep` and `rightStep` are frames counted from `firstFrame`, -1 when the clip has no steps. `speed` is the speed in m/s the clip was made for. The step itself is decided by `StepClock` in Domain; a clip never raises it.
