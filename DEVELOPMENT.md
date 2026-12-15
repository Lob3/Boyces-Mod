# Building Boyce's Mod 0.7.1

The **BoycesMod-0.7.1.zip** file is the standalone mod. [Windows setup](Installer/README.md) describes building and testing the co-op installer. The source package contains all seven baked skins and every runtime image. Rebuilding the plugin requires no Unity Editor or raw model files.

## Compile on Windows

Use PowerShell 7, Python 3.10 or later and Visual Studio Build Tools with Roslyn. Supply the installed game folder and a BepInEx 5 reference. The default build looks under Steam's usual Windows location, the game's loader folder and a local BepInEx.BaseLib 5.4.21 package. It never writes to the game folder.

From this directory, run the following commands. Adjust the two paths to match your installation.

```powershell
$game = 'C:\Program Files (x86)\Steam\steamapps\common\Risk of Rain 2'
$loader = 'C:\path\to\BepInEx\core\BepInEx.dll'
./Build.ps1 -GameDir $game -BepInEx $loader
pwsh -NoProfile -File ./Tests/Bindings.ps1 -GameDir $game -BepInEx $loader
pwsh -NoProfile -File ./Tests/Bond.ps1
pwsh -NoProfile -File ./Tests/DoubleTeam.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Water.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/NinjaMain.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/NinjaRig.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/RemoteMotion.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Agility.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/DragonRig.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Endless.ps1
pwsh -NoProfile -File ./Tests/Arceus.ps1
pwsh -NoProfile -File ./Tests/AxeJaw.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Haxorus.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Swift.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Ascent.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Meteor.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Audio.ps1
pwsh -NoProfile -File ./Tests/RayLight.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Beam.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Gallop.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Plates.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Punch.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Serpent.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Camera.ps1 -GameDir $game
pwsh -NoProfile -File ./Tests/Evolution.ps1 -GameDir $game
```

The build runs the rule tests, compiles with warnings as errors, checks resource hashes and validates the ZIP, mesh data, game addresses and available sound index. Find the plugin and local mod archive in `dist`. For a different output directory, pass the same `-OutDir` to Build, Bindings and Evolution. If you build with a .nupkg, omit the loader argument from Bindings to use the extracted reference.

Endless tests the production tier calculation from the first named segments through integer saturation and checks wave scaling and resets. Bindings validates the ambient cap, protected setters and level-up method against the installed game. Classic and Eclipse use the native ambient level calculation. Simulacrum has a separate literal ceiling and reapplies it every physics tick, so the plugin restores the wave-based level after each tick and emits a single level-up event per increase.

The Arceus and camera tests run production logic with simulated game objects. Camera tests use open and obstructed sightlines, managed rotation math and mock viewers. Evolution samples the built DLL's actual effect geometry. These checks cannot verify Unity rendering, collision in a live stage or packet delivery between machines.

The movement tests sample the supplied skeletons. AxeJaw exercises both feet at 60, 120 and 240 fps. It checks for foot sliding, toe clearance, the direction of travel, the impact frame of Dragon Tail and a turn through the 360° boundary followed by a jump and stop. The gallop checks use weighted hoof vertices. The serpent tests check launch clearance across ten starting poses, a moving entry and a falling target. They verify pose continuity between travel modes, segment lengths, lateral displacement, cadence, the bank at the crest and dive alignment. The attack tests supply simulated motors, aim, collisions and timing.

## Compatibility

The BepInEx display name is **Boyce's Mod**. The assembly and package use `BoycesMod`. The namespace, survivor identifiers and network ID `uk.boyce.ror2.skytrio` remain stable across the rename. All peers still need matching versions. The normal ZIP uses only the BepInEx build. The optional local launcher targets a separate developer installation and is unnecessary for building or playing this release.

## Code map

- `Source/RemoteMotion.cs` samples replicated body positions over three physics steps. The renderer converts that velocity to model space after applying the current facing. Player-controlled bodies and server-controlled clones on their owning machine use the motor directly. The RemoteMotion suite exercises the sampler and render dispatch with a stationary remote motor at four display rates.

