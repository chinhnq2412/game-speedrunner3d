# Wiring of World.unity

For the writer of `WorldBuilder` and of the PlayMode tests. It says what the runtime classes in `Assets/Game/Scripts/Gameplay` need in the scene, what they make by themselves, and what may be read from outside. The code is the truth; when a line here differs, the code wins and this file is wrong.

Every component has one or two public methods named `Configure`, `SetData` or `SetScene` for the builder. They write the private serialized fields, so nothing needs `SerializedObject`. Call `EditorUtility.SetDirty` afterwards as usual.

## 1. Objects of the scene

```
Bootstrap            KitBootstrapper (tuning SR_KitTuning, five modules in this order, autoStart may stay on)
  Loops              LoopPlayer             Configure(mus-hall, mus-run, sfx-spin-ring-loop, sfx-tyre-roll-loop); makes its four sources itself
  Audio              AudioCueService        Configure(SR_AudioCues.asset, which SoundLibrary.Build makes from Art/Audio)
  Effects            EffectsService         no library yet
  Input              PlayerInputHub         Configure(Assets/InputSystem_Actions.inputactions)
  Interface          UiModule               Configure(Data/Text/text.json)
  Game               GameModule, RunSession on the same object
Floor                KeyFloor               builds its meshes at load
Snow                 SnowKick
Shades               FootShades
Sun                  Light (directional), AreaStreamer
Player Camera        Camera (tag MainCamera), AudioListener, UniversalAdditionalCameraData, SpeedCamera
Tavi                 TaviView
  Body               instance of char-tavi with RunnerAnimator
  Drift              instance of snow-drift-m at scale 1, no collider
  Cap                a small lump of snow, instance of snow-drift-s
  Hoop               SpinHoop
Crew                 CrewView3D
  Bax ... Asti       instances of char-crew-*, each with RunnerAnimator, in the order of crew.json
  Hoop 2, Hoop 3     SpinHoop
Klonk                KlonkView
Hall, Zone1, Plaza1, Zone2 ...  one root for the fixed scenery and the colliders of each area up to the shut gate
  Wind               below Zone4: WindView with LampFaces, made by WindMeshes; it is shown and hidden with the zone
  Presses            below Zone5: PressView with LampFaces and the shutter, made by PressMeshes
```

**Zones from 4 on.** Their danger is a `ZoneView` below the root of the zone. `GameModule.SetScene` gets the list of them, and `RunSession` treats all alike (`Prepare`, `Cut`, `Record`, `Hold`, `Present`, `TryCue`): a new danger needs a `DangerClock` in `Domain`, a `ZoneView` in `Gameplay` and its builder in `Editor`, and no new line in the session. The timing lamps of every zone are `LampFaces` with the shader `SR/Lamp`.

Every object of this table lies at the origin with no turn and scale 1, except `Sun` and `Player Camera`, whose places the code sets. The views move the children, never the roots. The order of the modules is `AudioCueService`, `EffectsService`, `PlayerInputHub`, `UiModule`, `GameModule`. There is no `LevelSession`, no `HumanoidAnimationDriver` and no Canvas in the scene file: `UiModule` builds the interface at the start.

## 2. Components and their fields

