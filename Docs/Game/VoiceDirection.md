# Voice direction

Use **Tools → GO GHOST → Voice Studio** to audition, adopt and restore line edits in Unity. The [Voice Studio guide](VoiceStudio.md) covers the approved opening, editable speaker settings, reference performances and nickname previews.

Thomas's decision on 2026-11-05 establishes two production references for new or revised English dialogue. The WAVs below are the actual audition takes, stored outside Unity's Assets folder. Existing game recordings and the retired in-game nickname synthesizer have their own production history.

| Speaker | Decision | Listening reference |
|---|---|---|
| Happy | **Approved.** Use the v0.8 stereo inner voice for every new or revised Happy line. It supersedes the v0.4 B-light master. | [Happy inner voice · 6.41 s](VoiceReferences/Happy-Inner-v08.wav) |
| Final Boss | **Approved (Thomas, 2026-11-15).** Use the faster, more inflected v0.3 take with the game's deep B treatment. | [Final Boss B · 7.19 s](VoiceReferences/FinalBoss-B.wav) |

Thomas owns character, dialogue, motivation and emotional direction. Most existing lines are placeholders or first passes. Leave unspecified direction blank. The audition text demonstrates sound and timing only. Michael remains reserved for the player; give additional speakers their own approved reference before authoring lines for them.

## Making the next line

