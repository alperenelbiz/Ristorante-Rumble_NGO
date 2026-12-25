# Chef, trial model

A trial for stage 5, not part of the game yet.

- `chef.py` builds the model in Blender 5.3 (replace `@OUT@` with an output folder). `Chef.blend` and `Chef.fbx` are its result.
- 8,474 triangles with the toque, 8,176 with the beret. All faces are quads. Two meshes: body and hat.
- One material per team: `ToonCharacter.shader` reads colours and surface values from a 16x4 palette (`One` in `source/Editor/ChefShots.cs`).
- Unity accepts the rig as Humanoid; the game's idle, walk, run and in-air clips play on it.

## Rig and animations

`chef_rig.py` builds `ChefRig.blend` and `ChefRig.fbx`: the same mesh with its own skeleton. It replaces the Humanoid setup above.

- Move the `CTRL_` bones in Blender. Hands and feet are IK targets, elbows and knees are poles.
- Extra bones: eyelids, brows, mouth, moustache, hat, and `Prop` for carried things.
- 23 clips at 60 fps, all in place (`clips.jpg`). Walk is made for 1.4 m/s, Run and its eight directions for 5 m/s, Sprint for 8 m/s, as in `PlayerSettings`.
- `source/ChefIk.cs` runs after the animation: keeps the plate level with the hands on it, sets the feet on steps, turns the head.
- `Controller` in `source/Editor/ChefRigShots.cs` builds the Animator Controller: movement, plus one layer for carrying and one for work and hits.

Measured in Unity, driven through the controller:

| Check | Result |
| --- | --- |
| Foot slide while it stands, forward and back at made speed | 0.1-0.2 mm per frame |
| Same, diagonal | 0.7 mm |
| Same, sideways at 5 m/s | 2.6 mm (worst frame 17 mm; the body moves 83 mm) |
| Plate tilt while running | 16.8 degrees, 0 with IK |

## Cost

40 chefs, 1080p, play mode in the Unity 6000.6 editor on an Apple M5, over an empty scene (1.9 ms):

| Version | Extra frame time |
| --- | --- |
| First version (remeshed, 960 renderers) | 11.8 ms |
| This mesh (80 renderers) | 2.9 ms |
| This mesh with animator and IK | 3.3 ms |

Not done: LODs, footstep events, a test in a real build or over the network. `KnockedOut` sinks 4 cm into the floor. The speed test also needs the first version as `ChefOld.fbx`, which is not kept here.