| Component | Field (type) | What belongs there | Set with |
| --- | --- | --- | --- |
| `GameModule` | `_areaFiles` (`TextAsset[11]`) | `Data/Areas/` hall, plaza, zone1 to zone9, any order | `SetData(TextAsset[] areaFiles, TextAsset[] keyFiles, TextAsset crewFile, FloorArt art, SnowTuning snowTuning)` |
| | `_keyFiles` (`TextAsset[11]`) | `Data/Keys/keys-*.json`, any order | |
| | `_crewFile` (`TextAsset`) | `Data/Crew/crew.json` | |
| | `_art` (`FloorArt`) | `Art/Materials/SR_FloorArt.asset` | |
| | `_snowTuning` (`SnowTuning`) | `Settings/SR_SnowTuning.asset` | |
| | `_session` (`RunSession`), `_floor` (`KeyFloor`), `_snow` (`SnowKick`), `_trails` (`RunnerTrails`), `_shades` (`FootShades`), `_areas` (`AreaStreamer`), `_view` (`SpeedCamera`), `_tavi` (`TaviView`), `_crew` (`CrewView3D`), `_klonk` (`KlonkView`), `_tyres` (`TyreView`), `_zones` (`ZoneView[]`), `_loops` (`LoopPlayer`) | the objects above; `_zones` holds one view for each built zone from 4 on | `SetScene`, in the order of this list |
| `RunSession` | none | | |
| `AreaStreamer` | `_sun` (`Light`) | the only light of the scene | `Configure(Light sun, Material sky, AreaRoot[] roots)` |
| | `_sky` (`Material`) | `Settings/SR_Sky.mat`, shader `SR/Sky` | |
| | `_roots` (`AreaRoot[]`: `Area` (`AreaId`), `Root` (`GameObject`)) | scenery of Hall, Zone1, Plaza1, Zone2. The code switches a root off when it lies behind the fog. **Never** list the floor, the snow or a view here | |
| `SpeedCamera` | `_camera` (`Camera`) | the camera on the same object | `Configure(Camera view, CameraTuning tuning)` |
| | `_tuning` (`CameraTuning`) | `Settings/SR_CameraTuning.asset` | |
| `TaviView` | `_body` (`RunnerAnimator`), `_drift` (`Transform`), `_cap` (`Transform`), `_hoop` (`SpinHoop`) | the children of Tavi. `_drift` and `_cap` may be missing; then the arrival has no picture of them | `Configure(RunnerAnimator body, Transform drift, Transform cap, SpinHoop hoop)` |
| `CrewView3D` | `_bodies` (`RunnerAnimator[8]`) | in the order of `crew.json`: Bax, Tabbo, Enta, Tilda, Uppa, Altie, Eski, Asti | `Configure(RunnerAnimator[] bodies, SpinHoop[] hoops)` |
| | `_hoops` (`SpinHoop[2]`) | for the co-players that train in bays 2 and 3 | |
| `RunnerAnimator` | `_gaits` (`AnimationClip[3]`) | the clips `run`, `sprint`, `bound` of `anim-sr-runner.fbx`, in this order | `Configure(AnimationClip[] gaits)` |
| `SpinHoop` | `_material` (`Material`) | `Art/Materials/SR_VertexLit.mat` | `Configure(Material material)` |
| `KlonkView` | `_solid` (`Material`) | `Art/Materials/SR_VertexLit.mat` | `Configure(Material solid, Material ring, Transform body, Transform boot, Transform key)` |
| | `_ring` (`Material`) | `Art/Materials/SR_MarkRing.mat` | |
| | `_body`, `_boot`, `_key` (`Transform`) | **leave empty in U1**: the component builds its own grey-box Klonk. A finished model fills all three later, see 5 | |

Assets that do not exist yet and that the builder makes: `Settings/SR_CameraTuning.asset` (`ScriptableObject.CreateInstance<CameraTuning>()`, keep it when it is there, a person may have turned it) and `Art/Animation/SR_Runner.controller` (section 4).

Not serialized anywhere: prices, spawns, ring sizes, times. They come from the area files and from Domain.

## 3. Runners

A runner is the imported model itself:

1. `PrefabUtility.InstantiatePrefab` of `Art/Characters/char-*.fbx`, `localScale = Vector3.one * scale` with `scale` of `Data/Art/characters.json`. The object that moves is this root; the clips move the bones below it.
2. The `Animator` that the import puts on the root gets `runtimeAnimatorController = SR_Runner.controller`, `applyRootMotion = false`. If the import made none, add one. No avatar.
3. Add `RunnerAnimator` to the same root and call `Configure`.
4. Layer `Player` for the whole tree. No collider and no Rigidbody.

