# Movement Template (FPS / TPS)

A drop-in movement layer for Unity 6 (6000.6.8f1, URP, Input System). One kinematic motor, one camera rig that
switches between first and third person, and a greybox test arena with a station for every ability.

## Quickstart (5 minutes)

1. Open the project in Unity and let it finish importing.
2. Unity offers to build the missing pieces: choose **Build now**. You can also run
   **Tools > Movement Template > Build Everything** at any time. This creates:
   - `Profiles/Tactical.asset` and `Profiles/Arcade.asset`
   - `Player/Player.prefab` (grey box character, first-person arms, camera, touch controls)
   - `Samples/TestArena.unity`
3. Commit those generated files, so the next clone already has them.
4. Open `Samples/TestArena.unity` and press Play.

To use the player in your own scene, drag `Player/Player.prefab` in. It brings its own camera, so delete the scene's Main Camera.

## Controls

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Move / look | WASD / mouse | Left stick / right stick |
| Jump, wall-jump | Space | A |
| Sprint (hold) | Left Shift | Left stick click |
| Crouch, slide (hold) | C or Left Ctrl | B |
| Interact (ladder, let go of climb) | E | X |
| Swim up / dive | Space / Left Ctrl | A / B |
| Switch FPS / TPS | V | D-pad up |
| Shoulder swap (TPS) | Q | D-pad left |
| Debug overlay / presets | F1 / F2, F3 | |
| Release cursor | Esc | |

On phones and tablets, `TouchControls` on the Player prefab shows a floating stick on the left, drag to look on the right,
and buttons for jump, sprint, crouch, use (near ladders and climb walls), view and shoulder. Size, position and opacity are
fields on the component. Set **Show** to **Always** to try it in the editor, where the mouse acts as one finger.

Mantle and vault are automatic: move into a ledge at or below the mantle height (1.5 m by default), on the ground or mid-jump.
Holding crouch turns this off on the ground, so you can enter low tunnels.
Slide: sprint, then press crouch. Wall-run: be airborne next to a green wall while sprinting forward.

## How it is organised

| Folder | What is in it |
| --- | --- |
| `Core` | Enums, `InputFrame`, `MovementProfile` (every tunable number) |
| `Input` | `PlayerInputReader` (keyboard, mouse, gamepad), `TouchControls` (phones and tablets) |
| `Motor` | `PlayerMotor`, one small class per state in `States/`, `LedgeProbe` |
| `Camera` | `CameraRig` (FPS/TPS blend, bob, roll, FOV kick, landing dip, underwater fog) |
| `Presentation` | `CharacterPresentation`, `GreyboxAnimationDriver`, `AnimationSet` and `AnimationSetDriver`, `DebugOverlay` |
| `World` | `WallRunSurface`, `LadderVolume`, `ClimbSurface`, `WaterVolume`, `MovingPlatform`, `PushableProp` |
| `Editor` | The builder menu, and the prompt that offers to build missing files |

Data flow: input is sampled into an `InputFrame` each 60 Hz tick, the motor turns state plus frame into new state,
and the camera and character only read the result (interpolated between ticks).

## Level setup

- **Wall-run:** add `WallRunSurface` to a wall. Walls without it are never runnable.
- **Ladder:** add a trigger box with `LadderVolume`. Its **blue (forward) axis points into the wall**, and the box should touch the wall face.
- **Climbable wall:** same, with `ClimbSurface`.
- **Water:** a trigger box with `WaterVolume`. The top face is the surface.
- **Moving platform:** add `MovingPlatform`. Set Interaction to Carry (rides), Push (shoves the player) or Ignore (solid only).
- **Physics prop:** add a Rigidbody and `PushableProp`. The player can shove it by walking into it; untick Player Can Push to stop that.

## Tuning

Select `Tactical` or `Arcade` and edit it while playing, or press F2 / F3 in play mode to switch. Create more with
**Assets > Create > Movement Template > Movement Profile**. The mantle height is `mantleMaxHeight`.

## Replacing the character and animations

The grey box is a placeholder. Its front is marked by an orange nose block and an orange chest plate, plus an orange
arrow gizmo in the Scene view. For a real game:

1. Replace the contents of `Visual/Body` in the prefab with your model (keep `Visual` as the parent).
2. Create a set with **Assets > Create > Movement Template > Animation Set** and drop in your clips. States without a clip
   use the closest one that has a clip, so idle and walk are enough to start.
3. Add `AnimationSetDriver` next to the model's Animator and assign the set. No Animator Controller is needed.
4. Disable `GreyboxAnimationDriver`.
5. Replace `FpsArms` (child of the camera) with your own arms, with their own `AnimationSetDriver` and set. Update
   `Body Root` and `Arms Root` on `CharacterPresentation` if you replaced those objects.

If you prefer your own Animator Controller, skip steps 2 and 3 and read `PlayerMotor` instead (`Mode`, `Stance`,
`HorizontalSpeed`, `Grounded`, `Velocity`, `Jumped`, `Landed`, `Footstep`, `ModeChanged`).

## Stamina and other optional features

Stamina is off in v1. Sprint, climb and swim are single places in the states, so a game that wants stamina can add a
resource check there without touching the rest of the motor.

## Known limits

- First-person arms are drawn by the main camera, so they can clip into walls. A URP camera-stack overlay is the usual fix.
- Ladders are mounted from the bottom or the side, not from the top.
- Not built yet: key rebinding, a player-facing touch layout editor, a live tuning panel and automated Play Mode tests.
- Netcode: the motor reads one `InputFrame` per fixed tick, but look is applied per rendered frame and physics queries are not
  deterministic, so prediction and rollback will need tolerance and some rework.
- Single assembly (no asmdefs yet).
