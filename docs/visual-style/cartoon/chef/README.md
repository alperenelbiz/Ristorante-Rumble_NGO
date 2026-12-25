# Chef, trial model

A trial for stage 5, not part of the game yet.

- `chef.py` builds the model in Blender 5.3 (replace `@OUT@` with an output folder). `Chef.blend` and `Chef.fbx` are its result.
- 8,474 triangles with the toque, 8,176 with the beret. All faces are quads. Two meshes: body and hat.
- One material per team: `ToonCharacter.shader` reads colours and surface values from a 16x4 palette (`One` in `source/Editor/ChefShots.cs`).
- Unity accepts the rig as Humanoid; the game's idle, walk, run and in-air clips play on it.

Cost of 40 animated chefs, 1080p, Unity 6000.6 editor on an Apple M5, over an empty scene (two runs):

| Version | Triangles, 40 chefs | Renderers | Extra frame time |
| --- | --- | --- | --- |
| First version (remeshed) | 1,410,760 | 960 | 7.5-7.7 ms |
| This version | 333,000 | 80 | 2.6-2.7 ms |

Not done: LODs, feet on the ground (the clips put them up to 6 cm under the floor), a test in a real build. `ChefSpeed` also needs the first version as `ChefOld.fbx`, which is not kept here.