`RunnerAnimator` finds its parts by name when the game starts: every renderer whose name ends with `Far` is the simple body for far co-players, all others are the full body; the skinned part `Body` has the shape keys `open` and `dizzy`, the skinned part `Scarf` has `stream`. It switches the renderers, the shadows (only Tavi casts one) and the shape keys by itself, so the scene may store any state. Prefabs for the nine runners are the builder's choice; useful names are `Prefabs/Characters/SR_Tavi.prefab` and `SR_Crew_<Name>.prefab`.

## 4. SR_Runner.controller

One controller for all nine. **It needs no transitions.** The code names the state and the length of the blend (`Animator.CrossFadeInFixedTime`) and moves the animator itself with `Animator.Update`, so that a pause, the hold of a knock-out and the lower rates of the crew are exact. The component switches the `Animator` off (`enabled = false`) for that; this is no mistake.

Parameters, all float: `Speed` (m/s), `Stride` (0 to 1, one loop of two steps, 0 = the left foot lands), `Lean` (-1 left, 1 right).

Layer 0, name `Base`, weight 1. Names of the states are exact:

| State | Motion |
| --- | --- |
| `Idle` (default state) | clip `idle` |
| `Gait` | 1D blend tree over `Speed`: `run` at 6, `sprint` at 12, `bound` at 24, automatic thresholds off. **Motion Time of the state comes from the parameter `Stride`** (`state.timeParameterActive = true`, `state.timeParameter = "Stride"`) |
| `JumpStart`, `JumpRise`, `JumpFall`, `Land` | clips `jump-start`, `jump-rise`, `jump-fall`, `land` |
| `KnockOut` | clip `knock-out` |
| `Tumble` | clip `crew-tumble` |
| `Cheer`, `Wave`, `Sit` | clips `cheer`, `crew-wave`, `sit-snow` |

Layer 1, name `Lean`, blending **Additive**, weight 0 (the code sets it): one state `Lean` with a 1D blend tree over `Lean`: `lean-left` at -1, `lean-right` at 1.

All states with speed 1 and Write Defaults on. The names are public constants of `RunnerAnimator`: `StateNames` (in the order of `RunnerPose`), `SpeedName`, `StrideName`, `LeanName`. A builder that uses them cannot misspell one.

`UNITY_PLAN.md` 3.2 names the five parameters `Speed`, `Rise`, `Grounded`, `Mode` and `Emote`. The last four are read in code now (`RunnerPoses.Of`) and are not parameters any more.

## 5. What the views make by themselves

- `SpinHoop`: the hoop of 2.4 m with rims, rungs and lamps, one mesh, one child.
- `KlonkView`: a copy of the material `SR_VertexLit` that is drawn after the snow (render queue 3060), so that snow never covers a danger; the coral ring (a flat square with the material `SR_MarkRing`), the eight warn tabs (eight renderers that share one mesh), and the grey-box Klonk (6 m, boots of 1.6 m with coral soles, wind-up key on the back) while `_body` and `_boot` are empty. A finished model has three parts: `_body` (everything but the right boot; origin on the ground below the right boot, looks along +Z), `_boot` (the right boot with its shaft, origin in the middle of the sole) and `_key` (turns about its own Z).
- `AreaStreamer`: a copy of the sky material, and from plaza 6 on a copy of the material of the horizon. Only that copy gets `_Veil` (0 to 1, the share of the fog colour); the town wears the original. From zone 7 on the renderers of the horizon are off.
- `WindView`: copies of `SR_Wind` and `SR_Gust`, so that the assets stay as they are. The blades and streamers of all fans are two meshes, one for each half of the zone, the ribbons one mesh for each column, both made by `WindMeshes` in the Editor. `LampFaces`: a copy of `SR_Lamp`.
- `PressView`: nothing. All heads, pistons and tabs are one mesh, made by `PressMeshes` in the Editor; `SR/Press` moves them by the global list `_SRHeads`. It also writes `_SRHall` and `_SRHallBays`, from which every lit shader reckons where the closed ceiling keeps the sun out (`SRSkylight` in `SRUrp.hlsl`). The hall therefore throws no shadow of its own: the shadow map ends 40 m from the camera, and the floor further on would lie in the sun.
- `TaviView`, `CrewView3D`, `SpeedCamera`, `RunSession`: nothing.