Register every new fixed Happy or Final Boss visit line in Voice Studio as part of delivery. Give the catalog entry, initial PCM WAV and gameplay cue the same stable resource key. For revisions, edit the existing entry and retain its key and WAV GUID. The [line intake instructions](VoiceStudio.md#录入新台词) cover the required fields, file placement, visit-page order and audition/save check.

1. Identify the existing gameplay cue or describe the new trigger. Record what the player has just done and what they can do while the line plays.
2. Get the text and any delivery notes from Thomas. Keep the speaker's established treatment when wording changes. Synthesize a whole thought together so adjacent words, names and UI labels such as *Add Rule* keep their natural connections.
3. Choose speed, emphasis and pauses separately. Record a word-level exception only when a particular word needs emphasis or a deliberate break. Listen to the revised take beside the speaker's reference at matched loudness.
4. For back-to-back lines, measure the gap between audible speech boundaries. The two references use **1.00 s** after “Wave two is complete” and **1.30 s** after “There is a bonus challenge.” Use these as audition anchors when a similar break is wanted. Each new line can have its own timing. Subtract the existing tail and head silence from the target before inserting silence. The audition used 10 ms RMS windows at −40 dBFS as a measurement aid. Listen for quiet consonants and effect tails before cutting.
5. Keep the selected take, its dry source, the cue ID, text revision and render settings together. On the target page, check normal playback, an early click, pause/resume and exit/re-entry. Record which take Thomas accepted.

### Happy production recipe

Use Kokoro multilingual v1.0 INT8 Heart with the US English lexicon. Thomas selected **1.05× synthesis speed** for routine fixed lines and named greetings. The character-creation question has its own delivery. The archived v0.8 take at 1.10× remains the timbre and mastering reference. Heart is speaker 3 in the 54-voice production bank and 0 in the two-voice Voice Studio bank in `Tools/VoiceStudio/HandlerVoice`. Work with synchronized 24 kHz mono audio.

**Character creation · “Who are you?” · Approved 2026-11-06.** Use the [approved opening WAV](../../Assets/_Game/Levels/L01_Duel/Resources/Handler/WhoAreYou.wav) as delivered. Its timing is baked in. Exclude this cue from routine 1.05× Happy renders and play it at normal playback speed. Thomas’s performance sets the rhythm for this line: *who* rises into a pause, *are* comes in lower with a little more weight, and *you* follows after a shorter gap and trails gently downward. The master is 24 kHz stereo PCM16, 40,595 frames including the tail. SHA-256 `2f62bab00054bffbc94c1545a387a5d1eca4b0cae2bf0af2def7daf85fc01d35`.

1. Make the full B version from the dry Heart take. Use a 24-band spectral-envelope vocoder (85 Hz–10.5 kHz, 1024-sample FFT, 128-sample hop, square-root Hann window). A steady 182 Hz harmonic carrier supplies voiced energy. Blend back the original high-frequency speech from 3.3 to 5 kHz to keep consonants intelligible.
2. Match the vocoder layer's RMS to the dry take. Mix 0.40 dry plus 0.65 vocoded, then match the result to the dry RMS. The reference level-matching steps cap peak amplitude at 0.91 full scale.
3. Mix **15% of the finished B take and 85% synchronized dry Heart** with linear gains. Use the v0.4 listening level for level matching. Keep the direct voice centered.
4. Apply the v0.8 short stereo returns at word onset (mid −9 dB, side −6.5 dB) and the longer diffuse returns (mid −12.5 dB, side −13 dB). Allow 650 ms of tail. Export stereo at 24 kHz and preserve both channels through import and playback.

**Production command** (Python 3 with NumPy, from the repository root):

```text
python Tools/render_happy_voice.py dry-heart.wav happy-v08.wav
```

Keep the dry take separately. The [offline renderer](../../Tools/render_happy_voice.py) accepts a mono 24 kHz PCM16 WAV. For a regression check, render the [reference dry take](VoiceReferences/Happy-Inner-Dry.wav) and compare it with the approved stereo WAV. The archived master has SHA-256 `8ee63ce5e50de4a8950217e9eaab4875c0130ad44497bd01135d92e5973d3156`. Review new lines at matched loudness on headphones and in mono.

The seven active Happy WAVs use this master, including the opening question and the recorded greeting. The game no longer generates named greetings (2026-11-12); every player hears the recorded greeting. Voice Studio can still audition a name through [the corresponding stereo master](../../Assets/_Game/Levels/L01_Duel/Scripts/HappyVoiceMaster.cs), which is editor-only. Its four little-endian float32 impulse responses in `Tools/VoiceStudio/HandlerVoice` are the offline diffuse kernels in order: long mid, long side, near mid, near side.

### Final Boss production recipe

Use the original game's B processing chain. Historical notes call it “Lewis B”. The actual production command uses **speaker 26** with the GB English lexicon in the full bank (`bm_george` in model metadata). Speaker 27 is a different source. For the faster reference, the three TTS inputs use **1.32×, 1.31× and 1.27×** respectively. Their combined audible spans are about 4.47 s. Choose the speed for a revised sentence by listening alongside this take.

Apply any author-directed pitch and gain contour to the dry line before the effect. The reference has an accented first statement, a mid-line lift in the second sentence and a rising final question. These are readings of those three lines. For a new delivery Thomas wants to perform, start from his dry recording, preserve his stressed syllables and align the processed result to his intended timing.

| B processing stage | Reference settings |
|---|---|
| Time and pitch | Read dry audio at a 0.86 time step and allow a 350 ms tail. Sum two granular pitch layers at ratios 0.68 and 0.49, using 100 and 140 ms windows with quarter-window hops. |
| Tone and saturation | Combine 0.77 low layer, 0.42 sub layer, 0.62 of the low layer's 145 Hz band (Q 0.8), 0.34 of the slowed source's 3 kHz band (Q 0.85), and 0.11 slowed source. Apply tanh with 1.9 drive. |
| Reflections and level | Add 49 / 93 ms taps at 0.19 / 0.10 linear gain. Normalize each rendered line to 0.87 peak. Account for the 0.86 time step when matching a performed take. |

## Dialogue and progression

Entry dialogue starts 0.8 seconds after a new page opens. The caption appears when playback begins. This also applies to an interrupted preparation line resumed on return. Clicks between sentences and layout rebuilds on the same page use the normal dialogue timing. Combat cues such as the EMP interruption retain their own timing.

The [voice catalog](../../Assets/_Game/Levels/L01_Duel/Resources/VoiceStudioCatalog.json) identifies fixed cues by their stable resource names and supplies the Final Boss transition lines, the Voice Studio nickname template, speaker settings and opening delay. Game phase callbacks own progression. Each dialogue page types one sentence alongside its recording. A left click anywhere in the Game view reveals a partial sentence. On the mission overview and in Target Profile, a dialogue click on a complete sentence stops its recording and advances immediately. Test Room waits for playback before advancing. Preparation exits accept a fresh click after playback. In the arena, clicking a complete sentence advances immediately. A click used for dialogue cannot fire a shot in Test Room. Happy’s configuration dialogue occupies the bottom-left footer beside the action buttons. Pulse choreography plays continuously after the player acknowledges the Boss’s final line.

| Cue | When it plays | Replay and interruption |
|---|---|---|
| Happy · creation question | 0.8 seconds after the creation page opens, as a voice-only cue while the player draws or types. | Once per New Game. Leaving the page cancels a pending question. |
| Happy · greeting | With Tutorial on, first configuration plays the recorded `Handler/Greeting`, the same for every player. With Tutorial off there is no greeting. | Once per new character. It moves on to the configuration intro by itself after a short pause; a click moves on sooner. |
| Happy · first rule tutorial | The greeting leads into the nine-sentence intro and the Jump demonstration. Add Rule opens the editor lines: Condition plays first and waits for a condition, Action follows the player's pick, and the relation line follows the action. `Handler/TutorialEditorPick` is not played. The Confirm cue plays once when the draft is complete. | The intro reads on by itself with a short pause between lines; a click moves on sooner. The invitation waits for + Add Rule, and the relation line waits for a click. Confirm returns to the mission overview. |
| Happy · first mission preparation | After the first guided rule is installed, Happy introduces Target Profile, Test Room and Start Mission in that order. Each line highlights its button. | Once per New Game. Target Profile is optional. The Test Room explanation leads into “Please test out your setup here.” A dialogue click can dismiss the invitation. Returning from the room advances to Start Mission. The final dialogue click releases the controls. Start Mission begins the encounter. |
| Happy · Target Profile | Happy first says “Target Profile for Mission X” with the mission number, then reads Codename, Threat, Weapon and Location. Skills is omitted from all three dossiers (Thomas, 2026-11-14). Mission 3 has a separate GOAT of War line after its codename. | The first reading advances automatically while all four fields are visible; Back works at any moment. Opening a dossier again shows all four fields silently, even if the player left during its first line. New Game resets all three dossiers. |
| Happy · Mission 1 / Mission 2 / Bonus clear | The combat result resolves a genuine victory for the corresponding encounter. | Once at settlement. A click acknowledges each result before progression. Test Room, defeat and Retry have no new voice trigger. |
| Happy · Mission 3 clear and ending | The held result plays “Mission three complete.” A click after the recording opens the Finished page, where “Congratulations.” plays with the usual page-entry delay. | The clearance uses the dialogue box. The congratulations are voice only and play once on entry. |
| Happy · post-victory credits | Six voice-only takes start at 1.10, 5.10, 8.70, 15.05, 20.75 and 24.10 s after entering from Finished. Credits opened from the title use the rooftop ambience. Each take is editable in Voice Studio. | Face drawing, Smash Bros, the third comparison, weapons and sleep, pets, then “I hate UI.” The memory mix keeps Happy in the centre. A diffuse stereo return enters 65 ms later, recedes under speech and hangs in the pauses. Proposed trims are −5.5 dB for the near reflections and +8.5 dB for the long return. |
| Happy · voice volume check | The player lets go of the Voice bar in Settings with the level above zero. `Handler/VoiceCheckMic`, `VoiceCheckHello` and `VoiceCheckLoud` play in turn on their own audio source, which ignores the listener pause. | Voice only, no caption or dialogue box. A new release restarts with the next line; the level follows the bar while a line plays. Skipped while a story line is audible. Leaving Settings stops it. The three recordings join separately synthesized pieces with set pauses (0.50 s and 0.33 s) and endings lengthened by a fifth, pitch untouched; their recipes are marked independent so a character-wide re-voice leaves them alone. Approved by Thomas on 2026-12-08. |
| Final Boss · phase change | After landing, the Boss staggers, plants the blade, sinks to one knee and holds his head bowed. The first line follows the small head lift roughly four seconds after landing. | Three voiced sentences wait for individual clicks. The third click releases the EMP. |

The three lines are “You're strong.”, “But it's not over yet.” and “Let’s see what you can do on your own.” During each invasion hold, `Handler/InvasionWarning` says “New Rule, Confirmed.” The two following clips read the installed Condition and Action, including their parameters. Each line waits for a click. The first click during text reveal completes the line. Advancing the final Action returns control.

Pause/F8 follows the game's audio pause. Preserve the active phase, input permissions and metrics boundary when changing a recording. Check [the progression and script](BossEncounters.md), [voice playback](../../Assets/_Game/Levels/L01_Duel/Scripts/HandlerVoice.cs), [editor-only nickname audition](../../Assets/_Game/Levels/L01_Duel/Scripts/HandlerSpeech.cs) and [Final Boss transition routing](../../Assets/_Game/Levels/L01_Duel/Scripts/DuelGame.FinalBossTransition.cs) for implementation details.

**Cue record to copy:** cue ID and speaker · approved text and revision · fixed WAV or dynamic template and fallback · pronunciation · Thomas's delivery notes · source voice and treatment version · speed, emphasis and target pause · trigger and repeat scope · handling of clicks, pause and exit · chosen recording and approval status.

For example, if Thomas revises only the third transition line, keep its `FinalBossVoice/Turn3` key and `transition` flag. Render the revised text against the Final Boss reference, pair it with the revised on-screen line, then test an immediate click as well as listening to completion; the third click still releases the EMP.
