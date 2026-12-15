using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoGhost.Duel
{
    // BonusOffer and FinalBoss are retired (the Bonus is reached from F8 Waves); they keep their slots so later values do not shift.
    public enum DuelPhase { Menu, Configure, Prepare, Fight, Between, Failed, Complete, Training, CharacterCreation, BonusOffer, FinalBoss, TargetProfile, MissionEntry, FinalVictoryHold, BossVictoryHold }

    // Encounter progression; the legacy components own every physical action and hit.
    public sealed partial class DuelGame : MonoBehaviour
    {
        public const float PreparationSeconds = 3f;
        const float BossReadyAt = 2f;
        public float PreparationRemaining => Phase == DuelPhase.Prepare ? Mathf.Max(0, PreparationSeconds - phaseTime) : 0;
        [SerializeField] InputActionAsset inputActions;
        [SerializeField] TMP_FontAsset font;
        [SerializeField] TMP_FontAsset controlFont, headingFont, numericFont;
        [SerializeField] SfxSet sounds;
        [SerializeField] WaveMusicPlayer music;
        internal void SetTitleMusic(bool on) => music?.SetTitleMusic(on);
        internal void SetCreditsMusic(float level) => music?.SetCreditsMusic(level);
        [SerializeField] bool diagnostics;
        [SerializeField] GameObject combatPrefab;
        [SerializeField] GameObject gunnerPrefab;
        [SerializeField] GameObject swordsmanPrefab;
        [SerializeField] Material conditionalGlow;
        [SerializeField] Bounds arenaBounds = new Bounds(new Vector3(0, 3.25f), new Vector3(30, 11.5f));
        [SerializeField] Vector2 gunnerSpawn = new Vector2(7, -1.6f);
        [SerializeField] Vector2 swordsmanSpawn = new Vector2(3, -1.6f);
        [SerializeField] Collider2D[] platforms;
        public DuelPhase Phase { get; private set; }
        public int Wave { get; private set; } = 1;
        public bool Paused { get; private set; }
        // The frame on which the menu opened or closed; that key press is spent.
        public int PauseChangedFrame { get; private set; } = -1;
        public bool FirstConfiguration { get; private set; }
        public bool TutorialWanted { get; set; } = true;
        public PlayerHealth Player { get; private set; }
        public Enemy Police { get; private set; }
        public IReadOnlyList<BossAgent> Bosses => actors;
        public PlayerShooting Rifle { get; private set; }
        public PlayerDodge Dodge { get; private set; }
        public float FightClock { get; private set; }
        public ConditionalLoadout DraftLoadout {get;private set;}=new ConditionalLoadout();
        public ConditionalController Rules {get;private set;}
        public CharacterAppearance Appearance { get; private set; }
        public Bounds ArenaBounds => arenaBounds;
        public bool TrainingPending => Phase == DuelPhase.Configure;
        public bool LegsAI => lockedLegs;
        public bool ArmsAI => lockedArms;
        public bool SpineAI => lockedSpine;
        public bool DraftLegs { get; private set; }
        public bool DraftArms { get; private set; }
        public bool DraftSpine { get; private set; }
        GameObject encounter;
        ResultHoldView menuHold;
        DuelUI ui;
        HandlerVoice handler;
        BossAgent[] actors = System.Array.Empty<BossAgent>();
        ArenaNavigation2D navigation;
        DuoCoordinator coordinator;
        PlayerInputReader input;
        AttemptPresentationVfx effects;
        SfxSet encounterSounds;
        bool lockedLegs, lockedArms, lockedSpine;
        float phaseTime;
        double? creationQuestionAt;

        void Awake()
        {
            Time.timeScale = 1;
            AudioListener.pause = false;
            DesktopSaveMigration.ImportOnce();
            GameSettings.Load();
            music?.StopMusic(true);
            Application.runInBackground = true;
            if(Camera.main!=null)Camera.main.backgroundColor=NeuralPalette.Background;
            // Existing authored arena renderers only; no collider, platform or camera geometry changes.
            if(platforms!=null&&platforms.Length>0&&platforms[0]!=null)
                foreach(var surface in platforms[0].transform.parent.GetComponentsInChildren<SpriteRenderer>())
                    surface.color=ArenaLook.Structure; // Backlit silhouette; ArenaSilhouetteDressing adds the landing edges.
            // Developer tuning reads the prefabs; without them New Game reports the missing reference on screen.
            if (combatPrefab != null && gunnerPrefab != null && swordsmanPrefab != null) InitializeDeveloperTuning();
            else Debug.LogError("DuelGame is missing an encounter prefab reference.", this);
            handler = gameObject.AddComponent<HandlerVoice>();
            handler.TutorialCheckpointChanged = SaveTutorialCheckpoint;
            preparationVoice = gameObject.AddComponent<HandlerVoice>();
            ResetCharacterAppearance();
            ui = gameObject.AddComponent<DuelUI>();
            ui.Initialize(this, font, controlFont, headingFont, numericFont);
            Phase = DuelPhase.Menu;
            ui.Show();
        }
        void Start() { if (sounds != null) sounds.BeginScope(); }
        void OnDestroy()
        {
            // Global engine state first: a failure below must never leave the next scene frozen or muted.
            Time.timeScale = 1;
            AudioListener.pause = false;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            FinishMetrics("abandoned", reason: "scene_closed");
            PlayMetrics.EndRun("scene_closed");
#endif
            ClearPlatformLayout();
            playerRespawnAt = enemyRespawnAt = 0;
            // Scene teardown may already have destroyed children; ?. would bypass that check.
            ClearPlayerGlow();
            Rules?.Dispose();Rules=null;
            if (music != null) music.StopMusic(true);
            Appearance?.Dispose();
        }
        bool unfocused;
        void OnApplicationFocus(bool focus)
        {
            unfocused = !focus;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if (!focus) developerResumeOnClose = false;
#endif
            if (!focus && (Phase == DuelPhase.Fight || Phase == DuelPhase.Prepare || Phase == DuelPhase.Training || VictoryPresentation)) SetPause(true);
        }
        public void NewGame() => StartNewRun(GameDifficulty.Normal, tutorialWanted: true);

        internal void StartNewRun(GameDifficulty difficulty, bool tutorialWanted)
        {
            SaveNotice = null; saveFailed = savedRulesNeedRepair = false;
            handler.ResetSpeakerName();
            ClearEncounter("new_game");
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            PlayMetrics.ResetRun(difficulty.ToString(), tutorialWanted ? "On" : "Off");
#endif
            savingRun = true; faceSaved = tutorialDone = false; savedRunId = tutorialLine = null;
            savedRevision = GameSave.SlotRevision();
            ownsSlot = false;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            metricsWaveJumpPending = false;
#endif
            Wave = 1;
            Difficulty = difficulty;
            System.Array.Clear(profileOpened, 0, profileOpened.Length);
            DraftLegs = DraftArms = DraftSpine = false;
            DraftLoadout=new ConditionalLoadout();
            FirstConfiguration = true;
            TutorialWanted = tutorialWanted;
            ResetCharacterAppearance();
            SetPhase(DuelPhase.CharacterCreation);
            BeginPreload();
            creationQuestionAt = AudioSettings.dspTime + VoiceStudioCatalog.Current.openingDelay;
        }
        void ResetCharacterAppearance()
        {
            Appearance?.Dispose();
            var head = combatPrefab != null ? combatPrefab.GetComponentInChildren<OfficerVisual>()?.Part(LoadoutSlot.Brain) : null;
            Appearance = new CharacterAppearance(head != null ? head.sprite : null);
        }
        public void CompleteCharacterCreation() => FinishCharacterCreation(installStarterRule: true);

        void FinishCharacterCreation(bool installStarterRule)
        {
            if (Phase != DuelPhase.CharacterCreation || DeveloperToolsOpen || startup != null) return;
            Appearance.Name = Appearance.Name.Trim();
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            PlayMetrics.SetName(Appearance.DisplayName, true);
            PlayMetrics.RecordConfiguration(DraftLoadout);
#endif
            UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
            // Without the tutorial (or on developer playtest wave jumps) Happy neither greets the player nor guides the first rule.
            if (!installStarterRule || !TutorialWanted)
            {
                tutorialDone = true;
                FirstConfiguration = false;
                handler.RestoreSpeakerName();
                SetPhase(DuelPhase.Configure);
                return;
            }
            SetPhase(DuelPhase.Configure);
            handler.PlayGreeting(Appearance.Name, installStarterRule ? ui.InstallTutorialJumpRule : (System.Action)null);
        }
        internal HandlerVoice ConfigurationVoice => handler;
        public void SetDraft(int module, bool automatic)
        {
            // Retained development API cannot re-enable the retired permanent-AI route.
            if(automatic) Debug.LogWarning("Permanent AI permissions are retired. Configure conditional rules instead.");
        }
        public void EditLoadout(System.Action<ConditionalLoadout> edit, string change = null)
        {
            if(Phase!=DuelPhase.Configure||Paused)return;
            edit(DraftLoadout);
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            PlayMetrics.RecordConfiguration(DraftLoadout, change);
#endif
            // Commit the next prompt and the confirmed rule in the same save.
            if (handler.TeachingRuleEditor && (change == "add" || change == "edit"))
                tutorialLine = HandlerVoice.ProfileLine;
            SaveGame();
            ui.Show();
        }
        public void StartFight()
        {
            if (Phase != DuelPhase.Configure || Paused || !DialogueAllowsPreparationNavigation || !ui.ConfigurationReady) return;
            CreateEncounter(false);
        }
        public void RetryFight()
        {
            if (Phase != DuelPhase.Failed || DeveloperToolsOpen) return;
            CreateEncounter(false);
        }
        void CreateEncounter(bool training, bool fadePreparation = false)
        {
            if (!training && Phase == DuelPhase.Configure && savingRun && !tutorialDone)
                SaveTutorialCheckpoint(null);
            ClearEncounter();
            ApplyPlatformLayout(training);
            lockedLegs = lockedArms = lockedSpine = false;
            encounter = Instantiate(combatPrefab, transform);
            encounter.name = "CombatAttempt";
            encounter.AddComponent<ArenaBoundary2D>().Initialize(ArenaBounds);
            Player = encounter.GetComponentInChildren<PlayerHealth>();
            var encounterDifficulty = GhostArena ? GameDifficulty.Normal : Difficulty;
            if (encounterDifficulty == GameDifficulty.Easy) Player.EnemyDamageMultiplier = .7f;
            Player.ResultSounds = sounds;
            Player.DamageTaken += ui.ShowHurtFlash;
            input = Player.GetComponent<PlayerInputReader>();
            input.SetGameplayInputEnabled(false);
            if (GhostArena)
            {
                // You open at the left end of the word, under the G.
                Player.transform.position = new Vector3(arenaBounds.center.x + GhostPlayerX, Player.transform.position.y, Player.transform.position.z);
                Physics2D.SyncTransforms();
            }
            Rifle = Player.GetComponent<PlayerShooting>();
            Dodge = Player.GetComponent<PlayerDodge>();
            navigation = encounter.AddComponent<ArenaNavigation2D>();
            navigation.Initialize(ArenaBounds);
            AlignPlayerOpeningSupport();
            // The Test Room keeps the same lighting with neutral haze and no plates.
            IndustrialArenaBackdrop.Create(encounter.transform, Player.transform, arenaBounds, training ? 0 : Wave);
            ArenaSilhouetteDressing.Create(encounter.transform, arenaBounds, ActivePlatforms,
                GhostArena ? ArenaLook.Ghost : ArenaLook.For(training ? 0 : Wave), GhostArena);
            if (GhostArena)
            {
                BuildGhostStems(platforms[0].bounds.max.y, ActivePlatforms[1].bounds.size.y);
                encounter.AddComponent<GhostArenaCamera>().Initialize(this, arenaBounds);
            }
            Player.GetComponent<PlayerMovement>().ConfigureLegacyCombat();
            Rifle.ConfigureLegacyCombat();
            Dodge.ConfigureLegacyCombat();
            Player.GetComponent<OfficerVisual>()?.ConfigureLegacyCombat();
            var playerHead = Player.GetComponent<OfficerVisual>()?.Part(LoadoutSlot.Brain);
            if (playerHead != null) { playerHead.sprite = Appearance.CombatSprite; playerHead.color = NeuralPalette.Primary; }
            var playerTorso = Player.GetComponent<OfficerVisual>()?.Part(LoadoutSlot.Torso);
            if (playerTorso != null)
            {
                var cooldownView = new GameObject("DodgeCooldown").AddComponent<DodgeCooldownView>();
                cooldownView.transform.SetParent(Player.transform, false);
                cooldownView.Initialize(this, playerTorso.sharedMaterial, playerTorso.sortingLayerID);
            }
            Player.gameObject.AddComponent<PlayerFeedbackView>().Initialize(Player);
            if (!training) coordinator = encounter.AddComponent<DuoCoordinator>();
            var activeActors = new List<BossAgent>(2);
            // Solo opponents mirror the actual player opening across the arena centre.
            // Keep each Boss's supported height and the authored duo arrangement.
            float soloX = 2 * arenaBounds.center.x - Player.transform.position.x;
            if (training) activeActors.Add(CreateTrainingEnemy());
            else
            {
                if (Wave == 1 || Wave == BonusWave) activeActors.Add(CreateBoss(gunnerPrefab,
                    Wave == 1 ? new Vector2(soloX, gunnerSpawn.y) : gunnerSpawn, 1));
                if (Wave == 2 || Wave == BonusWave) activeActors.Add(CreateBoss(swordsmanPrefab,
                    Wave == 2 ? new Vector2(soloX, swordsmanSpawn.y) : swordsmanSpawn, 2));
                if (Wave == FinalBossWave) activeActors.Add(CreateFinalBoss(soloX));
            }
            actors = activeActors.ToArray();
            if (!training)
                foreach (var actor in actors) actor.Tactics.ConfigurePlatformPressure(ActivePlatforms);
            ConfigureDodgeBodies();
            ApplyDeveloperTuning(true);
            Police = actors[0].Health; // Historical development consumers; gameplay uses the full actor list.
            coordinator?.Configure(actors, navigation);
            BindEncounterRules();
            if (!training && Wave == FinalBossWave) PrepareFinalBossPhase(actors[0]);
            if (training) input.UiBlocksManualFire = ui.TrainingOwnsPointer;
            foreach (var body in encounter.GetComponentsInChildren<Rigidbody2D>())
            {
                body.linearVelocity = Vector2.zero;
                body.simulated = false;
            }
            encounterSounds = encounter.GetComponent<SfxSet>();
            encounterSounds?.BeginScope();
            effects = encounter.GetComponent<AttemptPresentationVfx>();
            effects?.BeginAttempt();
            effects?.SetPaused(true);
            Physics2D.SyncTransforms();
            FightClock = 0;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if (!training) BeginMetrics();
#endif
            if (training)
            {
                foreach (var body in encounter.GetComponentsInChildren<Rigidbody2D>()) body.simulated = true;
                effects?.SetPaused(false);
                input.SetGameplayInputEnabled(true);
                actors[0].StartCombat();
                SetPhase(DuelPhase.Training);
                return;
            }
            FirstConfiguration = false;
            if (fadePreparation) SetPhase(DuelPhase.MissionEntry);
            else StartCountdown();
            Trace($"start wave={Wave} player={Player.CurrentHealth} bosses={HealthSummary()} observation=empty");
        }
        void ConfigureDodgeBodies()
        {
            var bodies = new Collider2D[actors.Length];
            for (int i = 0; i < actors.Length; i++) bodies[i] = actors[i].Body;
            Dodge.ConfigurePassThroughBodies(bodies);
        }
        void AlignPlayerOpeningSupport()
        {
            var shape = Player.GetComponent<Collider2D>();
            var body = Player.GetComponent<Rigidbody2D>();
            var bounds = shape.bounds;
            if (!navigation.TrySupport(bounds.center, bounds.size, out var support)) return;
            // Match this arena's measured resting contact skin before freezing preparation.
            // This is a small spawn-only correction, never a combat/landing snap.
            float correction = support.bounds.max.y + .015f - bounds.min.y;
            if (Mathf.Abs(correction) > .08f) return;
            body.position += Vector2.up * correction;
            // The prefab interpolates its Rigidbody. Update its spawn Transform as well so
            // disabling simulation cannot restore the pre-correction interpolation pose.
            Player.transform.position = new Vector3(body.position.x, body.position.y, Player.transform.position.z);
            body.linearVelocity = Vector2.zero;
            Physics2D.SyncTransforms();
        }
        BossAgent CreateBoss(GameObject prefab, Vector2 spawn, int actorId)
        {
            var instance = Instantiate(prefab, (Vector3)spawn, Quaternion.identity, encounter.transform);
            var actor = instance.GetComponent<BossAgent>();
            actor.ReduceMissionAttackDamage = Wave == 2 && actor.Profile.Kind == BossKind.Swordsman;
            actor.Configure(Player, navigation, coordinator, actorId, diagnostics);
            return actor;
        }
        string HealthSummary()
        {
            string summary = "";
            foreach (var actor in actors)
                if (actor != null) summary += (summary.Length == 0 ? "" : ",") + actor.ActorId + ":" + actor.Health.CurrentHealth;
            return summary;
        }
        void StartCountdown()
        {
            SetPhase(DuelPhase.Prepare);
            music?.PlayWave(Wave, finalBossPhaseTwo: FinalBossPhaseTwoReached);
            // The target card cannot pause, so a focus lost while it was up pauses the countdown.
            if (unfocused) SetPause(true);
        }
        void BeginCombat()
        {
            foreach (var body in encounter.GetComponentsInChildren<Rigidbody2D>()) body.simulated = true;
            effects?.SetPaused(false);
            input.SetGameplayInputEnabled(true);
            foreach (var actor in actors) actor.StartCombat();
            coordinator.BeginCombat();
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            PlayMetrics.StartCounting();   // METRICS: jumps and dodges count from here
#endif
            SetPhase(DuelPhase.Fight);
        }
        public void Reconfigure()
        {
            bool pausedEncounter = Paused && (Phase == DuelPhase.Training || Phase == DuelPhase.Prepare || Phase == DuelPhase.Fight);
            if (Phase != DuelPhase.Failed && !pausedEncounter) return;
            if (GhostArena) { LeaveGhostArena(); return; }
            ClearEncounter("configuration");
            SetPhase(DuelPhase.Configure);
        }
        public void MainMenu()
        {
            if (GhostArena) { LeaveGhostArena(); return; }
            // An unfinished character is not worth a save.
            if (Phase != DuelPhase.CharacterCreation) SaveGame();
            ClearEncounter("main_menu");
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            PlayMetrics.EndRun("main_menu");
#endif
            SetPhase(DuelPhase.Menu);
        }
        public void SetPause(bool value)
        {
            // Every page after the title can pause; the two short timed fades cannot.
            if (Phase == DuelPhase.Menu || Phase == DuelPhase.MissionEntry) return;
            if (DeveloperToolsOpen && !value) return;
            // Upload replaces the creation controls and cannot be rebuilt half way.
            if (value && startup != null) return;
            if (Paused == value) return;
            ApplyPause(value);
            PauseChangedFrame = Time.frameCount;
            ui.Show();
        }
        void ApplyPause(bool value)
        {
            Paused = value;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            MetricsStage();
#endif
            // A held result keeps the fight stopped whether or not the pause menu is open.
            bool still = value || ResultHeld, held = still || InvasionHeld;
            Rules?.SetFeedbackPaused(held);
            input?.SetNarrativePaused(held);
            foreach (var actor in actors) if (actor != null) actor.SetPaused(still);
            coordinator?.SetPaused(still);
            effects?.SetPaused(still || Phase == DuelPhase.Prepare);
            Time.timeScale = held ? 0 : VictoryPresentation && victoryElapsed < VictorySlowSeconds ? VictorySlowScale : 1;
            // Under the menu the fight is held the way a result is: grey and dim, with the fighters in colour.
            if (encounter != null && !ResultHeld)
            {
                if (value && menuHold == null)
                {
                    menuHold = encounter.AddComponent<ResultHoldView>();
                    menuHold.Begin(Time.unscaledTimeAsDouble, Player, actors, 0, DuelUI.MenuDimSeconds);
                }
                else if (!value && menuHold != null) { Destroy(menuHold); menuHold = null; }
            }
            AudioListener.pause = value;
        }
        void SetPhase(DuelPhase value)
        {
            creationQuestionAt = null;
            var previousPhase = Phase;
            bool wasVisiting = previousPhase == DuelPhase.TargetProfile || previousPhase == DuelPhase.Training;
            bool visiting = value == DuelPhase.TargetProfile || value == DuelPhase.Training;
            bool returning = wasVisiting && value == DuelPhase.Configure;
            if (Phase == DuelPhase.Configure && visiting) handler.SuspendConfiguration(true);
            else if (!returning && !visiting && (Phase == DuelPhase.Configure || wasVisiting)) handler.LeaveConfiguration();
            if (wasVisiting) preparationVoice.Stop();
            if (previousPhase == DuelPhase.TargetProfile) StopProfileReading();
            if (Phase == DuelPhase.MissionEntry) ui.EndPreparationFade();
            if (startup != null)
            {
                StopCoroutine(startup);
                startup = null;
                handler.Stop();
            }
            if (preload != null && value != DuelPhase.CharacterCreation) { StopCoroutine(preload); preload = null; }
            StartupProgress = -1f;
            StartupFailed = false;
            if (value == DuelPhase.Menu || value == DuelPhase.CharacterCreation
                || Phase == DuelPhase.Between || value == DuelPhase.Failed)
                handler.Stop();
            Phase = value;
            if (music != null)
            {
                // One loop runs under Body Configuration, Target Profile and the Test Room; any other page fades it out.
                // GHOST's arena runs as Training and is not a preparation page.
                if (!GhostArena && (value == DuelPhase.Configure || value == DuelPhase.TargetProfile || value == DuelPhase.Training))
                    music.PlayPreparation(value == DuelPhase.Training);
                else if (music.PreparationPlaying) music.StopMusic();
            }
            // Record the win when the fight settles, even if the player exits during Happy's line.
            bool finalClear = value == DuelPhase.Between && Wave == FinalBossWave;
            if (finalClear && savingRun)
            {
                if (ownsSlot && !GameSave.DeleteIfCurrent(savedRevision)) SaveNotice = GameSave.LastMessage;
                ownsSlot = false;
                savingRun = false; GameProgress.Cleared = true;
            }
            else if (value == DuelPhase.Configure || value == DuelPhase.TargetProfile || value == DuelPhase.Between) SaveGame();
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            MetricsStage();
            if (finalClear || value == DuelPhase.Complete && Wave == BonusWave) PlayMetrics.EndRun("complete");
#endif
            phaseTime = 0;
            ui.Show();
            if (returning) handler.ReturnFromPreparationVisit(previousPhase);
        }
        void StopCombat()
        {
            EndInvasionReading();
            Rules?.Dispose();Rules=null;
            ClearPlayerGlow();
            if (music != null && !music.PreparationPlaying) music.StopMusic();
            if (encounter == null) return;
            // All contacts from this rendered frame finish before this LateUpdate boundary.
            foreach (var projectile in encounter.GetComponentsInChildren<Projectile>()) projectile.Retire();
            // Explicit != null: ?. skips Unity's destroyed-object check during teardown.
            if (coordinator != null) coordinator.StopCombat();
            foreach (var actor in actors) if (actor != null) actor.StopCombat();
            if (Player != null) Player.StopCombat();
            if (effects != null) effects.EndAttempt();
            if (encounterSounds != null) encounterSounds.EndScope();
        }
        void ClearPlayerGlow()
        {
            if (Player == null) return;
            var visual = Player.GetComponent<OfficerVisual>();
            if (visual != null) visual.ClearConditionalGlow();
        }
        void ClearEncounter(string reason = "encounter_changed")
        {
            if (Player != null) Player.DamageTaken -= ui.ShowHurtFlash;
            if (Wave == FinalBossWave && Phase == DuelPhase.Fight) handler.Stop();
            ui.ResetEncounterPresentation();
            ResetFinalBossTransition();
            EmpSweep = null;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            FinishMetrics("abandoned", reason: reason);
#endif
            DeveloperToolsOpen = false;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            developerResumeOnClose = false;
#endif
            StopCombat();
            if (music != null && !music.PreparationPlaying) music.StopMusic(true);
            Paused = ResultHeld = false;
            menuHold = null;
            Time.timeScale = 1;
            AudioListener.pause = false;
            if (encounter != null) { encounter.SetActive(false); Destroy(encounter); }
            ClearPlatformLayout();
            encounter = null;
            Player = null; Police = null; input = null;
            actors = System.Array.Empty<BossAgent>(); navigation = null; coordinator = null;
            Rifle = null; Dodge = null; effects = null; encounterSounds = null;
            playerRespawnAt = enemyRespawnAt = 0;
        }
        void Update()
        {
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            TickMetrics();
#endif
            if (!ui.DeveloperShortcutConsumed && !ui.OverlayOpen && !ui.EscapeClaimed && !ui.TextEntryFocused && GameSettings.Pressed(GameSettings.Pause)) SetPause(!Paused);
            if (Paused || DeveloperToolsOpen) return;
            if (InvasionHeld) { TickInvasionReading(); return; }
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if ((Application.isEditor || Debug.isDebugBuild) && Keyboard.current != null && Keyboard.current.f9Key.wasPressedThisFrame)
                DefeatCurrentBoss();
#endif
            if (creationQuestionAt.HasValue && AudioSettings.dspTime >= creationQuestionAt.Value)
            {
                creationQuestionAt = null;
                handler.PlayLine("Handler/WhoAreYou");
            }
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if(Phase==DuelPhase.Fight&&Wave==BonusWave&&Player!=null&&!Player.IsDead
                &&Keyboard.current!=null&&Keyboard.current.pKey.wasPressedThisFrame)coordinator?.RequestNextDebugCombo();
#endif
            if (VictoryPresentation) TickVictoryPresentation();
            else if (Phase == DuelPhase.Prepare)
            {
                float before = phaseTime;
                phaseTime += Time.deltaTime;
                // On "1" each Boss answers with one white step.
                if (before < BossReadyAt && phaseTime >= BossReadyAt)
                    foreach (var actor in actors) if (actor != null && actor.View != null) actor.View.Hit();
                if (phaseTime >= PreparationSeconds) BeginCombat();
            }
            else if (Phase == DuelPhase.MissionEntry)
            {
                phaseTime += Time.deltaTime;
                ui.FadePreparation(phaseTime);
                // A numbered mission opens on its target card; the Bonus keeps the short entry.
                if (phaseTime >= (Wave <= FinalBossWave ? DuelUI.EntryCardSeconds : PreparationFadeSeconds + .15f))
                    StartCountdown();
            }
        }
        void FixedUpdate()
        {
            if ((Phase == DuelPhase.Fight || Phase == DuelPhase.Training) && !Paused) FightClock += Time.fixedDeltaTime;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if (Phase == DuelPhase.Fight) TickCombatMetrics();
#endif
        }
        void LateUpdate()
        {
            ui.UpdateBattleLayout();
            ResolveEncounterResult();
        }
        void ResolveEncounterResult()
        {
            if (Phase == DuelPhase.Training) { TickTrainingRespawn(); return; }
            if (Phase != DuelPhase.Fight || Paused || Player == null || actors.Length == 0) return;
            bool allDead = true;
            foreach (var actor in actors) if (actor != null && actor.IsAlive) { allDead = false; break; }
            if (!Player.IsDead && !allDead) return;
            bool defeat = Player.IsDead;
            if (defeat && FinalBossCutscene) ResetFinalBossTransition();
            Trace($"result wave={Wave} player={Player.CurrentHealth} bosses={HealthSummary()} elapsed={FightClock:0.00}");
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            FinishMetrics(defeat ? "died" : "won", !defeat && Wave == 2);
#endif
            if (!defeat)
            {
                BeginVictoryPresentation();
                return;
            }
            HoldResult(true);
            sounds?.Play(Sfx.Defeat);
            SetPhase(DuelPhase.Failed);
        }
        public void Trace(string message)
        {
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if (diagnostics) Debug.Log($"[LegacyCombat {FightClock:0.00}] {message}");
#endif
        }
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        // Entry selects only the normal configuration; no fight-state injection.
        public void ConfigurePlaytestWave(int wave)
        {
            NewGame(); savingRun = false; FinishCharacterCreation(installStarterRule: false); Wave = Mathf.Clamp(wave, 1, BonusWave); metricsWaveJumpPending = true;
            PlayMetrics.MarkTestData();
            if (Wave == BonusWave) PlayMetrics.EndRun("developer_wave_jump");
            ui.Show();
        }
        public void ObserveThirdWave()
        {
            ConfigurePlaytestWave(BonusWave);
            diagnostics = true; StartFight();
        }
#endif
    }
}