No view adds a collider. Nothing is created or destroyed after the start, with one exception: when the setting for soft snow changes, `SnowKick.Restart` runs once.

The builder still makes all fixed scenery: decks, rails, gates, the closed fence with its sign, stands with shoes, spin bays, the column and the Medal over the Bank key, the beam of the Go gate, lamps, backdrop.

## 6. Layers and colliders

| What | Layer |
| --- | --- |
| Tavi, the crew | `Player` |
| Tall fixed things that can stand between Tavi and the camera: gate posts and headers, fences A and B, the closed fence, sneaker stands, kiosk, dynamo, zone board | `CameraBlocker`, with a collider |
| Everything else: decks, rails, bay posts, props lower than 1.2 m, snow, Klonk | `Default` |
| Fans, lamps, streamers and huts beside zone 4 | `Default`, without a collider. They stand alone and far apart: a camera that a finger has turned to the side would jump forward at each of them, which is worse than a ring that passes before the picture for a moment |
| Walls of Press Hall | `CameraBlocker`, with a collider as high as the ceiling |
| Heads, pistons, gantries, lamps and the shutter of Press Hall | `Default`, without a collider. The camera passes under the heads; one that hangs between it and Tavi gives way (`PressView`) |

The rules use no collider at all: `CourseMap` holds the ground and the obstacles. The camera alone casts against `CameraBlocker` (mask in `CameraTuning`, filled by its default). The flat deck colliders of the plan are for tests and tools. Never put a deck on `CameraBlocker`.

## 7. Start, by the clock

1. `KitBootstrapper.Awake`: `GameModule.ConfigureServices` reads the area and crew files and registers `IProgressService`, `TouchControls`, `IKeyFloor`, `ISnowKick`, `ICrewDirector`, `RunSession`, `GameInput`.
2. `KitBootstrapper.Start`: `GameModule.Begin` builds floor and snow, binds the camera to the interface, hands `GameInput` to the hub and starts to load the save. `RunSession.Phase` is `Loading` and the hub is inactive.
3. Some frames later the save is there: the hub becomes active, Tavi stands at S0, `RunSession.IsRunning` is true and `GameModule.IsReady` is true. A test waits for `IsReady` with a time limit; `GameModule.Failure` holds the exception when the start failed.

The save lies in `Application.persistentDataPath/GameFactory.Saves/schema-speedrunner-progress`, slot `main`. The play-test switch (`PlayTestMode`, only in a build that holds `Assets/Game/Resources/speedrunner-playtest.txt`) has the slot `playtest` of its own and never writes `main`. **Tests set `GameModule.SaveFolder` (static) to a folder of their own before they load the scene** and back to null at the end.

## 8. Hooks for tests and the automatic player

All services: `KitBootstrapper.CurrentServices.Resolve<T>()`. Nobody needs `FindObjectOfType`.

`RunSession`:

| Member | Meaning |
| --- | --- |
| `IsRunning` | The save is loaded and the steps run |
| `Step` | Number of the last fixed step; it stands still while the game is paused |
| `Phase` | `RunPhase` as the interface sees it, `Paused` included |
| `Tavi`, `Motion` | State after the last step; the motor. A test may call `Motion.Place`; the automatic player never does |
| `Rules`, `Klonk`, `Danger`, `Course`, `Crew` | The rules, Klonk's clock, the `DangerView` of the last step, the map, the `CrewDirector` |
| `Progress` | `IProgressService`. The class behind it, `ProgressService`, also has `IsDirty` (something waits to be written) and `Writes` (writes since the start) |
| `ViewYaw` | Yaw of the camera that the stick is read against |
| `Events`, `Timeline` | `RunEvents` and `TimelineEvents` of the last step |
| `Hud`, `Result` | The last `HudModel` and `ResultModel` given to the interface |
| `Panels` | Result panels opened since the start |
| `LastKey`, `LastFoot`, `Steps` | Key and world point of Tavi's last footfall, and how many there were |
| `Stepped` (event) | Raised at the end of every fixed step, after everything has moved |
| `Command(UiCommand command, int number)` | The same as the button of the interface |
| `Manual` | True: `FixedUpdate` and `Update` do nothing; the test calls `Advance()` for one step and `Present(float dt)` for one picture |
| `OpenHall(string spawn)` | Puts Tavi at S0, S1 or S2 at once, as after a bank |

