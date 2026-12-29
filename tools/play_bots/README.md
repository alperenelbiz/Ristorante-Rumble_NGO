# Play bots

Robots play the real macOS game so that nobody has to click through a match after every change. The scripts build a checkout as a development player, start one host and up to nine clients on this Mac over 127.0.0.1, and let bots play full matches through the keyboard and mouse input the game reads. `check.py` then compares what every computer saw and checks the rules: money, stock, orders, seats, thefts, hits, reputation, the winner, the way back to the menu.

Nothing here is part of the game. Unity never sees this folder: the bots are copied into a disposable copy of the project, and only there they are compiled.

## Run a scenario

Needs macOS, `python3` and Unity with macOS build support.

```
RR_UNITY=/path/to/Unity.app tools/play_bots/suite.sh . ~/rr-runs/today full
```

The first argument is any checkout of the game, also one of another branch, the second an empty folder outside the repository. The first build imports the whole project, later ones reuse that copy. One window opens in the background; the other players have none. Without names, `suite.sh` runs everything, which takes hours.

| Setting | Default |
|---|---|
| `RR_UNITY` | the version in `ProjectVersion.txt`, from Unity Hub's folder. Used so far: 6000.6.0f1 |
| `RR_WORK` | `~/Library/Caches/rr-play-bots`: project copy, builds, queue |
| `RR_PORT` | 17900, and up to 400 above it |
| `RR_SLOTS`, `RR_QUEUE` | inside `RR_WORK`; set them to share project copies or the queue between work folders |

Runs wait for each other, so only one match is open at a time. The scenarios use at most four players; `play.sh` takes up to ten with `GFX=0`. For one match with your own numbers use `play.sh`; the top of the file lists its options. `Set.<Asset>.<field>=value` changes any settings asset for one run.

## Scenarios of suite.sh

- **Whole match:** `full` (late join, leaving with stolen money, rejoin), `crash` (the same with kill -9 and a bad connection), `again`, `storm` (eight short matches), `economy1` to `economy3` (full length, 20 minutes each)
- **Someone goes away:** `lastquit`, `lastkill`, `hostquit`, `hostkill`, `hostleaves`, `earlyleave`, `loading`, `loading3`, `countdown`, `countdown3`, `alone` (whoever is alone in a team leaves in the countdown)
- **Day:** `walls` (tries what must not work), `poor`, `duel` (two buyers, money for one), `carrysmoke`, `carrylag`, `carry1-1` to `carry4-0` (with and without carrying)
- **Night:** `thief`, `thiefwalk`, `notices`, `lastchance`, `lastchance43` and `lastchancered` (pictures of that panel: blue side, 4:3 window, red side), `fight`, `fightlag` (100 ms ping), `fightlag2` (200 ms)
- **Menus:** `pause`, `pause2`, `settings`

`balance.sh <checkout> <outdir>` plays four days 1v1 and 2v2; `balance.py <outdir>` prints dishes and money per day.

## Play against the robots yourself

`solo.sh <checkout> <folder>` makes a folder with the game and `start.sh`. `start.sh` opens a window with real keyboard, mouse and sound, you are red, and one robot is blue; `start.sh 4` gives you a robot as teammate against two. It skips the lobby, so it tests the match and not the way into it. The folder works without the checkout and without Unity.

## Read a result

`<outdir>/<scenario>/result.txt` starts with the number of findings. A line with `BUG?` needs a look, it is not proof: the bots and the checker make mistakes too. The notes below it hold the numbers of the match. Next to it are the pictures of the window (`*.png`), what each player saw (`p0.jsonl` is the host) and the Unity logs. `config.txt` names the commit that was built.

After a change to `check.py`, run `python3 tools/play_bots/selftest.py <outdir>/full` on a run without findings: it breaks copies of the logs in ten ways and expects a finding each time.

## The real lobby

The scenarios above switch the lobby off. The scripts in `lobby/` use the real menu instead. **They sign in to the project's Unity services and create lobbies there**, called "TEST bots do not join", with anonymous test profiles.

```
tools/play_bots/lobby/build.sh . mine
tools/play_bots/lobby/run.sh s_main.py mine
```

- `s_main.py`, `s_rest.py`: list, codes, full and started lobbies, closing and crashing. They expect the main menu after a match.
- `s_room.py`, `s_menu.py`, `s_team.py`, `s_conn.py`: need the version that returns to the lobby room after a match (`feature/back-to-room`).
- `s_loop.py` (failed connections), `s_offline.py` (no internet), `s_probe.py` (what a member sees of the host), `s_clean.py` (leaves lobbies a crashed run left behind)

`BUG?` marks a finding here too. The output is in `$RR_WORK/lobby/out`; join codes and player ids are blanked in the logs when a run ends. Keep runs a minute apart, or the service answers "too many requests".

## What it can not judge

Whether the game is fun, clear or fair, how aiming feels, how it sounds, and whether people want what the bots buy at random. Bots are no measure of difficulty. Everything runs on one computer, so it says little about real networks, other machines or Windows.
