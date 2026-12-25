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
- 69 moves and two hand shapes at 60 fps, all in place (`clips.jpg`, `acts.jpg`; the list is below). Walk is made for 1.4 m/s, Run and its eight directions for 5 m/s, Sprint for 8 m/s, as in `PlayerSettings`.
- `source/ChefIk.cs` runs after the animation: keeps the plate level with the hands on it, sets the feet on steps, turns the head.
- `source/ChefHands.cs` puts an item in a hand (`Hold`) and closes the fingers (`hands.jpg`). `chef_anim.py` fits the finger angles to a thin (18 mm) and a thick (42 mm) handle; the script blends between them by the radius of the item. 
- `ChefHands.Carry` holds an item in front with both hands (`wide.jpg`). Give it the grip, the width and the depth: the hands open to the width, a deep item is held further from the body, and the shoulders help when the arms are too short.

  | Grip | For | Hands |
  | --- | --- | --- |
  | `Plate` | plates | fingers under, thumbs over the rim |
  | `Under` | crates, boxes | fingers under, thumbs up the sides |
  | `Handles` | pots | a fist hooked over each handle |

  Measured standing and running: hands within 1 mm for a 36 and 46 cm crate, a 60 cm box and a pot with handles 40 and 48 cm apart; 12 mm for a pot with handles 54 cm apart, which is as far as the arms go. None of them goes into the body.
- `ChefHands.Take` and `Put` pick an item up and put it down with both hands (`lift.jpg`). The item has to stand `ReachOf` in front of the chef; a few centimetres off are smoothed out. `OnPut` says when it stands there. `PutDown` lets go at once, for example when he is hit.

  | Grip | Floor | Counter | Oven |
  | --- | --- | --- | --- |
  | `Plate` | - | 0.50 s, may walk | 0.63 s, may walk |
  | `Under` | 1.03 s | 0.73 s | - |
  | `Handles` | 1.03 s | 0.73 s | - |

  The counter, the table and the oven shelf are 0.87 m high. Crates and pots are carried lower than that, so set `OverCounter` when the chef walks up to a counter with one: it lifts the item above the top.
- `source/ChefSeat.cs` sits him on a chair that stands back from the table, slides both in, and gets him up again.
- `source/ChefPistol.cs` draws the pistol (0.50 s), puts it away (0.50 s) and changes the magazine (1.40 s), also while running (`gun.jpg`). Shooting is possible from `OnDrawn` on, the shots are back at `OnReloaded`. `Cancel` puts everything in place at once, for example when he is knocked out.
- Aiming: `AimPitch` goes from -45 to 50 degrees, `Shoot` adds the kick on top.
- `Controller` in `source/Editor/ChefRigShots.cs` builds the Animator Controller: the whole body, then layers for work with the upper body, aiming, recoil, carrying, the money bag and each hand.

## Moves

| For | Clips |
| --- | --- |
| Moving | Idle, Fidget, Walk, Run (8 directions), Sprint, Jump, InAir, Land |
| Sneaking | CrouchIdle, Sneak, SneakBack, SneakLeft, SneakRight |
| Kitchen | Chop, Stir, Flip, Knead, Throw (burnt food), Deny (wrong dish) |
| Taking and putting | `Take` and `Put` for each cell of the table above, Carry, CarryUnder, CarryHandles |
| Night | Draw, Holster, Reload, Aim, AimUp, AimDown, Shoot, Swing, Hit, KnockedOut, GetUp, Steal, CarryBag, Deposit |
| Customers | SitDown, SitIdle, SitOrder, SitWait, SitEat, SitHappy, SitAngry, StandUp, Stomp |
| Feelings | Cheer, Dance, Clap, Wave, Sad |

`source/Editor/ChefActShots.cs` plays four short scenes through the controller: a kitchen shift, a raid, two customers and the pistol (`kitchen.jpg`, `night.jpg`, `guests.jpg`). It checks 36 times that the right clip plays.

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

These numbers are from before the last 43 moves. Two later runs shared the computer with other heavy programs (the empty scene alone took about 9 ms), so they do not replace the table: the mesh added about 7 ms, animator, IK and hands 1.3 to 2.7 ms on top. Measure again on an idle computer.

Not done: LODs, footstep events, a test in a real build or over the network. `KnockedOut` and `Jump` go 1.5 cm into the floor, `GetUp` 1 cm. The speed test also needs the first version as `ChefOld.fbx`, which is not kept here.
