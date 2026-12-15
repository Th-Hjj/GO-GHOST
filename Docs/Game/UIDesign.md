# Override — UI design specification

**Status.** Thomas chose this direction on 2026-11-12 after his professor described the existing UI as looking like an AI-generated prototype. It replaces the whole interface style. It is built through the combat HUD and the pages below; what is not built is noted where it applies. [Art Direction](ArtDirection.md) describes the world art. Gameplay, progression, dialogue rules and all existing copy are unchanged.

**Setting keywords (Thomas):** future, cyberpunk, AI, living organism, self-control.

**Mockups.** Rows "D" on Thomas's private design canvas: <https://claude.ai/artifact/B565gHe34dQydx3cowbooc>. Board names (D1, D5a, …) below refer to it. All sizes are in the 1600×900 reference canvas the game already uses.

## Rules of the style

1. **White is you, colour is Happy.** A body part the player controls is cold white. A part owned by a rule takes its body-system colour. The head is always white and carries the drawn face. This applies to the preparation figure, the editor preview and combat.
2. **Only text the game already has.** No captions, tags, counters, fake readouts or flavour lines. Style comes from type, shape, colour and motion. New information for the player is proposed to Thomas first.
3. **The mission backgrounds stay as they are.** UI sits on black around the arena and never covers the parallax art.
4. **One voice mark.** Happy is the pink slab with seven bars. It appears wherever she speaks and nowhere else.
5. **Glitch is rare.** RGB split and slice displacement belong to the logo, YOU on the creation screen, result words and EMP events. Functional text never glitches.

## Tokens

### Colour

| Token | sRGB | Use |
|---|---|---|
| Ink | #08080A | Background |
| Surface | #15151A | Cards, option slabs, fields |
| Surface hover | #1E1E25 / #22222A | Hovered card / hovered option, tertiary buttons |
| Neutral | #2A2A31 | Dividers, stage slab, bar tracks, settled Condition card |
| Dialogue | #121217 | Happy's box |
| Text | #F4F4F0 | UI text, secondary buttons, player HP |
| Text dim | #B4B4BC | Group labels, counts |
| Disabled | #6F6F78 on #1A1A20 | Disabled controls, empty-slot numerals |
| Signal | #FF2E7E | Primary action, Happy's slab, hazard stripe, active arrow |
| Signal text | #FF5C9A | Speaker name on dark |
| Player | #DCE7ED | The character's manual body parts (unchanged Primary) |
| Arms / Legs / Spine | #35CFFF / #5CF7A2 / #E4F06B | Unchanged |
| EMP | #9B73E3 | Unchanged |
| Gunner / Swordsman, Danger | #FF9A62 / #FF6375 | Unchanged; also the mission colour of each dossier |

Text on Signal or on any body-system or Boss colour is Ink.

### Type

- **Display:** Barlow Condensed Italic, 800 and 900, uppercase. Titles, buttons, names, HP, rule actions, options.
- **Text:** JetBrains Mono, 500 and 700. Dialogue, rule conditions, the name field.
- Both are SIL OFL. They replace IBM Plex. Player names keep the runtime system CJK fallback.

| Element | Face | Size |
|---|---|---|
| Logo, result word | Display 900 | 272 logo, 340 result word (240 for CLEARED) |
| Who Are You | Display 900 | 236 |
| Screen title | Display 900 | 112 (Mission N), 118 (Target Profile), 76 (Body Configuration) |
| HUD name and HP | Display 900 | 68 |
| Section heading | Display 900 | 58 |
| Primary button | Display 900 | 54–62 |
| Secondary / tertiary button | Display 800 | 30–40 |
| Rule action | Display 900 | 32 (HUD 25) |
| Option / parameter | Display 800 | 27 / 24 |
| Group label, speaker | Display 800 | 20–22 / 26 |
| Dialogue | Text 500 | 22, so two lines fit the box |
| Rule condition | Text 500 | 18 (HUD 15) |

Match state never changes font, size, weight, spacing or wrapping (existing rule).

### Shape

- **Slab.** Every control and card is a right-leaning parallelogram. The horizontal cut is 0.21 × height, rounded to a pixel (22 on a 108 slab, 18 on 88, 12 on 52).
- **Hazard stripe.** 55° Signal/Ink bands, 14 wide on large bands and 10 on thin rules, scrolling one period every 1.2–1.4 s. The horizontal rule under a full-page heading reaches both viewport edges. The pause menu's rule spans its own button column. Reduce Flashing holds the pattern still.
- No rounded corners, outlines, drop shadows or gradients. Menus carry a 1-pixel scanline every 4 pixels at 1.8% white.

## Components

| Component | Rest | Hover | Selected / active | Disabled |
|---|---|---|---|---|
| Primary button | Signal, Ink text | Shifts 10–14 right, 112% brightness | — | #1A1A20, Disabled text |
| Secondary button | Text fill, Ink text | Same shift | — | Same |
| Tertiary button (Back, Clear, Cancel, Test Room) | #22222A, Text | Same shift | — | 35% opacity |
| Option slab | Surface; conditions in Text, actions in their system colour | #22222A, shifts 8 | Filled: Text for conditions and categories, system colour for actions; Ink text | Disabled colours |
| Parameter chip | As option, 48 high | As option | As option | — |
| Rule card | Surface; number block in the action's system colour; condition in Text; action in system colour | Shifts 12, #1E1E25, shows reorder and remove | HUD match: whole card fills with the system colour, Ink text | — |
| Empty slot | Flat #0E0E12 slab, numeral in Disabled | — | — | — |

Keyboard focus is a 4-pixel Text frame inside the slab. A parameter group waiting for a choice pulses a Signal inner frame every 1.2 s.

**Happy's box.** Dialogue fill, slab-cut, 108 high. Left block: Signal, 168 wide, seven Ink bars 8×62 leaning 12°. Bar heights follow the voice clip's short-term loudness; idle is 22%. Right: speaker name, then the sentence. Click pacing and reveal rules are unchanged.

## Motion

