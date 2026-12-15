using System.Collections;
using UnityEngine;

namespace GoGhost.Duel
{
    // Spoken dialogue waits for a click. The pulse starts an uninterrupted visual sequence.
    public sealed partial class DuelGame
    {
        public enum CutsceneSpeaker { None, FinalBoss, Happy }

        Coroutine finalBossTransition;
        internal FinalBossEmpSweep EmpSweep { get; private set; }

        void CreateEmpSweep(BossSilhouetteView view, Vector2 origin)
        {
            EmpSweep = encounter.AddComponent<FinalBossEmpSweep>();
            EmpSweep.Initialize(Player.GetComponent<OfficerVisual>(), view, origin);
        }
        // Set before StartCoroutine: its first lines run before the handle is returned.
        public bool FinalBossCutscene { get; private set; }
        public CutsceneSpeaker CutsceneSpeakerId { get; private set; }
        public string CutsceneText { get; private set; }
        public string CutsceneSpeakerLabel => CutsceneSpeakerId switch
        {
            CutsceneSpeaker.FinalBoss => BossAgent.FinalBossName,
            CutsceneSpeaker.Happy => "Happy",
            _ => ""
        };

        // Phase-two retry (Thomas, 2026-11-06): after a phase-two defeat the player may restart phase two
        // directly with their health at the end of phase one, against a full second pool, with no replay.
        int finalBossPhaseTwoHealth = -1;
        bool resumeFinalBossPhaseTwo;
        public bool FinalBossPhaseTwoReached { get; private set; }
        public bool CanRetryFinalBossPhaseTwo => Phase == DuelPhase.Failed && Wave == FinalBossWave && FinalBossPhaseTwoReached;

        public void RetryFinalBossPhaseTwo()
        {
            if (!CanRetryFinalBossPhaseTwo || DeveloperToolsOpen) return;
            resumeFinalBossPhaseTwo = true;
            CreateEncounter(false);
        }

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        // Developer shortcut: the next Wave 3 entry starts in phase two at full player health.
        public void QueueFinalBossPhaseTwo() { resumeFinalBossPhaseTwo = true; finalBossPhaseTwoHealth = -1; }
#endif

        // Called once per Mission 3 encounter, after the rules are bound.
        void PrepareFinalBossPhase(BossAgent boss)
        {
            bool resume = resumeFinalBossPhaseTwo;
            resumeFinalBossPhaseTwo = false;
            if (!resume || boss == null || boss.Axe == null) { FinalBossPhaseTwoReached = false; finalBossPhaseTwoHealth = -1; return; }
            boss.Axe.StartInPhaseTwo();
            CreateEmpSweep(null, Vector2.zero);
            StripPlayerAssistance();
            StartPlatformMotion();
            if (finalBossPhaseTwoHealth > 0) Player.SetRuntimeHealth(Player.MaxHealth, finalBossPhaseTwoHealth);
            FinalBossPhaseTwoReached = true;
            Trace($"final boss phase 2 retry: player={Player.CurrentHealth}");
        }

        // The first pool is spent: the Boss holds and the scripted transition takes over.
        void BeginFinalBossPhaseTwo()
        {
            if (FinalBossCutscene) return;
            finalBossPhaseTwoHealth = Player != null ? Player.CurrentHealth : -1;
            FinalBossPhaseTwoReached = true;
            FinalBossCutscene = true;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            if (PlayMetrics.Current != null)
            {
                PlayMetrics.Current.phaseOneExitPlayerHealth = finalBossPhaseTwoHealth;
                CaptureMetricsHealth();
                PlayMetrics.Save();
            }
#endif
            music?.StopMusic();
            ui.FadeSpentBossHealth();
            finalBossTransition = StartCoroutine(FinalBossTransition());
        }

        IEnumerator FinalBossTransition()
        {
            var boss = System.Array.Find(actors, actor => actor != null && actor.Axe != null);
            input.SetGameplayInputEnabled(false);
            while (!boss.Motor.Grounded) yield return null;
            boss.View.PlantAxe();
            while (!boss.View.ReadyForKneelingDialogue) yield return null;

            foreach (var line in VoiceStudioCatalog.Current.BossTransition)
            {
                handler.SpeakDialogue(line.key);
                Show(CutsceneSpeaker.FinalBoss, handler.PendingDialogue);
                while (handler.PendingDialogue != null) yield return null;
            }

            Show(CutsceneSpeaker.None, null);
            boss.View.BeginPlantedCharge();
            music?.PlayFinalBossTransition();
            encounterSounds?.Play(Sfx.EmpGather);
            yield return new WaitForSeconds(BossSilhouetteView.PlantedChargeSeconds);
            // Thomas, 2026-11-14: the fronts leave from the axe's socket, where the currents gathered.
            Vector2 origin = boss.View.InvasionChargePoint;
            Vector2 farCorner = (Vector2)arenaBounds.extents + new Vector2(
                Mathf.Abs(origin.x - arenaBounds.center.x), Mathf.Abs(origin.y - arenaBounds.center.y));
            // Include the outer thickness of the walls, ceiling and floor.
            float reach = farCorner.magnitude + 1.5f;
            boss.View.Shockwave(origin, reach);
            CreateEmpSweep(boss.View, origin);
            ui.ShowEmpOnRuleCards(EmpSweep.Cards);
            encounterSounds?.Play(Sfx.EmpBurst);
            while (boss.View.WaveProgress(1) < 0) yield return null;
            encounterSounds?.Play(Sfx.EmpBurst);
            while (boss.View.WaveProgress(1) < 1) yield return null;
            ui.SealSidebars();
            StripPlayerAssistance();
            encounterSounds?.Play(Sfx.Glitch);
            while (boss.View.WaveProgress(2) < 0) yield return null;
            encounterSounds?.Play(Sfx.EmpBurst);
            while (boss.View.WaveProgress(2) < 1) yield return null;
            StartPlatformMotion(easeIn: true);
            yield return new WaitForSeconds(.85f);

            boss.View.SetFinalBossPhaseTwo();
            yield return new WaitForSeconds(BossSilhouetteView.FlowRampSeconds);
            boss.View.LiftGaze();
            yield return new WaitForSeconds(.5f);
            boss.View.RiseFromKneel();
            yield return new WaitForSeconds(.9f);

            ui.FadeSidebars(PreparationSeconds);
            StartCountdown();
            while (Phase == DuelPhase.Prepare) yield return null;
            boss.Axe.ReleaseTransition();
            while (boss.Axe.Transitioning) yield return null;
            finalBossTransition = null;
            FinalBossCutscene = false;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
            MetricsStage();
#endif
            ui.ClearSidebarSeal();
        }

        void Show(CutsceneSpeaker speaker, string text)
        {
            CutsceneSpeakerId = speaker;
            CutsceneText = text;
            ui.Show();
        }

        void ResetFinalBossTransition()
        {
            if (finalBossTransition != null) { StopCoroutine(finalBossTransition); handler.Stop(); }
            finalBossTransition = null; FinalBossCutscene = false;
            CutsceneText = null; CutsceneSpeakerId = CutsceneSpeaker.None;
            ui.ClearSidebarSeal();
        }
    }
}