- `Source/Plugin.cs` registers five independent survivor bodies and one decoy body, their lobbies, loadouts, status icons and replicated states. The bodies retain the stock survivor controller. Selection displays and gameplay models share the same renderer paths.
- `Source/SkinData.cs` reads embedded SKY1 data. `Source/DrakeRig.cs` builds weighted skinned meshes and plays clips or procedural joint motion. The inactive alternate form is ready before the reveal. `Source/Serpent.cs` bends both serpents along their spines and the six Mega streamers. `Source/Gallop.cs` solves the four legs against the moving torso.
- `Source/Balance.cs`, `Source/Skills.cs` and `Source/FlightMain.cs` cover damage, flight and shared attacks. Edit the descriptions in `Source/TextBank.cs` when tuning.
- `Source/Rayquaza.cs` selects an enemy, replicates the lock and clock, and steers the motor through the rise, dive and fly-by. The reticle and dive use one hurtbox. The pass checks relative movement and physical contact with the selected victim, then steers up to 48 m beyond it. Server damage waits until the pan ends and requires a valid crossing and a living target. The landing listener covers one descent. `Source/AscentMarker.cs` previews the target and `Source/AscentShot.cs` directs the caster's camera and removes post-camera shake during the climb. `Tests/Camera.ps1` checks mismatched 50 Hz motor and 144 Hz display updates. `Tests/Ascent.ps1` checks 30, 50, 60, 72 and 120 Hz.
- `Source/RayquazaLight.cs` builds the charge, orb, shower, dive and impact paths. `Tests/RayLight.ps1` verifies the rendered strokes and `Tests/Meteor.ps1` checks target selection, timing and server damage.
- `Source/MegaEvolution.cs` shares the start time via the networked skill state. Each client runs a local camera provider and draws the effect. The server owns the transformation and viewer protection.
- `Source/BattleBond.cs` marks the stage on the server when a player first transforms, protects the team and signals the winning caster through a hidden buff. `Source/BondShot.cs` shares that shot across peers even when the buff and skill arrive out of order. Later casts only direct cameras following the caster. Ash-Greninja appears at 2.35 seconds. The 60-second playable form begins at 3.6 seconds, with two throws and a 30-second cooldown after reversion.
- `Source/NinjaMain.cs` triggers a forward flip on jump two of three. `Source/NinjaRig.cs` animates both skins. `Source/WaterShuriken.cs` handles projectile travel and server damage. `Source/NinjaTransfer.cs` lifts the posed back mesh into the throw and regrows it after release. `Source/TorrentFX.cs` draws the spinning water and splash.
- `Source/DoubleTeam.cs` staggers ten decoys by 75 ms and restores monster targets when the shared seven-second window ends or all ten fall. `Source/DecoyShuriken.cs` selects targets on the server. Each hit credits the caster with 10% of primary damage and a 0.1 proc coefficient.
- `Source/DragonRig.cs` blends ground and flight clips, including an upright idle hover. `Source/Agility.cs` handles the dash and timed boost. Its separate 1.12× multiplier applies only while Dragonite sprints in flight.
- `Source/AxeJaw.cs` uses local velocity and changes in facing to drive the Haxorus stride, lean and tail. Each foot tracks the ground during contact. The attack poses share the skill clocks. `Source/Haxorus.cs` controls the sweep, Dance stat callback and Outrage targeting. Dragon Pulse uses the shared beam state with its own timing and colours.
- `Source/Arceus.cs` handles Judgement Day, revival eligibility, protection and animated plates. `Source/ArceusSpirit.cs` handles knockdowns. `Source/Swift.cs` steers and draws the stars. `Source/StormFX.cs` pools local effects. `Source/HyperBeamLaser.cs` positions the beam from the animated mouth after the rig has updated.

## Sound effects

The four stereo WAV files in `Audio` are embedded in both builds. To regenerate them, run `python -B Audio/render.py` with NumPy and SciPy. Normal builds use the included WAV files. No audio tools are needed at runtime.

RoR2 disables Unity audio. `Source/RayAudio.cs` reads the game's volume and focus settings, handles timing and mixes the skill voices. `Source/WaveOutput.cs` streams 48 kHz stereo PCM on the default Windows output in 10 ms blocks. The skill states start the voices and stop them on interruption. Late Dragon Ascent and Mega Evolution clients seek to the replicated time. Dragon Ascent starts the blast separately so a blocked pass stays quiet. Dedicated servers skip playback.

`Tests/Audio.ps1` captures the mix using simulated game objects and a mock output device. It checks the actual WAVs, timing, simultaneous casts, distance attenuation, pause, mute, interruption and fallback. For a listening test, try repeated primary fire, a dive through a clear target and a blocked approach. Check a second client during a shared Mega Evolution.

## Optional art workflow