Built on 2026-11-14 (`DuelUI.Motion.cs`, `OvMotion` in `OverrideGraphics.cs`). The values are trial tuning.

**How a page gives way to the next.** Pages are still destroyed and rebuilt. `BuildPage` names the page it is about to build, compares it with the last one and picks one of four changes.

| Change | Used for | What happens |
|---|---|---|
| Wipe | A change of scene: title to and from the game, creation into preparation, a result into preparation or the title, preparation into the fight, the Test Room in and out | An Ink slab with a Signal leading edge and a hazard tail crosses the screen: 190 ms to cover, 30 ms held, 260 ms to open. The old page stays until it is covered. Forward runs left to right, back to the title right to left |
| Flow | Overview and rule editor; Settings and its pages over the title or the menu | The old page stays 150 ms in front while its elements step aside and fade. The new elements start 90 ms in. Between the overview and the editor the character slides, the rule and Menu stay, and the title rolls upward inside a mask |
| Open | Overview to and from Target Profile | The mission-colour field grows out of the target card's four corners in 340 ms and closes back onto the card in 300 ms |
| Cut | Everything else, including the combat HUD and Pause over a fight | As before. The page's own entrances still play |
| Hold | A fight into its result (defeat, Mission 1 and 2 cleared, the Bonus result) | Defeat stops on the lethal frame; victory slows briefly and lets the Boss land and fold before holding. See Results |

A rebuild of the same page is a refresh: nothing replays, and an entrance that is under way carries on.

| Motion | Timing |
|---|---|
| Entrance | 240 ms, quartic ease-out, 26 ms apart, from the side the element belongs to (120, 70 or 36 by size) |
| Exit | 120 ms, half the entrance distance at most |
| Hover shift | 70 ms in, 180 ms out |
| Press | Face moves back 6 and shrinks to 98.5% in 50 ms; the click brightens the fill once over 180 ms |
| Chosen option | Its colour enters from the left along the slab's slant in 170 ms |
| Rule card reorder, remove | Cards travel to their new rows in 210 ms |
| Slam-in (words, result title) | Scale 1.35 → 1 with fade, 100 ms; result title 1.5 → 1 in 280 ms |
| Glitch burst | About 0.3 s every 3.4 s: ±7 px Signal and Arms copies, one horizontal slice displaced |
| Rule preview flash | Owned part flashes white for about 0.15 s when the action fires |

The wipe runs on its own clock, advanced by at most a thirtieth of a second per frame, so a long frame under it (building a fight takes about 90 ms) delays it instead of making it jump. Whatever a wipe's callback builds goes under the wipe in the same frame. Menus use unscaled UI time. Combat HUD feedback keeps the combat clock, pause freeze and cleanup rules it has now, and gains no motion from the above. Reduce Flashing turns the wipe into a fade and removes the click brightening.

**Interface cues (the Relay set, Thomas 2026-12-08).** `Tools/make_ui_sfx.py` synthesizes seven cues into `Resources/UiSfx`: contacts and solenoids with no notes, each an edge and then a body, none with a tail. `UiHover` (22 ms, a dark tick) plays when the pointer reaches a slab button or rule card. `UiClick` (75 ms, two contacts under about 3.8 kHz over a falling knock) plays on every button. `UiSelect` (70 ms, two light contacts, the second a little higher; a rising resonant zip was tried first and was unpleasant on every choice) replaces the press on every option: categories, choices, parameters, toggles, difficulty, resolution and key rows. `UiCommit` (270 ms) plays on Confirm in the rule editor, started 45 ms before the two cards meet so its solenoid lands on the contact. `UiRemove` (95 ms, a falling zip and a release) replaces the press when a rule is removed. `UiCount` (130 ms, a knock with a short ring on A) plays on 3, 2 and 1, the same each time, with nothing at the start. `UiCleared` (760 ms, two latches and a low hum on A and E) is the `Sfx.Victory` cue. The defeat cue is unchanged. Levels are in `DuelUI.Motion.cs` (`UiCueLevels`: .28, .55, .39, .44, .38, .48) and `SfxSet.cs` (Victory .46). The script derives them by bringing the loudest 50 ms of each cue to a target: the press and the countdown at the level of the cues they replace, Commit at RuleTrigger's level, Cleared at the old victory cue's. They follow the Effects volume and play while the game is paused. No page transition has a sound of its own. This replaces the earlier hover and click and the Kenney `glass_001` countdown cue (2026-11-15).

**Tutorial pointer.** While Happy teaches, the page sits under one 48% shade and controls keep their own colours. What she names is framed by a 4-pixel Signal slab-cut opening (`SpotlightGraphic`). It opens in 180 ms when the line is heard, follows its target, travels to the next one and closes when the line ends. A line that waits for a choice keeps the frame without the shade once its text is dismissed. In the rule editor the frame goes round the sentence card alone, in the card's own slanted shape (Thomas, 2026-11-15). An upright frame round the whole side cut across the card, and a slanted one round the whole side ran beside the side slab's edge and the choices' frame and read as a drawing error. Body and Rules fit their visible contents with upright sides; individual controls follow their own cuts. Rules uses rendered glyph bounds to stay below the hazard band. Add Rule and example cards have 6-unit vertical padding, the profile and Test Room 8, other controls 14; the ring remains 4 units. The editor targets its live sentence cards rather than reconstructing their positions (Thomas, 2026-11-15).

**Picker frame motion (Thomas, 2026-11-15).** The frame, join and any extension enter together with the first option, sharing its .06 s delay, .24 s slide/fade and overshoot. Within one side, category changes resize the frame and move the join over .17 s; adding parameters moves only the lower edge over .15 s. The top corners remain fixed.

**Leftovers (Thomas, 2026-11-15, trial tuning).** Happy's box opens when there is something to say: the voice block arrives from the left in .10 s and the sentence slab opens out of it in .16 s, starting .06 s later; the words appear once the slab is most of the way open. It closes the other way in .12 s and stays up through a run of lines. A removed rule card slides 60 right and fades in .12 s, and the cards below wait for it before they travel; + Add Rule travels in front of the empty slots. The save notice is the dialogue slab, 740 by 60, with a 74-wide block on its left (Danger for a problem, Text for a recovery); it arrives from above in .24 s and leaves upward in .12 s.

