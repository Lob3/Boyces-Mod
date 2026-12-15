# Boyce's Mod · Risk of Rain 2

Play as Greninja, Shiny Haxorus, Dragonite, Rayquaza or Arceus. Transform into Ash-Greninja or Mega Rayquaza during a run.

**[Download the Windows installer · All 7 mods](https://github.com/Lob3/Boyces-Mod/releases/download/v0.7.1/BoycesMod-0.7.1-Setup.exe)** · [Update an existing profile](#update-an-existing-profile) · [Controls](#controls) · [Release notes](https://github.com/Lob3/Boyces-Mod/releases/tag/v0.7.1)

## Install on Windows

For Steam players with [r2modman](https://thunderstore.io/c/riskofrain2/p/ebkr/r2modman/). Choose one installation method. Everyone in the lobby should use the same versions.

1. Finish your run, close Risk of Rain 2 and quit r2modman.
2. Download and open [BoycesMod-0.7.1-Setup.exe](https://github.com/Lob3/Boyces-Mod/releases/download/v0.7.1/BoycesMod-0.7.1-Setup.exe). It installs all seven mods offline in a new profile and leaves your old profiles intact.
3. Open r2modman and select **Risk of Rain 2 → Steam → Boyces Coop 071**. Use the exact name on the installer’s completion screen if there is a number at the end.
4. Check that **Installed** shows **7** and **BoycesMod v0.7.1**. Click **Start modded**, then join the host through Steam.

The installer is unsigned. If you prefer to copy the files yourself, extract the [full profile ZIP](https://github.com/Lob3/Boyces-Mod/releases/download/v0.7.1/BoycesMod-0.7.1-FullProfile.zip) and copy the whole `Boyces Coop 071` folder into `%APPDATA%\r2modmanPlus-local\RiskOfRain2\profiles`. If you moved your r2modman data directory, use the profiles folder there. Keep profiles separate.

## Update an existing profile

If you already have all seven mods working, you can keep your profile and settings.

1. Close the game and download [BoycesMod-0.7.1.zip](https://github.com/Lob3/Boyces-Mod/releases/download/v0.7.1/BoycesMod-0.7.1.zip). Leave it zipped.
2. In your current r2modman profile, go to **Settings → Profile → Import local mod → Select file**. Choose that ZIP.
3. Keep the same name and author as your existing entry (normally **BoycesMod** by **Unknown**). Check the version is **0.7.1** and click **Import local mod**.
4. Check **Installed** for a single enabled copy of **BoycesMod v0.7.1** alongside the six support packages. Choose **Start modded**.

## Multiplayer

Every player, including the host, needs the same game version and **Boyce’s Mod 0.7.1**. The host opens a multiplayer lobby and invites the other players. Check that everyone sees all five survivors before starting.

- **Dragon Ascent** takes over only the caster’s camera. Teammates and spectators can still watch Rayquaza in the world.
- **Mega Evolution** plays for everyone. It takes priority over a personal cutscene.
- **Battle Bond** takes everyone’s camera for the first transformation on each stage. Everyone gets protection during the 3.6-second scene. Later transformations on that stage only take over cameras following the caster.
- Remote movement animations for all five survivors now follow their synced positions, including strafing, jumping and flight.

The mod checks its version when connecting. This release has passed simulated tests. A live session between two PCs is still unverified.

## Troubleshooting

- **Missing survivors** — Check the selected profile and search `BepInEx/LogOutput.log` for `[Boyce's Mod]`. A successful load logs each survivor by name.
- **Cannot join** — Compare game and mod versions, then check for duplicates. The new mod keeps the old internal ID `uk.boyce.ror2.skytrio`. Remove the older `SkyTrio.dll` from the active profile if it is still present.
- **Uninstall** — Close the game and disable BoycesMod in the manager. For a manual install, remove only the `BepInEx/plugins/BoycesMod` folder.

## Controls

Haxorus fights on the ground and can rush airborne foes during Outrage. For Dragonite, Rayquaza and Arceus, press **Space** to jump, release it, then press it again in midair to fly. Move forward while looking up to climb or down to dive. Stop moving to hover. Press Jump again to fall, or land to end flight. These three use your current movement speed. Remapped controls work through the normal skill and jump slots.

| Survivor | Primary · left click | Secondary · right click | Utility · Shift | Special · R |
| --- | --- | --- | --- | --- |
| Dragonite | Dragon Claw | Thunder Punch | Agility | Hyper Beam or Draco Meteor |
| Rayquaza | Draco Meteor | Hyper Beam | Dragon Ascent | Mega Evolve |
| Arceus | Draco Meteor | Swift | Dash | Judgement Day |
| Shiny Haxorus | Dragon Tail | Dragon Pulse | Dragon Dance | Outrage |
| Greninja | Water Shuriken | Cut or Aerial Ace | Double Team | Battle Bond, then Super Water Shuriken |

## Greninja

Greninja and Ash-Greninja lean into turns, step sideways while aiming and shift into a backpedal when retreating. Both hands trail behind during a forward sprint. The same movement applies to Double Team clones.

**Triple jump** with three presses of Space. Greninja tucks into a front flip on the second jump. Save the third to change direction or line up a throw. Hold left-click to keep throwing Water Shuriken for 180% damage each, even while moving.

**Choose your right-click in Loadout before the run.** Cut chains close slashes for 380% damage per swing. Aerial Ace dashes up to 20 m toward the crosshair, tracking a nearby ground or flying target and striking for 600% damage. It recharges in four seconds.

**Shift launches Double Team.** Ten clones appear 75 ms apart. They match your movement speed, and each Water Shuriken they throw deals 10% of your usual damage. They draw attacks from monsters within 65 m and enemies already targeting you at any range.

You gain 50% movement speed and become untargetable for **seven seconds from the first clone** or until all ten fall. Area effects and attacks already in flight can still hit you. The base cooldown is 12 seconds.

**Press R for Battle Bond.** The camera sweeps behind Greninja as four streams of water form a spinning shuriken on his back. The vortex bursts open to reveal Ash-Greninja 2.35 seconds into the 3.6-second cutscene. You're invulnerable during the scene. When control returns, you get **60 full seconds** as Ash-Greninja. The timer appears above Special.

**Press R again to throw Super Water Shuriken.** Ash-Greninja lifts the shuriken off his back and spins it overhead. Aim during the 1.15-second windup. It turns gold and bursts once for 2,400% damage within 12 m. You get **two throws** per transformation. Unused charges expire when you revert, and the **30-second cooldown** starts then.

## Shiny Haxorus

Haxorus leans into a sprint, tucks his claws in and raises the tip of his tail. His tail follows through turns and his knees absorb landings. The new animations keep the same skill timing and controls.

- **Dragon Tail** spins through nearby enemies for 420% damage in a 4 m radius. Hold left-click to repeat.
- **Dragon Pulse** fires a piercing violet beam from the mouth for 1.2 seconds after a short charge. Aim during the six hits of 200% damage each. It recharges in four seconds.
- **Dragon Dance** doubles damage, attack speed and movement speed for 12 seconds. It recharges in 20 seconds. Reapplying refreshes the buff without stacking it.
- **Outrage** slashes continuously for 10 seconds. Each slash deals 165% damage. Aim at a visible enemy within 85 m to rush into melee range. Aim at another to switch. Haxorus also picks up nearby enemies automatically and keeps slashing when no target is available. Terrain blocks a rush. Other skills are locked until the attack ends, then the 15-second cooldown starts.

Use Shift just before R to keep all three bonuses through the full frenzy.

## Hyper Beam

Dragonite and both Rayquaza forms fire a continuous **4.5-second laser** from the mouth. Aim during the cast to sweep across enemies. The beam pierces targets and stops at terrain. A full hit delivers **23 × 200% damage** for a total of **4,600%**. Attack speed shortens the initial 0.65-second charge. The firing time stays the same.

## Dragonite

Dragonite gets an extra **12% movement speed** while sprinting in flight. Release movement to settle into a gentle, upright hover.

Hold Dragon Claw for repeated 320% close-range swipes. Thunder Punch rushes along your aim and discharges 650% damage in a small radius. It stuns susceptible targets for one second and recharges in five.

**Agility** dashes in your movement direction, or forward if you tap Shift while standing still. Aim up or down in flight to climb or dive. The dash adds about 14 m at base speed on a clear path. Movement speed then increases by 70% for six seconds, including in flight. The base cooldown is ten seconds.

Choose a special in **Loadout**. Hyper Beam recharges in 12 seconds. Draco Meteor launches a flare and strikes each active enemy across the stage for 900% damage. It recharges in 30 seconds.

## Rayquaza

**Sound effects** follow the action. Draco Meteor whistles upward and splits into a shower of impacts. Dragon Ascent has a close-up roar, a stereo flyby and a separate blast triggered by the pass. Mega Evolution ends with breaking glass and a rising chime as the emblem appears.

Adjust the game's **Master Volume** and **Sound Effects** sliders to change the level. On Windows the new effects play through the default output and respect the game's background mute setting. If the device cannot open, the skills fall back to the game's built-in sounds.

Both forms are 65% larger in play. The camera sits higher and slightly to the right. The selection screen and gameplay hitboxes keep their previous size. Gold rings, fin edges and red markings stay visible in shadow and at reduced texture quality.

Rayquaza floats in a loose S when still. Start moving and the neck leads into flight, with the rest of the body following in sequence. Mega Rayquaza's six gold streamers curl independently and trail behind in a sprint. Release movement to ease back into a slow hover.

Hold primary to cast **Draco Meteor** every 1.4 seconds. Rayquaza rears back and launches a fiery orb from the mouth. It splits overhead and rains down on every active enemy for 900% damage each. Hyper Beam recharges in six seconds.

**Dragon Ascent** is a separate move on **Shift** in both forms. Aim at a visible enemy on the ground or in the air within **97 m**. The brackets follow the main hitbox and give flying targets a little extra aiming room. When gold brackets appear, tap Shift to lock on. An empty aim costs no charge. The cooldown is five seconds.

Rayquaza raises his head first. His spine uncoils and his tail follows as he gains height. The camera stays steady through the vertical climb. He shrinks to a star, then roars into the camera. The view pulls back as a green aura wraps around him. At the fly-by, the camera stays with the enemy you selected. Rayquaza can coast up to **48 m** beyond the enemy in open space. A sphere of light expands to **24 m across**. The blast hits **a quarter-second after the pass** for **50,000% damage** to that enemy and **500% damage** to other exposed enemies within 6 m. The camera pulls back before control returns at **5.65 seconds**.

Walls and ceilings can block the approach. The dive's landing deals no fall damage. Only the player using Dragon Ascent gets the cutscene and temporary protection. Teammates and spectators keep their own view and can watch the attack in the world.

Press **R** for **Mega Evolution**. The shared 4.5-second cinematic faces Rayquaza throughout the transformation. Violet trails wrap around a white sphere. It darkens to reveal gold reflections, cracks and shatters at 2.65 seconds. The camera moves closer for the roar. A rainbow double helix rises above Mega Rayquaza, then fades out. Each viewer returns to their own camera. The run keeps moving, so living players receive temporary protection. Mega Evolution takes priority over a personal Dragon Ascent or Battle Bond camera. The game’s own scripted cameras and other mods’ overrides are left alone. Concurrent evolutions share one camera sequence, and each Rayquaza still transforms.

Mega Evolution grants **+10,000%** damage, or **101×** the normal total. It cannot stack. Dragon Ascent now deals 50,500× pre-evolution damage before other hit modifiers. The transformation ends when the body is replaced on death or stage transition.

## Arceus

Arceus walks at low speed and breaks into a four-beat gallop as you accelerate. In flight, Arceus floats with relaxed legs, even with speed items. Sprint while moving to lift the chest and stretch into a slow aerial gallop. Stop moving or release sprint to settle back into a float.

**Hold right-click for Swift.** Golden stars curve towards enemies near your aim within 100 metres. Each star deals 45% damage. The base fire interval is 1/7 second, adjusted by attack speed and simulation ticks. Left-click repeats Draco Meteor. Dash travels along your aim and recharges in three seconds.

**Press Special for Judgement Day.** The camera cuts to Arceus as 17 plates appear. A star rises, bursts and sends beams down on every hostile creature. At 3.35 seconds the beams execute enemies and revive eligible fallen teammates. The camera returns at 4.5 seconds. Living players are protected during the sequence. Arceus keeps the plates and damage protection for 30 seconds. The normal cooldown is 60 seconds.

**When downed, press Special to rise again.** Fatal combat damage leaves Arceus protected at 1 HP. Movement and other skills are locked. You get a charge if Special is empty, even during cooldown. At impact you regain full health and shields. A teammate playing Arceus can also lift you from this state with their Special.

Players, allies and neutral creatures are spared. The game handles ordinary teammate respawns. Disconnected players, pending extra lives and blocked revives are skipped. Forced deaths that bypass combat damage, scripted boss phases and stage transitions may override these effects.

## Endless difficulty

This works for every survivor. The first **HAHAHAHA** segment still covers monster levels 25–27. At level 28 the top-right bar shows **ENDLESS 1**. The gold strip fills toward the next tier, which begins at the level shown on the right. A tier lasts three monster levels. For example, level 100 starts **ENDLESS 25**. Simulacrum shows the tracker below the wave panel and can skip several tiers when a wave starts.

Enemies that use the run's monster level keep gaining their normal health and damage past level 99, or past 9,999 in Simulacrum. The mod uses the game's own difficulty curves and keeps player XP separate. Pausing the run timer pauses time-based growth. A new run resets the tracker.

The game stores the level as a floating-point number and a whole number. The counter stops at 2,147,483,520 to prevent integer overflow. At extreme levels the game can skip individual values.

## Test status

Automated checks use simulated movement, attacks and targeting. They cover transformation timing, clone behaviour, shuriken pickup and damage, flight, cameras and difficulty scaling. Live stage and multiplayer testing are still needed for 0.7.1.

All five use a standard survivor collision capsule and hurtboxes. Wings, long tails and tendrils are cosmetic. Items retain their effects, but cosmetic attachments are hidden. Visual effects for very large crowds are capped independently of the enemy list.

The cinematics include brief bright flashes and moving cameras. The separate animation previews show the intended timing and models with their own lighting and backgrounds.

See [CREDITS.md](CREDITS.md) for the seven supplied model credits.
