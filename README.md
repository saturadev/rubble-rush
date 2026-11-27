# Rubble Rush
**[▶ Play in browser](https://saturaspace.com/play/rubble-rush/)**

Sling a wrecking ball at toy-block buildings on a floating island and knock them into the sea.

![Rubble Rush gameplay](media/gameplay.gif)

<p>
  <img src="media/still-aim.jpg" width="200" alt="Aiming at the toy tower">
  <img src="media/still-duck.jpg" width="200" alt="The rubber duck falling apart">
  <img src="media/still-boom.jpg" width="200" alt="The bomb ball going off in the castle">
  <img src="media/still-clear.jpg" width="200" alt="Stage clear with two stars">
</p>

## How to play

- **Drag** anywhere to aim: sideways to turn, further down to aim higher. A dotted arc and a ring show where the ball will hit.
- **Let go** to fire. A tiny drag cancels the shot. On a keyboard, Space fires straight ahead.
- Every stage gives you three balls: two iron balls and a **bomb** that blows up on its first hit.
- Knock blocks off their spot or into the sea. **Wreck 50%** to clear the stage; stars at 50, 75 and 95%.
- Every block is a coin, gold blocks are worth 5, and unused balls give a bonus. Your best coin total is saved.
- Eight buildings (tower, pyramid, bridge, castle, robot, lighthouse, skyline, rubber duck), then they come back in new colours.

## How to open it

1. Unity **6000.5.4f1** (Universal Render Pipeline, Input System).
2. Open the project folder, open `Assets/Scenes/Game.unity`, press Play.

Everything (island, buildings, slingshot, sea, sky, UI, sounds) is built from code at start: see `Assets/Scripts/Game.cs`
and `Assets/Scripts/Stages.cs`. Each block is a PhysX rigidbody that starts asleep, so the stacks stand until the ball hits.

## Made by SATURA FOUNDRY

Every day [SATURA FOUNDRY](https://saturaspace.com/games) reads what is trending on Poki and itch.io, and an AI agent
builds a new original game around one rising mechanic in [Satura Space](https://saturaspace.com)
([GitHub](https://github.com/saturadev/satura-space)). This one, SATURA FOUNDRY game #4, was inspired by
[Voxel Wreck on Poki](https://poki.com/en/g/voxel-wreck), the fastest-growing new game on Poki by ratings, part of a
wave of physics destruction games.

A Claude agent compared the trending lists with earlier snapshots, picked the voxel destruction mechanic, designed its
own game around it (a slingshot, toy-block buildings on a floating island, a bomb ball, stars), built it in Unity
through Satura Space, playtested every stage with an autopilot bot that reads the game state, and filmed its own
gameplay for the trailer.

More games: https://saturaspace.com/games

## Model and cost

Claude Opus 5.5, high effort, in Claude Code: about **141 active minutes**, **$14.11** at Anthropic API list prices
(37,863,235 input tokens incl. cache, 165,563 output tokens). This is an estimate at API prices.

## Credits

- Font: [Lilita One](https://fonts.google.com/specimen/Lilita+One) by Juan Montoreano, SIL Open Font License 1.1.
- Music: generated with Suno for this game (not covered by the MIT licence).
- Sound effects: synthesised in code.
- Code: written for this game; no third-party code.
- Inspired by Voxel Wreck on Poki: https://poki.com/en/g/voxel-wreck

Code and art: MIT, see [LICENSE](LICENSE).