**Closing side of the rule editor (2026-11-15, trial tuning).** When the open side changes, the side that closes keeps its categories, frame and choices for .12 s: they slide 60 toward their own screen edge and fade while the slab under them closes.

Not built: the hazard-rule draw-in on pages other than the results.

## Screens

**Title (D1, revised by Thomas 2026-11-14).** A dedicated outskirts landscape replaces the Mission 3 plates: one small dense distant city, dark overlapping middle-distance hills, a left foreground slope and a right rooftop. No scattered buildings outside the city cluster. Keep the sky dark, with the city bases partly hidden by terrain. The logo, hazard band and menu remain live UI, including Continue when a save exists.

**Living title (Thomas, 2026-11-14).** `Tools/cut_title_layers.py` cuts the plate into four layers that reproduce it exactly at rest: `OutskirtsSky` (sky, city and far ridges), `OutskirtsHills`, `OutskirtsSlope` and `OutskirtsRoof`. The pointer slides the nearer layers further, away from it: 3 x 1, 6 x 2 and 10 x 3 units for the hills, slope and roof at the screen edge on the 1600 x 900 frame, eased over about a quarter of a second. The sky does not move and the player rides the roof layer. Each layer continues 16 units past the frame so a shifted layer never uncovers the edge. The source plate is `Art/Title/Outskirts.png`, outside `Resources`, so it is not built into the game; rerun the script after changing it. The values are trial tuning.

The city is alive on the sky layer. Twenty-six windows, two plate pixels square on dark facade spots, switch outright and independently: lit 15 to 60 s, dark 10 to 40 s; most are cold white and a few warm. A Danger beacon on the tallest spire steps full, half and off every 3 s, and holds steady under Reduce Flashing. A faint blue swell over the painted horizon glow rises and falls about every 10 s. The values are trial tuning.

The sky carries 150 square stars, the same every launch: 1.35 units, a few 2.2, cold white at varied strength. They are densest overhead and thin out to none at the horizon and around the city; few sit behind the logo. Fourteen of the larger ones dip one or two steps for a fraction of a second, then hold for 2.5 to 9 s; Reduce Flashing stops this. The values are trial tuning.

Two searchlights rise from rooftops in the city. Each is a nearly parallel shaft with no outline: a bright core that spreads into nothing at the sides, strongest at the lamp and gone before its end, 300 and 230 units long. A small glow and a hard point mark each lamp. They swing smoothly by 12 and 14 degrees over 13.5 and 17.5 s and sometimes cross. Mist lies between the layers instead of floating in the sky: one sheet behind the middle hills and a fainter one behind the near slope, each rising about 50 plate pixels above its ridge line, strongest toward the city, with slow noise drifting through it. Both sheets take part in the parallax (1.5 x 0.5 and 4.5 x 1.5 units). Light and mist add to what is behind them through `Resources/TitleLight.shader`; the mist maps come from the cutting script. Solid things stay hard-edged; light and mist are soft. The values are trial tuning.

One aircraft at a time crosses behind the landscape and the player: a steady cold-white point 1.5 units square with a double strobe every 1.4 s. It takes one of three straight routes: in to the city from the right (40 s), out of the city climbing to the right (46 s), or a higher, fainter crossing that ends behind the logo (58 s). The first appears 7 to 14 s after the title opens and later ones 40 to 90 s apart; each fades in and out at the ends of its route. Reduce Flashing keeps only the steady point. It makes no sound: it is too far away (Thomas, 2026-11-14). The values are trial tuning.

The revolver's core is the one thing on the player that moves. Over about 4.2 s the core block goes from a cool grey, as if nearly out, to its full ice blue; its halo swells from 12% to full strength and from 0.92 to 1.22 of its size; and a faint ice-blue light on the air beside the gun rises from nothing to 13%. Thomas asked for the grey low point after the first, narrower swing was too easy to miss. The body stays still. The values are trial tuning.

**Opening (Thomas, 2026-11-14; school splash added 2026-11-30).** Once per launch the title opens with a silent 2.6 s pure-black (`#000000`) school splash before the rooftop lights up; returning from a mission uses the wipe and does not replay either. It waits in the dark until the launch's first frames run evenly, and after the flashing-lights notice on a first install. The splash pairs `USC Games` (`440×76`, `Resources/Title/SplashUscGames.png`) and `Berklee College of Music` (`406×110`, `Resources/Title/SplashBerklee.png`) side by side around a `2×92` hairline with `76`-unit (`1×`) clear space each side (`1000`-unit centered lockup): dark hold `0–0.20 s`, smooth fade-in `0.20–0.70 s`, hold `0.70–2.00 s`, smooth fade-out `2.00–2.50 s`, and a `0.10 s` dark beat into `t = 0` of the rooftop opening below. Clicking or pressing a key during the splash skips cleanly to `t = 0` of the rooftop opening; a second press skips to the logo beat. Unity's built-in splash screen is disabled in `ProjectSettings.asset`.

| Seconds | What happens |
|---|---|
| 0 to 0.4 | Black, scanlines only |
| 0.4 to 1.0 | The core lights in one even rise |
| 0.5 to 1.5 | The figure and the roof under it rise together, on one curve, to full |
| 1.6 to 2.6 | The sky, hills and near mist rise; the stars come out in three bands from the top; the city is a dark skyline |
| 2.6 to 3.05 | Four building groups light outright, the ends first |
| 3.05 on | Windows appear one by one; the horizon glow and the far mist rise until 3.8 |
| 3.6 | The tower lights last |
| 3.7 to 4.4 | The lamps come on and the shafts climb; the beacon first shows at 3.75 |
| 4.2 | The logo slams in (1.35 to 1 in 100 ms); the hazard band and the menu follow in their usual order |
| 5.0 | The opening ends: the parallax answers the pointer and the core takes up its breath from the bright point |