Input: `PlayerInputHub.SetOverride(new ScriptedInputSource { Program = bot })` replaces fingers and keys; **give the game its own source back with `hub.SetOverride(services.Resolve<GameInput>())`, not with null** (null would switch on the kit's own touch, which does not ask the interface). `IStepProgram.BeforeStep` runs once a fixed step before the stick is read. To test fingers, feed the `Touchscreen` device and leave the override alone.

Views: `TaviView.Position`, `TaviView.Body`; `CrewView3D.Shown` (the list the interface gets, with the places between two steps); `KlonkView.RingShown`, `KlonkView.TabsUp` (0 to 1, for a moment a little above 1 while the tabs pop up), `KlonkView.Opacity`; `SpinHoop.Open`; `SpeedCamera.Pose`, `SpeedCamera.Yaw`, `SpeedCamera.Turn` (degrees added at a knock-out), `SpeedCamera.Eye` (place of the last picture), `SpeedCamera.TryProject`; `AreaStreamer.Weight` (0 to 1 between `From` and `To`), `AreaStreamer.Softness`; `RunnerAnimator.Pose`; `SoundBoard.Last` through `RunSession.Sounds`.

Pure functions that need no scene, only the assembly: `RunnerPoses.Of`, `KnockOutFrame.Turn`, `LightMood.Mix`, `AreaStreamer.ShareAt`, `ProgressService.Copy` (worth a test by reflection: every field of `ProgressData` must arrive).

## 9. One fixed step

`RunSession.FixedUpdate`, order of `UNITY_PLAN.md` 3.2: input and `RunIntent`; Klonk's clock on Tavi's last state, then one `DangerView`; Tavi's motor with step, sparks, key and snow; the crew with its steps; contacts and `RunRules`; the timelines; answers to the events (save, crew, panels, cuts); marks to keys and snow, dwell, key envelopes; the camera numbers. `RunSession.Update` once a picture: places between the last two steps, animation, shades, light, camera, floor, snow, interface. `Time.timeScale` stays 1; a pause stops the steps, not the clock. `RunSession` has the execution order 100, so its `Update` comes after the other components.

The camera stays down in a jump, goes down with a fall into the powder at 6 m/s at most and comes up again with the throw out of it at 9 m/s at most; with Calm camera or Less motion it waits on the floor. That is a rule of `CameraRules` (`Ground`, `Deck`), tested in `CameraTests`; `SpeedCamera.Step` gives it Tavi as he is and only turns the picture to the open side. The interface gets its first model when the save is loaded, not before.

Try again and Train more: the tap starts the arrival, the picture cuts to the hall 0.12 s later. Spawns: start of the game, To the hall and Give up S0; Try again and Run again S1; Train more S2, looking at bay 1.

## 10. Shader values that the code already sends

They do nothing until the shaders read them (asked for in the hand-over of 2026-12-24), and every one of them is harmless while it is missing.

| Name | Kind | Meaning | While the shader does not read it |
| --- | --- | --- | --- |
| `_SRSoften` | global float | Share of the colour that a knock-out takes away, 0 to 0.4 | The colours stay full |
| `_Opacity` | float of `SR/VertexLit`, by property block | Klonk behind Tavi: 1 to 0.3 | His body is switched off below one half; the boot that hits always stays |
| `_Opacity` | the same, for a co-player | Between 7 and 4 m from the camera: 1 to 0 | Solid down to 4 m, then switched off |
