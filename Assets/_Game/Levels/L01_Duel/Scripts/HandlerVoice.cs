using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GoGhost.Duel
{
    internal enum TutorialFocus { None, Body, Rules, Example, AddRule, EditorIntro, Condition, Action, Relation, Pick, Confirm, TargetProfile, TestLoadout, EnterTestRoom, StartMission }

    public sealed class HandlerVoice : MonoBehaviour
    {
        AudioSource speaker;
        bool tutorialActive, editorIntroSpoken, editorExplained, confirmSpoken;
        bool readingRuleDescription, confirmAfterDescription, draftComplete;
        // A tutorial line that waits for the description of the card the player has just picked.
        string lineAfterDescription;
        int dialogueId;
        // The installed card and the body flash play before Happy speaks about the overview.
        const double InstallSpeechDelay = 1.4;
        internal TutorialFocus Focus { get; private set; }
        internal bool CanOpenRuleEditor => !tutorialActive || Focus is TutorialFocus.AddRule or TutorialFocus.StartMission;
        internal bool TeachingRuleEditor => Focus is TutorialFocus.EditorIntro or TutorialFocus.Condition or TutorialFocus.Action
            or TutorialFocus.Relation or TutorialFocus.Pick or TutorialFocus.Confirm;
        internal bool CanEnterTestRoom => !tutorialActive || Focus is TutorialFocus.EnterTestRoom or TutorialFocus.StartMission;
        internal bool CanStartMission => !tutorialActive || Focus == TutorialFocus.StartMission;
        bool suspended;
        AudioClip interruptedClip;
        int interruptedSample;
        float suspendedAt;
        public string PendingDialogue { get; private set; }
        internal string SpeakerName { get; private set; } = "???";
        internal void ResetSpeakerName() => SpeakerName = "???";
        internal void RestoreSpeakerName() => SpeakerName = "Happy";
        internal bool TutorialRunning => tutorialActive;
        Action afterDialogue;
        int dialogueFrame;
        float revealStart, revealDuration;
        bool revealed;
        bool realtimeReveal;
        const double PageSpeechDelay = .8;
        double pageSpeechAt, dialogueStartsAt;
        internal void PageEntered() => pageSpeechAt = AudioSettings.dspTime + PageSpeechDelay;
        float RemainingSpeechDelay => (float)Math.Max(0, dialogueStartsAt - AudioSettings.dspTime);
        internal bool WaitingForPageSpeech => PendingDialogue != null && RemainingSpeechDelay > 0;
        float RevealClock => realtimeReveal ? Time.unscaledTime : Time.time;
        internal int VisibleCharacters => WaitingForPageSpeech ? 0 : PendingDialogue == null || revealed ? int.MaxValue :
            Mathf.FloorToInt(PendingDialogue.Length * Mathf.Clamp01((RevealClock - revealStart) / revealDuration));
        internal bool DialogueReady => PendingDialogue != null && VisibleCharacters >= PendingDialogue.Length;

        internal void WaitForClick(string text, Action advance = null, bool realtime = false)
        {
            PendingDialogue = text;
            dialogueId++;
            dialogueFrame = Time.frameCount;
            realtimeReveal = realtime;
            revealStart = RevealClock + RemainingSpeechDelay;
            revealDuration = Speaking ? Mathf.Max(.15f, speaker.clip.length - .2f) : Mathf.Max(.2f, text.Length / 30f);
            revealed = false;
            afterDialogue = advance;
        }

        internal void SpeakDialogue(string key, Action advance = null, bool realtime = false, bool pageEntry = false,
            string fallbackText = null)
        {
            if (key == "Handler/TutorialIntro3") SpeakerName = "Happy";
            if (tutorialActive)
            {
                Focus = key switch
                {
                    "Handler/TutorialIntro5" => TutorialFocus.Body,
                    "Handler/TutorialIntro8" => TutorialFocus.Rules,
                    "Handler/TutorialIntroJump" or "Handler/TutorialIntroAssist" => TutorialFocus.Example,
                    "Handler/TutorialIntro9" => TutorialFocus.AddRule,
                    "Handler/TutorialEditorIntro" => TutorialFocus.EditorIntro,
                    "Handler/TutorialEditorCondition" => TutorialFocus.Condition,
                    "Handler/TutorialEditorAction" => TutorialFocus.Action,
                    "Handler/TutorialEditorRelation" => TutorialFocus.Relation,
                    "Handler/TutorialEditorPick" => TutorialFocus.Pick,
                    "Handler/TutorialConfirm" => TutorialFocus.Confirm,
                    "Handler/TutorialPreparationProfile" => TutorialFocus.TargetProfile,
                    "Handler/TutorialPreparationTest" => TutorialFocus.TestLoadout,
                    "Handler/TutorialPreparationEnterTest" => TutorialFocus.EnterTestRoom,
                    "Handler/TutorialPreparationStart" => TutorialFocus.StartMission,
                    _ => TutorialFocus.None
                };
                if (Focus == TutorialFocus.Pick) editorExplained = true;
            }
            PlayRecordedLine(key, waitForPage: pageEntry || key.StartsWith("Handler/", StringComparison.Ordinal));
            WaitForClick(VoiceStudioCatalog.Current.Text(key, fallbackText), advance, realtime);
        }

        internal void Acknowledge(bool waitForVoice)
        {
            if (PendingDialogue == null || WaitingForPageSpeech || Time.frameCount == dialogueFrame) return;
            dialogueFrame = Time.frameCount;
            if (!DialogueReady || (waitForVoice || Focus == TutorialFocus.EnterTestRoom) && Speaking)
            {
                revealed = true;
                return;
            }
            if (Focus == TutorialFocus.EnterTestRoom)
            {
                // A click may dismiss the invitation. Only returning from practice runs its continuation.
                PendingDialogue = null;
                return;
            }
            Advance();
        }

        void Advance()
        {
            speaker.Stop();
            var advance = afterDialogue;
            PendingDialogue = null;
            afterDialogue = null;
            advance?.Invoke();
        }

        // Happy carries on by herself once a line has been heard; a click still moves on sooner.
        IEnumerator AutoAdvance(int id)
        {
            float quiet = 0;
            while (quiet < .15f)
            {
                yield return null;
                if (dialogueId != id || PendingDialogue == null) yield break;
                bool busy = suspended || WaitingForPageSpeech || Speaking || !DialogueReady;
                quiet = busy ? 0 : quiet + Time.unscaledDeltaTime;
            }
            Advance();
        }
        readonly Dictionary<string, AudioClip> lines = new Dictionary<string, AudioClip>();
        internal void CacheLine(string name, AudioClip clip) => lines[name] = clip;
        internal bool TryGetLine(string name, out AudioClip clip) => lines.TryGetValue(name, out clip) && clip != null;

        void Awake()
        {
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 0;
            speaker.priority = 32;
        }

        // The saved line is always playable from the overview. An unconfirmed editor draft
        // resumes at Add Rule; the saved configuration contains only confirmed rules.
        internal Action<string> TutorialCheckpointChanged;
        internal const string AddRuleLine = "Handler/TutorialIntro9";
        internal const string TestRoomLine = "Handler/TutorialPreparationEnterTest";
        internal const string ProfileLine = "Handler/TutorialPreparationProfile";
        internal const string StartMissionLine = "Handler/TutorialPreparationStart";

        internal void PlayGreeting(string nickname, Action installExample, string fromLine = null)
        {
            speaker.volume = VoiceStudioCatalog.Current.Volume(false) * GameSettings.VoiceScale;
            tutorialActive = true;
            editorIntroSpoken = editorExplained = confirmSpoken = false;
            Focus = TutorialFocus.None;
            int intro = Array.IndexOf(IntroTutorialKeys, fromLine);
            int postRule = Array.IndexOf(PostRuleTutorialKeys, fromLine);
            if (intro >= Array.IndexOf(IntroTutorialKeys, "Handler/TutorialIntro3") || fromLine == AddRuleLine || postRule >= 0)
                RestoreSpeakerName();
            if (intro >= 0) { PlayTutorialIntro(installExample, intro); return; }
            if (fromLine == AddRuleLine) { PromptAddRule(); return; }
            if (postRule >= 0) { PlayPostRuleTutorial(postRule); return; }

            SpeakDialogue("Handler/Greeting", () => PlayTutorialIntro(installExample, 0));
            StartCoroutine(AutoAdvance(dialogueId));
        }

        internal void RuleEditorOpened()
        {
            if (Focus != TutorialFocus.AddRule) return;
            if (editorExplained) { Focus = TutorialFocus.Pick; return; }
            if (!editorIntroSpoken)
            {
                editorIntroSpoken = true;
                SpeakDialogue("Handler/TutorialEditorIntro", () => SpeakDialogue("Handler/TutorialEditorCondition"));
                StartCoroutine(AutoAdvance(dialogueId));
                return;
            }
            // The editor is taught by doing: each line waits for the choice it describes.
            SpeakDialogue("Handler/TutorialEditorCondition");
        }

        void QueueTutorialLine(string key)
        {
            if (readingRuleDescription && Speaking) lineAfterDescription = key;
            else SpeakTutorialLine(key);
        }

        void SpeakTutorialLine(string key)
        {
            lineAfterDescription = null;
            if (key != "Handler/TutorialEditorRelation") { SpeakDialogue(key); return; }
            editorExplained = true;
            SpeakDialogue(key, () =>
            {
                Focus = draftComplete ? TutorialFocus.Confirm : TutorialFocus.Pick;
                if (draftComplete && !confirmSpoken) GiveConfirmInstruction();
            });
        }

        internal void RuleDraftChanged(bool condition, bool action, bool complete)
        {
            draftComplete = complete;
            if (Focus == TutorialFocus.Condition)
            {
                if (condition) QueueTutorialLine(action ? "Handler/TutorialEditorRelation" : "Handler/TutorialEditorAction");
                return;
            }
            if (Focus == TutorialFocus.Action)
            {
                if (action) QueueTutorialLine("Handler/TutorialEditorRelation");
                return;
            }
            if (Focus != TutorialFocus.Pick && Focus != TutorialFocus.Confirm) return;
            if (!complete) confirmAfterDescription = false;
            if (complete && !confirmSpoken)
            {
                Focus = TutorialFocus.Confirm;
                if (readingRuleDescription && Speaking) confirmAfterDescription = true;
                else GiveConfirmInstruction();
            }
            else
            {
                if (!complete && Focus == TutorialFocus.Confirm) EndTutorialPage();
                Focus = complete ? TutorialFocus.Confirm : TutorialFocus.Pick;
            }
        }

        internal void ReadRuleDescription(string key)
        {
            // Selecting a card also accepts the free-choice tutorial prompt.
            if (PendingDialogue != null)
            {
                if (Focus is not (TutorialFocus.Pick or TutorialFocus.Confirm or TutorialFocus.Condition or TutorialFocus.Action)) return;
                EndTutorialPage();
            }
            readingRuleDescription = true;
            PlayLine(key);
        }

        void Update()
        {
            if (!readingRuleDescription || suspended || Speaking) return;
            readingRuleDescription = false;
            if (lineAfterDescription != null) SpeakTutorialLine(lineAfterDescription);
            else if (confirmAfterDescription) GiveConfirmInstruction();
        }

        void GiveConfirmInstruction()
        {
            confirmAfterDescription = false;
            confirmSpoken = true;
            SpeakDialogue("Handler/TutorialConfirm");
        }

        internal void RuleEditorClosed(bool installed)
        {
            confirmAfterDescription = false;
            lineAfterDescription = null;
            if (readingRuleDescription)
            {
                readingRuleDescription = false;
                speaker.Stop();
            }
            if (!TeachingRuleEditor) return;
            EndTutorialPage();
            if (!installed)
            {
                Focus = TutorialFocus.AddRule;
                return;
            }
            pageSpeechAt = Math.Max(pageSpeechAt, AudioSettings.dspTime + InstallSpeechDelay);
            PlayPostRuleTutorial(0);
        }

        internal void ReturnFromPreparationVisit(DuelPhase visited)
        {
            SuspendConfiguration(false);
            // Following the highlighted invitation also acknowledges its explanation.
            if (visited == DuelPhase.Training && Focus == TutorialFocus.EnterTestRoom)
                Advance();
            else if (visited == DuelPhase.TargetProfile && Focus == TutorialFocus.TargetProfile)
                Acknowledge(waitForVoice: false);
        }

        void EndTutorialPage()
        {
            speaker.Stop();
            dialogueStartsAt = 0;
            PendingDialogue = null;
            afterDialogue = null;
        }

        internal void LeaveConfiguration()
        {
            if (tutorialActive || suspended || PendingDialogue != null || readingRuleDescription) Stop();
        }

        internal void SuspendConfiguration(bool value)
        {
            if (suspended == value) return;
            suspended = value;
            if (value)
            {
                suspendedAt = RevealClock;
                // A scheduled line may not have started revealing text yet.
                revealStart = Mathf.Min(revealStart, suspendedAt);
                if (speaker.clip != null && (speaker.isPlaying || WaitingForPageSpeech))
                {
                    interruptedClip = speaker.clip;
                    interruptedSample = WaitingForPageSpeech ? 0 : speaker.timeSamples;
                }
                speaker.Stop();
                speaker.clip = null;
                dialogueStartsAt = 0;
            }
            else
            {
                if (interruptedClip != null)
                {
                    speaker.clip = interruptedClip;
                    speaker.timeSamples = Mathf.Clamp(interruptedSample, 0, interruptedClip.samples-1);
                    StartClip(waitForPage: true);
                    interruptedClip = null;
                }
                revealStart += RevealClock - suspendedAt + RemainingSpeechDelay;
            }
        }

        // Tutorial order (Thomas, 2026-11-30): try the starter rule in the Test Room first,
        // then return to add a custom rule, then introduce Target Profile and Start Mission.
        static readonly string[] IntroTutorialKeys =
        {
            "Handler/TutorialIntro",
            "Handler/TutorialIntro2",
            "Handler/TutorialIntro3",
            "Handler/TutorialIntro4",
            "Handler/TutorialIntro5",
            "Handler/TutorialIntro8",
            "Handler/TutorialIntroJump",
            "Handler/TutorialIntroAssist",
            "Handler/TutorialPreparationTest",
            TestRoomLine,
        };
        static readonly string[] PostRuleTutorialKeys =
        {
            ProfileLine,
            StartMissionLine,
        };

        void PlayTutorialIntro(Action installExample, int start)
        {
            SpeakKeys(IntroTutorialKeys, start, PromptAddRule, installExample, auto: true);
        }

        void PromptAddRule()
        {
            SpeakDialogue(AddRuleLine);
            TutorialCheckpointChanged?.Invoke(AddRuleLine);
        }

        void PlayPostRuleTutorial(int start)
        {
            SpeakKeys(PostRuleTutorialKeys, start, () =>
            {
                tutorialActive = false;
                Focus = TutorialFocus.None;
                TutorialCheckpointChanged?.Invoke(null);
            });
        }

        void SpeakKeys(string[] keys, int index, Action finished, Action installExample = null, bool auto = false)
        {
            void Next()
            {
                if (index < keys.Length)
                {
                    string key = keys[index++];
                    SpeakDialogue(key, Next);
                    // Wait for the player to enter the Test Room or open the rule editor instead of auto-advancing past it.
                    if ((auto && Focus is not (TutorialFocus.AddRule or TutorialFocus.EnterTestRoom)) || Focus == TutorialFocus.TestLoadout)
                        StartCoroutine(AutoAdvance(dialogueId));
                    if (key == "Handler/TutorialIntroJump") installExample?.Invoke();
                    TutorialCheckpointChanged?.Invoke(key);
                    return;
                }
                finished?.Invoke();
            }
            Next();
        }

        void SpeakSequence(string prefix, Action finished = null, Action installExample = null, bool auto = false, bool realtime = false)
        {
            var lines = VoiceStudioCatalog.Current.lines;
            int index = 0;
            void Next()
            {
                while (index < lines.Length)
                {
                    var line = lines[index++];
                    if (!line.key.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    SpeakDialogue(line.key, Next, realtime);
                    // The line that asks for a rule waits for the player to add one.
                    if ((auto && Focus != TutorialFocus.AddRule) || Focus == TutorialFocus.TestLoadout)
                        StartCoroutine(AutoAdvance(dialogueId));
                    if (line.key == "Handler/TutorialIntroJump") installExample?.Invoke();
                    return;
                }
                finished?.Invoke();
            }
            Next();
        }

        public void WaveCleared(int wave, Action advance = null)
        {
            Stop();
            // The result holds the fight on a stopped combat clock, so these lines reveal in real time.
            if (wave == 1) SpeakSequence("Handler/WaveOneClear", advance, realtime: true);
            else if (wave == 2) SpeakSequence("Handler/WaveTwoClear", advance, realtime: true);
            else if (wave == DuelGame.FinalBossWave) SpeakSequence("Handler/WaveThreeClear", advance, realtime: true);
            else if (wave == DuelGame.BonusWave) SpeakSequence("Handler/BonusClear", advance, realtime: true);
        }

        internal void PlayLine(string name) => PlayRecordedLine(name, waitForPage: false);
        internal void PlayPageLine(string name) => PlayRecordedLine(name, waitForPage: true);

        void PlayRecordedLine(string name, bool waitForPage)
        {
            AudioClip clip;
#if UNITY_EDITOR
            if (name==studioKey && studioClip!=null) clip=studioClip;
            else
#endif
            if (!TryGetLine(name, out clip)) clip = Resources.Load<AudioClip>(name);
            speaker.volume = VoiceStudioCatalog.Current.Volume(name.StartsWith("FinalBossVoice/", StringComparison.Ordinal)) * GameSettings.VoiceScale;
            Play(clip, waitForPage);
        }

#if UNITY_EDITOR
        static string studioKey;
        static AudioClip studioClip;
        public static void SetStudioDraft(string key, AudioClip clip)
        {
            studioKey=key;
            studioClip=clip;
        }
        public void RefreshStudioClips() => lines.Clear();
        public AudioSource CreateStudioMonitor()
        {
            var monitor = new GameObject("Voice Studio monitor").AddComponent<AudioSource>();
            monitor.gameObject.hideFlags = HideFlags.HideAndDontSave;
            monitor.transform.SetParent(transform, false);
            monitor.playOnAwake = false;
            monitor.spatialBlend = speaker.spatialBlend;
            monitor.outputAudioMixerGroup = speaker.outputAudioMixerGroup;
            monitor.priority = speaker.priority;
            return monitor;
        }
#endif

        void Play(AudioClip clip, bool waitForPage)
        {
            speaker.Stop();
            speaker.clip = clip;
            StartClip(waitForPage);
        }

        void StartClip(bool waitForPage)
        {
            dialogueStartsAt = waitForPage ? pageSpeechAt : 0;
            if (speaker.clip == null) return;
            if (dialogueStartsAt > AudioSettings.dspTime) speaker.PlayScheduled(dialogueStartsAt);
            else speaker.Play();
        }

        public bool Speaking => speaker != null && speaker.clip != null
            && (RemainingSpeechDelay > 0 || speaker.isPlaying || AudioListener.pause);

        // True only while sound is actually coming out; Speaking also covers the scheduled lead-in.
        public bool Audible => speaker != null && speaker.clip != null && speaker.isPlaying && RemainingSpeechDelay <= 0;

        static readonly float[] levelSamples = new float[256];
        // Short-term loudness of the playing line, for the voice bars.
        public float Level
        {
            get
            {
                if (!Audible) return 0;
#if UNITY_WEBGL && !UNITY_EDITOR
                // Web Audio does not expose an output sample buffer. Keep the
                // existing bars moving only while the recorded voice is audible.
                return speaker.volume * AudioListener.volume * .12f;
#else
                speaker.GetOutputData(levelSamples, 0);
                float sum = 0;
                foreach (float sample in levelSamples) sum += sample * sample;
                return Mathf.Sqrt(sum / levelSamples.Length);
#endif
            }
        }

        public void Stop()
        {
            readingRuleDescription = confirmAfterDescription = false;
            lineAfterDescription = null;
            suspended = false;
            interruptedClip = null;
            dialogueStartsAt = 0;
            tutorialActive = false;
            editorIntroSpoken = editorExplained = confirmSpoken = false;
            Focus = TutorialFocus.None;
            PendingDialogue = null;
            afterDialogue = null;
            StopAllCoroutines();
            if (speaker != null) { speaker.Stop(); speaker.clip = null; }
        }

        void OnDestroy() => Stop();
    }
}