Large things rise smoothly; only small lights (stars, building groups, windows) switch in steps. A stepped core read as dropped frames, and a roof lit later than the figure read as a missed beat (Thomas, 2026-11-14). Throughout, the view pulls back from 108% to full size and the nearer layers settle from lower down. Until the logo lands nothing on the menu can be pressed; any key or click jumps to the logo beat. No aircraft flies before the end. Under Reduce Flashing the whole picture fades in over one second with no steps, pull-back or slam. `OutskirtsCityDark` is the unlit skyline the cutting script bakes from the plate; it covers the painted city until each group lights. The values are trial tuning.

**Title music (2026-12-08).** Efe Inan’s title theme loops from the logo beat at 4.2 s into the rooftop opening, or 1.0 s with Reduce Flashing. Skipping to the logo triggers the same entrance. At normal Music volume, wind settles to 16% of its opening level and city hum to 10% underneath the music. The Music slider controls the theme and Effects controls the ambience. Credits entered from Finished play a slower variation of the title theme under Happy and fade the music over the last 1.6 seconds. Credits opened from the title play the rooftop wind and hum at their usual ambience levels. In both cases the full title theme starts as the logo lands. The post-victory mix awaits listening review.

**Title effects (Thomas, 2026-11-14).** `Tools/make_title_sfx.py` synthesizes everything into `Resources/TitleSfx`. Two loops play only on the title and follow the Effects volume: wind over the roof (12 s, level 0.30) and the city's low hum (8 s, level 0.22). They fade over 0.7 s when the title is left or entered. In the opening the wind comes in first and the hum rises with the city. Each building group lights with a relay knock and a short note, a step higher each time, the tower highest (level 0.34). The logo lands with three short pieces of broken grit, kept below about 2 kHz (level 0.6). The core lights in silence: a rising tone was tried and removed. The logo has no hard edge or thump: only its broken tail was kept, then darkened. The aircraft is silent. Skipping to the logo also plays its glitch. Reduce Flashing omits the opening’s one-shot effects. The values are trial tuning.

Nothing on the title carries text or passes in front of the logo and menu.

**GHOST title projection (2026-12-08).** Once the title logo lands, including on first launch, the last T’s top stroke and the space above it use the animated blue pointer. A left click toggles the existing scan-lined figure. The cursor stays blue across a click and returns to normal on exit. The figure keeps its state when the pointer leaves or Settings closes. Each fresh title visit and the end of the credits start with the figure hidden. Reduce Flashing uses a static cursor and a softer reveal and hide.

One player stands on the right roof with their back to the camera, looking toward the city. Preserve the round head, cold-white simple body and electromagnetic revolver's silhouette and ice-blue core. Build the shoulders, straight planted legs, relaxed arms and weapon perspective for this rear view; do not reuse the side-on combat pose or show the drawn face on the back of the head. Thomas accepted the rear pose but requested the game's blocky limbs: use straight-sided, constant-width segments and a straight torso, without prominent round joint discs or an anatomical waist. Each arm and leg is one complete rigid rectangular block, with no elbow/knee segmentation or separate hand/finger shapes. Perspective moves the attachment points; it must not shear the limb rectangles or their end caps. Keep every end perpendicular to its long sides, with no foot clipping or ground-alignment treatment. Draw the title body blocks as opaque rectangles without a stretched transparent border, keeping their edges crisp at the approved dimensions. The arm end directly overlaps the revolver grip. The torso is also one regular rectangle with flat edges and no raised side-plane corners. Preserve the approved short neck, head proportions and stance; only flatten the torso edges. Both feet stand on the roof surface inside the rear rim, not on its bright edge. Bring the legs only slightly inward. Shoulder and hip axes and foot placement follow the roof rising toward screen-right; the torso remains upright. Use near/far limb overlap and attachment placement to establish the oblique rear view. The city, roof and player share a bottom-aligned frame that scales uniformly to fill the display. `Art/Title/Outskirts.png` contains only the environment and is the source plate; `DuelUI.Title.cs` builds the cover figure separately. This supersedes the unbuilt fight on the logo and leaves mission backgrounds unchanged.

**Online (Thomas, 2026-11-18; shelved the same day).** An online 1v1 with two modes, Duel and Hijack, was designed and its first stage built, then removed: he decided it was not needed. Nothing online is in the game and the title menu is unchanged. The page designs stay as row O on the canvas: the title entry, the Online page, the Room with mode and map, both preparation pages, the injected rules, the versus card, the fight, the result and three colours for the other player. One finding from the removed build holds for any row of slabs: boxes 12 apart stand a further cut apart to the eye, so slabs meant to read 12 apart have boxes that touch at 58 high and overlap by 4 at 76 high.

**Difficulty.** New Game presents Easy, Normal and Hard on one row with Normal selected. A smaller Tutorial On / Off row sits below the cards, aligned with Continue on the left. The selected option uses the same light fill as the selected difficulty. Each New Game starts with Tutorial On. Continue applies both choices and opens character creation. Back returns to the previous screen with the existing save intact. Title Settings can edit the saved run. During a run the same Settings row allows changes between attempts, including on defeat. It displays the current value as plain text throughout a fight, its countdown, phase changes, victory presentation and the Test Room. Retry takes the selected difficulty into the new attempt.

**Who Are You (D4).** This is the first time the player hears the voice. WHO, ARE and YOU slam in on the spoken words; YOU is Signal with one glitch. The voice slab sits above them with no name. The head is 440 across, with no ring round it. The cursor is a ring the size of the brush. Clear sits to the right; the name field and Upload sit under the head. A ghost face (two eyes, then a smile) loops inside the head with a travelling Signal-pink brush ring, and an unboxed display-italic `DRAW HERE` prompt (`Text`, 28 pt, gentle 1.6 s breathing pulse — steady under Reduce Flashing) sits inside the lower interior of the head until the player's first stroke, fading out over .18 s (Thomas, 2026-11-30). Clear on an untouched canvas lets the demonstration continue. After the first stroke, Clear leaves the head blank.

