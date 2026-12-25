# Chef, trial model

A trial for stage 5, not part of the game yet.

- `chef.py` builds the model in Blender 5.3 (replace `@OUT@` with an output folder). `Chef.blend` and `Chef.fbx` are its result.
- 8,474 triangles with the toque, 8,176 with the beret. All faces are quads. Two meshes: body and hat.
- One material per team: `ToonCharacter.shader` reads colours and surface values from a 16x4 palette (`One` in `source/Editor/ChefShots.cs`).
- Unity accepts the rig as Humanoid; the game's idle, walk, run and in-air clips play on it.

## Rig and animations

`chef_mesh.py` and then `chef_anim.py` builds `ChefRig.blend` and `ChefRig.fbx`: the same mesh with its own skeleton. It replaces the Humanoid setup above.

- Move the `CTRL_` bones in Blender. Hands and feet are IK targets, elbows and knees are poles.
- Extra bones: eyelids, brows, mouth, moustache, hat, and `Prop` for carried things.
- Each hand has three fingers and a thumb with two joints each, and a `Grip` bone in the palm.
- 27 moves and two hand shapes at 60 fps, all in place (`clips.jpg`). Walk is made for 1.4 m/s, Run and its eight directions for 5 m/s, Sprint for 8 m/s, as in `PlayerSettings`.
- `source/ChefIk.cs` runs after the animation: keeps the plate level with the hands on it, sets the feet on steps, turns the head.
- `source/ChefHands.cs` puts an item in a hand (`Hold`) and closes the fingers (`hands.jpg`). `chef_anim.py` fits the finger angles to a thin (18 mm) and a thick (42 mm) handle; the script blends between them by the radius of the item. 
- `ChefHands.Carry` holds an item in front with both hands (`wide.jpg`). Give it the grip, the width and the depth: the hands open to the width, a deep item is held further from the body, and the shoulders help when the arms are too short.

  | Grip | For | Hands |
  | --- | --- | --- |
  | `Plate` | plates | fingers under, thumbs over the rim |
  | `Under` | crates, boxes | fingers under, thumbs up the sides |
  | `Handles` | pots | a fist hooked over each handle |

  Measured standing and running: hands within 1 mm for a 36 and 46 cm crate, a 60 cm box and a pot with handles 40 and 48 cm apart; 12 mm for a pot with handles 54 cm apart, which is as far as the arms go. None of them goes into the body.
- `ChefHands.Lift` takes a crate or box from the floor and `SetDown` puts it back, about one second each (`lift.jpg`). The item has to stand at `LiftPoint`, facing the chef; a few centimetres off are smoothed out. The chef has to stand still while `IsLifting` is true. `OnSetDown` says when the item is on the floor again. `PutDown` lets go at once, for example when he is hit. Pots have no lift yet.
- `Controller` in `source/Editor/ChefRigShots.cs` builds the Animator Controller: movement, plus one layer for carrying and one for work and hits, and one for each hand.

Measured in Unity, driven through the controller:

| Check | Result |
| --- | --- |
| Foot slide while it stands, forward and back at made speed | 0.1-0.2 mm per frame |
| Same, diagonal | 0.7 mm |
| Same, sideways at 5 m/s | 2.6 mm (worst frame 17 mm; the body moves 83 mm) |
| Plate tilt while running | 16.8 degrees, 0 with IK |

## Cost

40 chefs, 1080p, play mode in the Unity 6000.6 editor on an Apple M5, over an empty scene (2.1 ms):

| Version | Extra frame time |
| --- | --- |
| First version (remeshed, 960 renderers) | 12.6 ms |
| This mesh (80 renderers) | 3.3 ms |
| This mesh with animator, IK and hands | 3.8 ms |

Not done: LODs, footstep events, a test in a real build or over the network. `KnockedOut` and `Jump` go 1.5 cm into the floor. The speed test also needs the first version as `ChefOld.fbx`, which is not kept here.
