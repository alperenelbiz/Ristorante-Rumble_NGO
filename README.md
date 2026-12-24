# 🍝 Ristorante Rumble

> *Cook, compete, and conquer.*

A multiplayer cooking and combat game inspired by Italian mafia films. Two teams run rival restaurants by day and sabotage each other by night. The game is in early development: the lobby, phase loop and basic cooking exist; serving customers and the night-time combat do not yet.

## Technologies

- Unity 6 (6000.3.9f1) with the Universal Render Pipeline
- Netcode for GameObjects 2.9.2
- Unity Lobby and Relay (`com.unity.services.multiplayer`) with anonymous sign-in
- Cinemachine, Input System, AI Navigation

**Networking model:** host mode. One player hosts, acting as server and client, and the others connect through Unity Relay with no port forwarding. There is no dedicated server build.

## What works today

- **Lobby:** create, browse, quick join, join by code and ready up, for 2 to 10 players
- **Session start:** the host allocates a Relay session and all players load into the game scene
- **Teams:** players are split automatically between two teams with separate spawn points
- **Phase loop:** day (120 s), transition and night (60 s), repeating each round, with camera and lighting changes
- **Customers:** arrive during the day, take a seat, order a random recipe, and leave when served or when their patience runs out. A bubble and the HUD show what they want and how long they wait
- **Cooking:** pick up ingredients, choose a recipe at a station, wait for it to cook, collect the dish before it burns and place it on the serving counter

## In progress

- **Economy:** a served order pays its price to the team, but there is nothing to spend money on yet
- **Recipe costs:** cooking does not use up the ingredients players carry

## Planned

- Customer orders, serving and payment
- Shop for ingredients, equipment and weapons
- Night phase combat, raids on the rival restaurant and safe defence
- Reputation and a win condition
- Fake customer sabotage
- Random events

See `Assets/PROJECT_ARCHITECTURE.md` for the game design and `Assets/Documentation/DEVELOPMENT_ROADMAP.md` for the roadmap (both in Turkish).

## Running the project

1. Open the project in Unity 6000.3.9f1.
2. Open `Assets/Scenes/MainMenu.unity` and press Play. An internet connection is needed for the Lobby and Relay services.
3. At least two players are needed to start. To test on one machine, open a second editor through **ParrelSync > Clones Manager**.
4. Create a lobby in one editor, join it from the other, ready up in both, then start the game as the host.

For single-player testing, the scenes in `Assets/Scenes/Tests/` start a host automatically.