**Uploading (D4b).** A scan of about 2.4 s. A bright Signal line with a fading wake sweeps down the drawn face and back up, then the head flashes Signal once (no flash with Reduce Flashing). Upload turns into the Uploading bar with its percentage. Back and Clear dim. Pending audio can extend the wait at 99%. Voice requests load in batches of up to twelve. A stalled request with no progress for 30 s during Upload returns control to the player for a retry.

**Mission overview (D2).** Left: the actual side-view combat character, facing right, on a stage slab. It is assembled from the player's own parts, sizes and resting pose, never redrawn (Thomas, 2026-11-12). Centre: Rules and its count, the rule cards, then **+ Add Rule occupying the first empty slot**, then the remaining empty slots; five slots are always visible. Right: Target Profile card in the mission colour with the target facing left, Test Room, and Start Mission bottom right. Happy's box bottom left. Hovering a rule shows its controls and highlights the body region it uses.

**Rule editor (D5a, D5b).** Title Body Configuration. Two cards at the top form the sentence: Condition on the left, Action on the right, an arrow between them. The character stands at the overview's size, always faces right and does not move while a rule is written. Body and revolver together sit midway between the two side slabs, so the body is 54 units left of the page's centre; a 300-unit floor slab is centred under the feet and ends short of both slabs; its top edge lies on the side slabs' bottom edge, 22 units above Happy's box. The side slab's coloured inner edge is 5 units wide, so the Signal frame is the one accent on that side. **Both sides share one layout (Thomas, 2026-11-14)**, read in the order it is used: a column of categories (148 wide; Body / Weapon / Enemy, and Weapon / Movement / Dodge in their body colours), a level 22-unit Signal join from the open category to a Signal frame, the open category's choices in one column inside that frame (325 wide, 56 high, 28-point, 10 units clear of the frame line), and the parameter row as the frame's last row. The frame starts 32 units under the sentence card. When the open category sits lower than the frame's last row, the frame's left edge carries on down its slant to meet the join. Every row starts 13.7 units further left than the row above it, which is the slabs' own slant, so the columns and the frame are parallelograms parallel to each slab's edge and the frame keeps one clearance all the way round. **Each side is one figure on two guide lines:** the category column's left edge continues the sentence card's left edge and the frame's right edge continues the card's right edge, so the list is exactly as wide as the card and sits under it to the eye. The card leans by the same slant as the rows (108 x 12/56). On the left the lowest of the three categories touches the 56 page margin, which puts the Condition card at 104; on the right the Action card touches the 1544 margin and the list runs left under it. The arrow stands midway between the two cards. Parameter chips are as wide as their words need and one row shares one type size, 22-point or smaller if the longest word needs it. Resting categories, choices and chips on the side slab are filled a clear step lighter than the slab (SurfaceHover), with no outline. Six rows fit: five choices and their parameters, or six choices; four categories fit a side. **Motion (Thomas, 2026-11-14, trial tuning):** entering the editor, the slab opens from its edge (.24 s, 22 units past and back), the two cards arrive from their sides over 420 units and the choices follow in turn, each running about a tenth past its place and settling; the character slides in from the overview. Changing sides closes one slab onto its edge (.14 s) and opens the other .1 s later, with the new choices arriving in turn. Picking an action raises new words into the card and opens the parameter row downward. Previews of what an option does are designed separately and are not part of this page's motion. On Confirm the open side's choices, slab and coloured edge fade together during the .1 s pullback. The cards then meet edge to edge at .26 s and the arrow fades behind them. The central figure holds its pose and colours throughout. At .56 s the rule is installed and the figure slides to the overview, blending into its equipped colours. As they meet, the two cards alone whiten (to 50% over .07 s) and cool over .3 s; the page is not flashed (Thomas, 2026-11-14: the full-screen white was too bright and too abrupt). Reduce Flashing removes the whitening. Only the active side shows its choices:

1. **Condition step.** Categories and their conditions appear under the Condition card. The right side is empty.
2. **Action step.** The condition choices close. Action groups appear under the Action card. Hovering an action highlights its body region.

- Parameters open directly under the chosen option.
- Completing one side moves to the other if it is still empty. Clicking a card returns to that side. Either side may be chosen first. An empty card on the other side uses TextDim. Happy's footer closes when there is no dialogue or option description to display.
- Card states: empty and inactive is Surface with Disabled text; active is filled (Text for Condition, system colour for Action); filled and inactive is Neutral.
- The arrow is #3A3A44 until the condition is complete, then Signal and moving.
- Happy's box reads the hovered option or parameter chip's description (parameter hover added 2026-11-30). Cancel and Confirm sit bottom right; Confirm is disabled until the rule is complete.
- Entering the editor slides the character from the left to the centre; Confirm and Cancel reverse it.

**Target Profile (D6).** Right side is a field of the mission colour cut on the slab angle with a hazard edge and a large Ink silhouette of the target. The Final Boss uses the flowing rainbow from his overview card behind the Ink body, including the field opening and closing; his axe keeps its existing colours. Left: Back, Mission N in the mission colour, the title, and four fields: Codename, Threat, Weapon and Location. Skills is omitted to keep the attacks a discovery in combat (Thomas, 2026-11-14). All four fields are shown from the start and arrive in a short cascade. On a first opening Happy reads the file aloud without waiting for clicks; the field being read has a Signal marker and underline. Back works at any moment.

**Combat HUD (D3).** Positions are unchanged: Rules on the left, Boss top centre, player bottom centre. Boss name left and HP right in the Boss colour over a 22-high slab bar. Lost Boss health stays as a Text segment for 0.35 s, then shrinks over 0.6 s. Rule cards are 248 wide. Health-only HUD, the Dodge foot bar, reload feedback and the existing match hold and fade are unchanged. The Swordsman's bar carries a 22-point question mark in his coral under the point where he becomes Unbound (40%), in Mission 2 and the Bonus; once his health reaches it the mark turns Text on a coral chip, as a reached invasion mark does on the Final Boss's bar (Thomas, 2026-11-15).