The original GLBs are separate inputs. Place `haxorus.glb`, `dragonite_official.glb`, `rayquaza.glb`, `rayquaza_mega.glb`, `pokemon_x_y_-_493_arceus.glb`, `greninja_official.glb` and `ash_greninja_-_pokemon.glb` in one directory. Use NumPy and Pillow for baking and icons, plus a C++17 compiler for the portrait and cover renderer. Regenerating the standalone preview only needs the Python standard library and the included assets.

```powershell
python -B Art/bake.py "$env:USERPROFILE\Downloads" Models
python -B Art/haxorus.py "$env:USERPROFILE\Downloads\haxorus.glb"
python -B Art/greninja.py "$env:USERPROFILE\Downloads" Models --portraits
python -B Art/make_icons.py
python -B Art/make_extra_icons.py
python -B Art/make_ninja_icons.py
python -B Art/render.py Models BoycesMod.png
python -B Art/showcase.py Models Mega-Evolution.html
```

The model converter expects these specific skeletons. SKY1 stores parent-first joints, metre-scale positions, local quaternions, a PNG and a weighted mesh per surface, then motion samples. The preview shares the actual baked model files but uses a separate WebGL scene. See CREDITS.md for sources.

## In-game checks still needed

1. Start a fresh profile and check the five registration lines, portraits, display poses and skill text. Select both Dragonite specials across separate runs.
2. Check the second jump edge, hover, landing, sprint, Agility, movement items and aiming at steep angles. Check Thunder Punch beside the escape pod, against a wall and against a stun-immune target. Sweep the 4.5-second laser across cover and verify a sustained hit on a durable enemy.
3. Host with one remote player. Trigger Mega Evolution from each side near open sky and inside a cave. Verify both views return to the right player after 4.5 seconds, including after an interrupted cast. Check that another player's existing camera override is preserved.
4. Compare the same target before and after the transformation without critical hits. Compare drifting hover, banking flight, sprint and the lock-on dive. Verify 101× total damage, no repeat activation and reset on a new stage. Check the gold marker on a moving foe. Verify a straight climb, a roaring face close-up and a green dive. Check that the view stays on the selected enemy through the pass, the blast follows 0.25 seconds later and the smaller hits stay inside 6 m. Check the frontal Mega reveal and floating rainbow helix. Check collision near a wall and safe landing over a ledge. Check that only the caster gets the camera cut. Teammates and spectators following that caster should keep their normal views. Trigger Mega Evolution during the climb and verify everyone sees the transformation.
5. Check that Judgement Day leaves friends alive. Test Judgement Day with a fallen player, another player already reviving and an active ally. Confirm 17 plates and 30 seconds of protection. Test reconnection and the next stage for stale buffs or camera ownership.

6. With Haxorus, check grounded movement, repeated Tail swings, Pulse steering, the 12-second Dance buff and Outrage target changes. Test sloped terrain, distant targets, walls, a remote client and the post-frenzy cooldown.
7. In Classic, check HAHAHAHA at level 25, Endless 1 at 28 and Endless 25 at 100. Compare the level and tier across two peers before and after a stage change. Check a living enemy and a fresh spawn past 99. In Simulacrum check the wave display and objectives remain visible. Start a fresh run and confirm the normal bar returns.
8. Play Greninja on both host and client. Check sideways steps, diagonals, backward movement and direction reversals with and without Double Team. Check three jumps, a front flip only on jump two, extra item jumps and both secondary choices. Confirm ten clones arrive 75 ms apart, match sprint and movement bonuses, draw enemy fire and throw at one tenth of normal damage. Verify that targeting resumes seven seconds after the first arrival or sooner if all ten fall.
9. On both PCs watch the other survivor sprint, strafe, stop, jump and fly. Compare the host and client with Double Team clones. Trigger the first Battle Bond on the client. Verify protection, the back shuriken, the handoff at 2.35 seconds and camera restoration at 3.6 seconds on both PCs. Trigger a second Bond on the same stage and check only the caster’s view cuts. Check the team shot resets on the next stage. Confirm 60 full seconds of play, two throws and a 30-second cooldown starting on reversion.
10. Try Dragonite’s Shift while stationary, strafing, sprinting, hovering, climbing and near a wall. Check the short dash, six-second boost and upright hover. Compare ground and flying sprint speeds under the same buffs. Only the flying sprint gets the extra 12%. Watch the feet during grounded swipes and test Thunder Punch against a close enemy.