**Credits roll (Thomas, 2026-11-15; updated 2026-11-30).** Chosen from a played prototype over a roll on black. The title is built as usual and the names travel up its sky, left-aligned on the logo's left edge (92), inside a window from 40 to 540 that fades over 90 units at its top and bottom. Each row is its role in Text dim at 30 above its names in Text at 76; sections stand 120 apart (`44` sub-gap between Instructor and Student Assistant under CTIN 489). The roll starts .5 s in and moves 95 units a second, about 27.7 s in all. As the closing school marks fade at the top the logo slams in and the hazard band and menu follow in their usual order, so the roll ends as the title. Pointer and keyboard input leave the roll playing until the closing school marks pass. It plays on the way from "You've Finished The Game!" to the title, under that page's wipe, and from the title's Credits button, which no longer opens a page. It lists A game by (`Thomas Hong`, `Walker Grupp`), Music (`Efe Inan`), CTIN 489, Fall 2026 (`Instructor`: `Jung-Ho Sohn`; `Student Assistant`: `Livia Tseng`), unified alphabetical Playtesters (20 displayed first names from Alpha and Beta, with Ashley listed once, three to a line at 44 in columns 330 wide, 58 a line), Special Thanks (`John Billingsley`, `Wen-Yu Chang`, `Our CTIN 489 Classmates`), and closes with a left-aligned `USC Games | Berklee College of Music` lockup (`320×55`, `55`-unit clear space each side of a `2×68` hairline, `295×80`). Fonts are no longer listed. A scene after the credits is undecided; it belongs between the closing marks and the logo (`DuelUI.Credits.cs`).

**Results (D7, D13, D14).** The result word slams in with the glitch treatment over a hazard band. Primary button first, secondary below.

**Held result (Thomas, 2026-11-15, trial tuning).** The original choice held the lethal frame; Thomas later approved an independent slow-motion landing preview for Boss victories. The winning hit ends attacks and damage, runs at .4 speed for .55 real seconds, then returns to normal speed. The defeated Boss falls using the existing terrain sweep and one-way rules. After landing he folds his knees, bows his head and lowers his weapon over .34 game seconds, then holds for .1 seconds before the result. Mission 1, Mission 2 and the both-dead Bonus result freeze that settled pose. Mission 3 holds for Happy’s clearance. Acknowledging her sends the player to the Finished page, where her congratulations play without a dialogue box. A first Bonus death falls without global slow motion. Player defeat still freezes the lethal frame. Pause stops and resumes the presentation, and keeps a finished result held (`DuelGame.ResultHold.cs`).

| Seconds after the result freezes | What happens |
|---|---|
| 0 | Everything stops. A defeated player shows the white step, then stays in the Danger tint |
| .08 to .38 | The arena loses its colour and dims to 45%. Both fighters keep their colour. The HUD stays in place and dims to 45%; a beaten Boss's empty bar fades out, and on a cleared mission the player's bar with it |
| .42 | The mission name arrives from the left (cleared only) |
| .48 | The result word slams in |
| .56 | The hazard band is drawn across from the left edge in .16 s |
| .76, .81 | Primary button, then secondary. On a cleared mission the button waits for Happy's box to close |

The winning hit, the Boss's landing and the held result share the fight's camera framing. If Rules was visible, its cards stay on the left and dim with the HUD. A fight with no visible rules keeps the full-width arena, including after the Final Boss's EMP.

The pages carry no black ground and no scanlines while held. Entrances count from the result freeze, so a rebuilt page carries on instead of replaying. Retry is immediate. Happy's box appears .8 s after the page as before; on a defeat it covers the player's bar. Mission 2 stays held until her line is acknowledged, then wipes into Mission 3 preparation. The grade is a runtime post-processing volume; the fighters are drawn after it by a second camera with its own light (`ResultHoldView.cs`). No art or asset is changed. The result is centred on the screen, so with a Rules sidebar a fighter can stand behind the word or a button.

- **Defeat (D7):** Retry, then Configuration. Phase-two defeat uses Retry Phase 2.
- **Mission cleared (D13):** the mission name on a slab in that mission's colour, CLEARED as the result word, Continue to Mission 2 as the only button. Laid out as one title group over the open fight (Thomas, 2026-11-15, from a played sample; the page had read as crowded, with five rows from top to bottom and the word covering both fighters). CLEARED is 240, centred 300 from the top. The mission slab is its tag: 80 high with 70-point type, 12 above the capitals, on the word's slanted left edge. The hazard band is 16 thick, 18 below the capitals. The player's bar fades out. Happy's box and the button use the bottom of the screen in turn: the button (680 by 100, top at 764) arrives at full strength once her line is acknowledged and her box has closed (`AfterDialogue` in `DuelUI.ResultHold.cs`). Defeat and the Bonus result keep 340 and their centred buttons. The values are trial tuning.
- **Finished (D14):** YOU'VE, FINISHED and THE GAME! stack and slam in the way WHO ARE YOU did, with the last line in Signal. The character stands beside them entirely white. Continue is the only button and leads into the credits roll (Thomas, 2026-11-15; it read Main Menu before, and keeps that control name for Check Game Flow). The Bonus result (COMPLETE, Restart, Main Menu) follows D7.

**Fight entry (Thomas, 2026-11-15, trial tuning).** Chosen from a played prototype over the entry it replaces and the roll call alone. Start Mission's wipe opens on a target card instead of the arena: the Target Profile field in the mission colour with the Ink silhouette on the right, and on the left the mission in its colour above the Boss's name. The card is whole when the wipe opens on it; the name is the one thing that lands, .4 s after the wipe has covered the overview. A silhouette and a name that both arrived while the wipe was still opening read as a flash (Thomas, 2026-11-15). The Final Boss uses the rainbow field. The card holds until 1.9 s after the click, so it can be read for about a second and a half; then the two halves pull apart along the slant in .32 s onto the arena, and the countdown begins at 2.25 s. A first version opened after one second and was too quick to take in (Thomas, 2026-11-15). Retry, the Bonus and the Test Room have no card. Entering the Test Room and Back from it are covered by the wipe, forward and back.

**Countdown (D8).** Three seconds, as before. 3, 2 and 1 slam in at 330 in the arena centre; 1 is Signal. The countdown calls the roll on the combat clock, so Pause holds it:

| Seconds into the countdown | What happens |
|---|---|
| 0 | The mission name slams in on its Text slab (1.35 to 1 in .1 s); the hazard line under it is drawn across from the left in .16 s |
| .06 | The Boss's name arrives from the left; its bar and HP fill from empty in .5 s |
| 1.06 | The player's name and bar, the same way |
| 2 | Each Boss shows one white step |
| 3 | The fight starts. The mission name and its line leave upward in .2 s |

The Rules sidebar still slides in as the countdown begins. Each number is heard: see Interface cues.

**Menu (D9, Thomas 2026-11-15, trial tuning).** Chosen from a played prototype over the centred column it replaces. The pause key opens it on every page after the title; preparation pages carry a Menu tertiary button at the top right, where Help was, that does the same. An Ink panel with a slanted Signal left edge wipes in from the right edge in .16 s. On it, right of 1084: a hazard rule, then Resume (primary), Configuration (secondary, in a fight or the Test Room only), Key Bindings, Settings and Main Menu (tertiary), arriving from the right 40 ms apart. The page it covers stays where it is and is rebuilt without replaying its entrance. A preparation page dims under a 74% Ink shade in .12 s and its character stays lit in front of the shade. A fight, the countdown and the Test Room are held as a result is: the arena grey and at 45%, the fighters in colour, the HUD dimmed. Resume slides the panel back out and fades the menu in .12 s. Key Bindings opened from the menu returns to the menu. In Body Configuration, Esc first closes the rule being edited. No title word is added (`DuelUI.Menu.cs`).

**Rule injected (D10).** Combat is frozen. The new card slams into the sidebar with an EMP fill (#1D1730), pulses, and carries RULE INJECTED on an EMP chip. Happy's box sits at the top of the arena and reads the lines. The Boss bar is the rainbow with the two threshold marks beneath it; the reached mark is filled.

**Final Boss speaks (D11).** Same box and position as Happy's, but the left block is the flowing rainbow with no bars. The bars belong to Happy alone.

**Sealed (D12).** Card text and the Rules heading drop to Disabled, arrows break apart in EMP, the stripe under the heading turns EMP, and SEALED slams across the list on an EMP slab tilted 8°. The player is entirely white. Platforms and the arena frame keep their EMP outlines.

**Help (D15).** Removed on 2026-11-15. The menu's Key Bindings page shows the controls with the player's own keys; the Test Room still lists them in its corner.

**Test Room (D16).** The combat HUD with Back above the sidebar, TEST ROOM on a tertiary slab inside the arena's top-left corner, the Dummy Robot name, HP and bar in Text dim, and a five-row single-column control legend in the arena's top-right corner (`Move`, `Jump / Drop`, `Dodge`, `Fire / Rapid`, `Reload`; Thomas, 2026-11-30) using compact labels for the player's active bindings.

## Application icon

**GG (Thomas, 2026-12-09).** The icon is the game's initials, which also read as “good game”. Two capital Gs in Display 900 stand on an Ink square in Text white. Each letter carries the logo's two copies, Signal to the left and Arms to the right, 24 units out on the 1024 drawing. The letters are tightened by 52 so the second lies over the first, and its Signal edge is what parts them. The lettering is centred between the sides; the space above it equals the space between it and the band. A hazard band 132 high closes the bottom edge. The logo's displaced slice is not used: it falls on the bar of the G and the letters read as 66.

`Tools/make_icon.py` draws the files into `Assets/_Game/Shared/Icon`. 1024, 512, 256 and 128 are one drawing scaled down. 64, 48 and 32 are each drawn for their own pixel grid, with colour edges of 2, 1.5 and 1 pixels and a band that ends on a row. At 16 the stripes cannot be drawn and the band is a Signal bar 2 pixels high. Player Settings name all eight files for Standalone and the 1024 file as the default icon. A head carrying the creation page's face (glitched, or split between Text and Signal) and the revolver were drawn and not chosen.

## Changes to earlier decisions

Thomas accepted these with the mockups on 2026-11-12.

| Earlier | Now |
|---|---|
| Front-view contour body diagram with travelling pulses | Side-view combat character with flat fills; white is manual, colour is rule-owned |
| + Add Rule beside the Rules heading (2026-11-07) | + Add Rule is the first empty slot |
| Side-by-side Condition and Action pickers, reserved parameter rows | One side at a time; parameters open under the chosen option |
| Reorder and remove always visible | Shown on the hovered or focused card |
| Black background, IBM Plex, framed rectangles | Tokens above |
| Static title | The proposed fight on the logo was superseded by the outskirts landscape and rear-view player on 2026-11-14 |

## New work this needs

- **Title landscape.** Built on 2026-11-14; see Title above. The earlier attract fight is retired.
- **Page transitions.** Built on 2026-11-14; see Motion.
- **Voice loudness.** A per-frame level from the playing voice clip for the seven bars.
- **Fonts.** SDF assets for the four weights, with their OFL texts, under `Assets/_Game/Shared/Fonts/`.

## New pages

**Built on 2026-11-12** after Thomas authorized the remaining changes for the Beta 66% build. The pages follow N1–N6 on the canvas. Credits lists Thomas Hong and Walker Grupp, Efe Inan for music, and the two fonts; the Voice, Sound and Special thanks rows are left out until Thomas supplies them. Wording that differs from what Thomas wants should be corrected here and in `DuelUI.OverrideSettings.cs`.

| Page | Why | Content |
|---|---|---|
| Settings (N2) | No volume, display or accessibility control exists | Revised on 2026-12-08 (S1 on the canvas). Two columns of 712×68 row slabs under 24-point group headings; a row lights to SurfaceHover under the pointer. Left: Audio (Master, Music, Effects, Voice), Controls (Key Bindings). Right: Display (Fullscreen, Resolution, VSync), Accessibility (Reduce Flashing), Difficulty. A volume is one bar of ten cells: press or drag anywhere along it, zero at the left end; filled cells and the number rest in TextDim, turn Text while the pointer is on that row and Signal while held, each step plays the hover cue, and the value is saved on release. Letting go of the Voice bar also plays one of Happy's three voice-check lines at the new level, in turn and with no dialogue box; leaving Settings stops it. Resolution opens a list under its chip with no panel (S2, option B): the rest of the right column dims to 78% Ink and the sizes stand alone as slabs in a straight column, with up to seven sizes in the display's own shape, 720 high or more; picking one applies it, and a click elsewhere or Esc closes the list. Difficulty is three slabs across the column; locked through an encounter they are drawn dark with the run's difficulty a step lighter. Changes apply at once; Back returns. Reached from the title and from the menu |
| Credits (N3) | Collaborator music and two OFL fonts need crediting | Replaced on 2026-11-15 by the credits roll on the title; see Credits roll |
| New Game confirmation (N4) | New Game would replace a saved run with one click | "Start a new game?", "Your saved run will be replaced.", Cancel (primary) and New Game. Shown only when a save exists |
| Key bindings (N6) | Thomas asked for rebinding on 2026-11-12 | Opened from Settings and from the menu; Back returns to whichever opened it. One row per action with its key on a Text slab; Reset to Defaults below |
| Flashing-lights notice (N5) | The style uses flashes, glitches and a red damage flash | One static screen on first launch with Continue and Settings. No animation on this screen |
| Title menu (N1) | Entry points for the above | With a save: Continue is the primary and New Game the secondary. Without one: New Game is the primary and Continue is absent. Settings, Credits and Quit sit in one row of tertiary slabs underneath |

**Reduce Flashing** removes glitch bursts, the scanline overlay, the red damage flash and stripe scrolling, and softens slam-ins to a fade.

**Work they needed**, built with them: a save file and stored preferences, binding overrides for the existing input actions, volume control per group, and resolution and fullscreen switching.

### Save and Continue

Thomas confirmed on 2026-11-12 that the game needs a save. The rules below are built.

- **One slot, saved automatically.** There is no Save button and no slot screen.
- **What is stored:** the drawn face, name, difficulty, equipped rules in order, mission reached, and which tutorial lines and dossier briefings have already played. Earlier saves open on Normal.
- **When it is written:** after Upload, whenever a rule is confirmed, removed or reordered, and when a mission is cleared.
- **Tutorial resume:** Continue replays the current introductory line. Once the guided Test Room has opened, Continue points to Add Rule. An unfinished draft returns to that prompt. A confirmed rule is saved with the Target Profile prompt, and visiting the dossier advances the checkpoint to Start Mission.
- **Continue** opens the preparation page of the mission reached. A fight in progress is never stored, so quitting mid-fight returns to that mission's preparation. Injected rules and phase-two retry state are not stored.
- **Main Menu** from the menu or a result needs no confirmation, because only the current fight is lost.
- **Finishing the game** removes the save. The title then shows New Game alone.
- **Upgrades.** The first desktop launch under Th Hong imports the previous publisher's save, backup and face if the new slot directory is absent. It imports missing settings and the cleared flag, leaving the old files intact. Completing or clearing the new game does not reimport the old one. An older session cannot overwrite or clear a slot that changed on disk, or a save from a future version.
- **Playtest records.** The Editor and development players record playtest sessions. A shipping player can read the tutorial milestones for a matching old run without copying its playtest records or recording a new session.

**Recovery fixes (2026-11-14).** Continue keeps all known historical rules, including parameters that need reselection; the existing validation blocks Test Room and Start Mission until repaired. The automatic slot commits the drawing and progress together and retains one previous snapshot. If the current file is damaged, Continue restores that snapshot and tells the player; unsupported newer saves are preserved. A failed write leaves the committed data available, keeps the drawing eligible for retry, and shows a persistent, non-blocking save notice. Successful retry clears that failure notice. This pass does not create a new player build.

### Key rebinding

Thomas confirmed on 2026-11-12 that keys must be rebindable. The rules below are built.

- **Rebindable:** Move left, Move right, Jump, Dodge, Fire, Rapidly fire, Reload, Pause / resume. Aim stays on the mouse.
- **Flow:** click a row; its key slab turns Signal and reads "Press a key"; the next key or mouse button is bound. Esc cancels listening. To rebind Pause itself, the first Esc cancels and any other key binds.
- **Conflicts:** binding a key that another action uses swaps the two, so no action is ever left without a key. S stays Drop Through and is not accepted, and Pause never takes a mouse button, directly or through a swap; the row keeps listening instead.
- **Reset to Defaults** restores the default bindings.
- The Key Bindings page and the Test Room's control list read the current bindings.
- Bindings are stored with the settings, separately from the save, and survive New Game.

**Language.** All copy stays English; Thomas does not need other languages.

## Not designed yet

The frame-by-frame EMP sweep across the cards. The Bonus result is built as the Defeat layout with COMPLETE, Restart and Main Menu on the held fight. Help was removed on 2026-11-15. F8 developer tools keep their current plain look.

## Implementation stages (historical)

The 2026-11-12 plan was carried out or superseded. Help was removed on 2026-11-15 and the attract fight gave way to the outskirts title. On 2026-12-08 Thomas dropped the condition and action preview animations and limited the remaining UI work to details that look broken. The Test Room is where players can try their rules.

1. Fonts, palette constants, slab and stripe graphics, button states; title (without the fight), pause and results.
2. Happy's box with live bars; Who Are You and Uploading.
3. Mission overview with the side-view character; Target Profile; Help.
4. Two-step rule editor and page transitions.
5. Combat HUD, countdown, rule cards, injected and sealed states, Test Room.
6. Attract fight and preview vignettes.
7. The proposed new pages, once approved.

**Health threshold marks (Thomas, 2026-11-15).** Swordsman Unbound and Final Boss invasion question marks and their filled chips stay hidden while paused or in developer tools. They follow the boss bar roll-call visibility before combat and restore their reached state on resume.
