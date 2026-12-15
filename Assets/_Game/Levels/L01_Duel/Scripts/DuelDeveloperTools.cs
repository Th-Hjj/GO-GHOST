using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GoGhost.Duel
{
    public enum DeveloperSetting
    {
        MoveSpeed, JumpSpeed, DodgeDistance, DodgeDuration, DodgeCooldown, DodgeImmunity,
        Damage, BulletSpeed, FireInterval, Magazine, Reload, PlayerMaxHealth, GunnerMaxHealth, SwordMaxHealth,
        BurstInterval, BurstSpread
    }

    public sealed class DeveloperParameter
    {
        public readonly DeveloperSetting Id;
        public readonly string Label;
        public readonly int Group;
        public readonly float Default, Min, Max, Step;
        public DeveloperParameter(DeveloperSetting id,string label,int group,float value,float min,float max,float step)
        {Id=id;Label=label;Group=group;Default=value;Min=min;Max=max;Step=step;}
    }

    public struct BossMoveTuning
    {
        public float Windup, Recovery, Cooldown;
        public int Damage;
        public BossMoveTuning(float windup, float recovery, float cooldown, int damage)
        { Windup = windup; Recovery = recovery; Cooldown = cooldown; Damage = damage; }
    }

    // Session-only values. Tuning edits never write assets or replace the active controller.
    public sealed partial class DuelGame
    {
        public bool DeveloperToolsOpen { get; private set; }
        public IReadOnlyList<DeveloperParameter> DeveloperParameters => developerParameters;
        DeveloperParameter[] developerParameters;
        float[] developerValues;
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        bool developerResumeOnClose;
#endif

        readonly BossMoveTuning[] axeTuning = new BossMoveTuning[System.Enum.GetValues(typeof(FinalBossAxe.Move)).Length];
        readonly BossMoveTuning[] phaseTwoTuning = new BossMoveTuning[(int)FinalBossBoxer.Punch.Meteor + 1];

        void ResetBossMoveTuning()
        {
            for (int i = 1; i < axeTuning.Length; i++) axeTuning[i] = FinalBossAxe.DefaultTuning((FinalBossAxe.Move)i);
            for (int i = 1; i < phaseTwoTuning.Length; i++) phaseTwoTuning[i] = FinalBossBoxer.DefaultTuning((FinalBossBoxer.Punch)i);
        }
        public BossMoveTuning GetBossMoveTuning(bool phaseTwo, int move) => (phaseTwo ? phaseTwoTuning : axeTuning)[move];
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        public void SetBossMoveTuning(bool phaseTwo, int move, BossMoveTuning value)
        {
            if (!DeveloperToolsOpen) return;
            var list = phaseTwo ? phaseTwoTuning : axeTuning;
            if (move < (phaseTwo ? (int)FinalBossBoxer.Punch.Jab : (int)FinalBossAxe.Move.TripleCut) || move >= list.Length) return;
            value.Windup = Mathf.Clamp(value.Windup, .05f, 4f);
            value.Recovery = Mathf.Clamp(value.Recovery, .05f, 4f);
            value.Cooldown = Mathf.Clamp(value.Cooldown, .1f, 15f);
            value.Damage = Mathf.Clamp(value.Damage, 1, 500);
            list[move] = value;
        }
#endif

        void InitializeDeveloperTuning()
        {
            ResetBossMoveTuning();
            var player=combatPrefab.GetComponentInChildren<PlayerHealth>();
            var movement=player.GetComponent<PlayerMovement>();
            var dodge=player.GetComponent<PlayerDodge>();
            var gun=player.GetComponent<PlayerShooting>();
            var weapon=PlayerShooting.LegacyRifle;
            developerParameters=new[]
            {
                new DeveloperParameter(DeveloperSetting.MoveSpeed,"Move speed",0,PlayerMovement.LegacyMoveSpeed,0,20,.5f),
                new DeveloperParameter(DeveloperSetting.JumpSpeed,"Jump speed",0,movement.JumpSpeed,1,25,.5f),
                new DeveloperParameter(DeveloperSetting.DodgeDistance,"Dodge distance",0,dodge.Distance,.1f,10,.1f),
                new DeveloperParameter(DeveloperSetting.DodgeDuration,"Dodge movement (s)",0,dodge.Duration,.02f,2,.02f),
                new DeveloperParameter(DeveloperSetting.DodgeCooldown,"Dodge cooldown (s)",0,PlayerDodge.LegacyCooldown,0,10,.1f),
                new DeveloperParameter(DeveloperSetting.DodgeImmunity,"Dodge immunity (s)",0,PlayerDodge.LegacyImmunity,0,2,.05f),
                new DeveloperParameter(DeveloperSetting.Damage,"Bullet damage",1,weapon.Damage,1,500,1),
                new DeveloperParameter(DeveloperSetting.BulletSpeed,"Bullet speed",1,gun.BulletSpeed,1,80,1),
                new DeveloperParameter(DeveloperSetting.FireInterval,"Primary interval (s)",1,weapon.FireInterval,.05f,3,.05f),
                new DeveloperParameter(DeveloperSetting.Magazine,"Magazine capacity",1,weapon.MagazineSize,1,100,1),
                new DeveloperParameter(DeveloperSetting.Reload,"Reload time (s)",1,weapon.ReloadSeconds,.1f,10,.1f),
                new DeveloperParameter(DeveloperSetting.PlayerMaxHealth,"Player max HP",2,player.MaxHealth,1,10000,10),
                new DeveloperParameter(DeveloperSetting.GunnerMaxHealth,"Gunner max HP",2,gunnerPrefab.GetComponent<BossAgent>().Profile.Health,1,10000,10),
                new DeveloperParameter(DeveloperSetting.SwordMaxHealth,"Swordsman max HP",2,swordsmanPrefab.GetComponent<BossAgent>().Profile.Health,1,10000,10),
                new DeveloperParameter(DeveloperSetting.BurstInterval,"Burst interval (s)",1,weapon.BurstInterval,.02f,1,.01f),
                new DeveloperParameter(DeveloperSetting.BurstSpread,"Burst spread (+/- deg)",1,weapon.BurstSpread,0,45,1)
            };
            developerValues=new float[developerParameters.Length];
            foreach(var p in developerParameters)developerValues[(int)p.Id]=p.Default;
        }

        public float GetDeveloperValue(DeveloperSetting id)=>developerValues[(int)id];
#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        public bool SetDeveloperValue(DeveloperSetting id,float value)
        {
            int index=(int)id;
            if(!DeveloperToolsOpen||index<0||index>=developerParameters.Length||float.IsNaN(value)||float.IsInfinity(value))return false;
            var p=developerParameters[index];
            value=Mathf.Clamp(value,p.Min,p.Max);
            if(p.Step>=1)value=Mathf.Round(value);
            developerValues[index]=value;
            PlayMetrics.MarkTuning(developerValues);
            ApplyDeveloperTuning();
            return true;
        }

        public void ResetDeveloperTuning()
        {
            if(!DeveloperToolsOpen)return;
            ResetBossMoveTuning();
            foreach(var p in developerParameters)developerValues[(int)p.Id]=p.Default;
            PlayMetrics.MarkTuning(developerValues);
            ApplyDeveloperTuning();
        }
#endif

        void ApplyDeveloperTuning(bool fresh=false)
        {
            if(Player==null)return;
            Player.GetComponent<PlayerMovement>().SetRuntimeMovement(GetDeveloperValue(DeveloperSetting.MoveSpeed),GetDeveloperValue(DeveloperSetting.JumpSpeed));
            Dodge.SetRuntimeDodge(GetDeveloperValue(DeveloperSetting.DodgeDistance),GetDeveloperValue(DeveloperSetting.DodgeDuration),
                GetDeveloperValue(DeveloperSetting.DodgeCooldown),GetDeveloperValue(DeveloperSetting.DodgeImmunity));
            Rifle.SetRuntimeWeapon(new WeaponProfile((int)GetDeveloperValue(DeveloperSetting.Damage),GetDeveloperValue(DeveloperSetting.FireInterval),
                (int)GetDeveloperValue(DeveloperSetting.Magazine),GetDeveloperValue(DeveloperSetting.Reload),
                GetDeveloperValue(DeveloperSetting.BurstInterval),GetDeveloperValue(DeveloperSetting.BurstSpread)),GetDeveloperValue(DeveloperSetting.BulletSpeed),fresh);
            int max=(int)GetDeveloperValue(DeveloperSetting.PlayerMaxHealth);
            Player.SetRuntimeHealth(max,fresh?max:Player.CurrentHealth);
            foreach(var boss in actors)
            {
                if(boss==null||!boss.IsAlive||boss.IsTrainingEnemy||boss.IsFinalBoss||boss.IsGhost)continue;
                max=(int)GetDeveloperValue(boss.ActorId==1?DeveloperSetting.GunnerMaxHealth:DeveloperSetting.SwordMaxHealth);
                boss.Health.SetRuntimeHealth(max,fresh?max:boss.Health.CurrentHealth);
            }
        }

#if UNITY_EDITOR || UNITY_INCLUDE_INSTRUMENTATION
        public bool GetDeveloperHealth(int actor,out int current,out int maximum)
        {
            current=maximum=0;
            if(Phase!=DuelPhase.Prepare&&Phase!=DuelPhase.Fight&&Phase!=DuelPhase.Training)return false;
            if(actor==0)
            {
                if(Player==null||Player.IsDead)return false;
                current=Player.CurrentHealth;maximum=Player.MaxHealth;return true;
            }
            foreach(var boss in actors)if(boss!=null&&boss.ActorId==actor&&boss.IsAlive&&!boss.Health.AwaitingSecondPhase&&!FinalBossCutscene)
            {current=boss.Health.CurrentHealth;maximum=boss.Health.MaxHealth;return true;}
            return false;
        }

        public void SetDeveloperHealth(int actor,int value)
        {
            if(!DeveloperToolsOpen||!GetDeveloperHealth(actor,out _,out int maximum))return;
            PlayMetrics.MarkTuning(developerValues);
            if(actor==0)Player.SetRuntimeHealth(maximum,value);
            else foreach(var boss in actors) if(boss!=null&&boss.ActorId==actor)
            {
                if (boss.IsFinalBoss) boss.Health.SetRuntimeCurrentHealth(value);
                else boss.Health.SetRuntimeHealth(maximum,value);
            }
        }

        void DefeatCurrentBoss()
        {
            if (Phase != DuelPhase.Fight || FinalBossCutscene || Player == null || Player.IsDead) return;

            BossAgent target = null;
            float nearest = float.PositiveInfinity;
            Vector2 position = Player.transform.position;
            foreach (var actor in actors)
            {
                if (actor == null || !actor.IsAlive || actor.Health.AwaitingSecondPhase) continue;
                float distance = (actor.Position - position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                target = actor;
            }
            if (target == null) return;
            PlayMetrics.MarkTestData();
            if (target.Axe == null) target.Health.Invulnerable = false;
            target.Health.TakeDamage(target.Health.CurrentHealth, Player.gameObject);
        }

        public bool CanPreviewBossMove(bool phaseTwo)
        {
            if (!DeveloperToolsOpen || Phase != DuelPhase.Fight || Wave != FinalBossWave || FinalBossCutscene) return false;
            return actors.Length == 1 && actors[0].IsAlive && actors[0].Axe != null && actors[0].Axe.PhaseTwo == phaseTwo;
        }

        public void PreviewBossMove(bool phaseTwo, int move)
        {
            if (!CanPreviewBossMove(phaseTwo) || move < (phaseTwo ? (int)FinalBossBoxer.Punch.Jab : (int)FinalBossAxe.Move.TripleCut)
                || move >= (phaseTwo ? phaseTwoTuning.Length : axeTuning.Length)) return;
            PlayMetrics.MarkTestData();
            var axe = actors[0].Axe;
            if (phaseTwo) axe.Boxer.PreviewPunch = (FinalBossBoxer.Punch)move;
            else axe.PreviewMove = (FinalBossAxe.Move)move;
            developerResumeOnClose = true;
            ToggleDeveloperTools();
        }

        public void JumpToDeveloperWave(int wave) => JumpToDeveloperWave(wave, 0);

        public void JumpToDeveloperWave(int wave, int bossPhase)
        {
            if(!DeveloperToolsOpen||wave<1||wave>BonusWave||!ConditionalCatalog.IsValid(DraftLoadout))return;
            EventSystem.current?.SetSelectedGameObject(null);
            ui.DiscardRulePicker();
            ClearEncounter();
            // A jumped run is not the player's run: never write, delete or clear their save.
            savingRun = false;
            metricsWaveJumpPending = true;
            if (wave != BonusWave && !PlayMetrics.RunActive) PlayMetrics.ResetRun(Difficulty.ToString(), "Unknown");
            PlayMetrics.MarkTestData();
            if (wave == BonusWave) PlayMetrics.EndRun("developer_wave_jump");
            // Keep equipped rules/order, but discard any incomplete picker draft.
            DraftLoadout=DraftLoadout.Copy();
            Wave=wave;
            FirstConfiguration=false;
            SetPhase(DuelPhase.Configure);
            if (wave == FinalBossWave)
            {
                if (bossPhase == 0) return;
                if (bossPhase == 2) resumeFinalBossPhaseTwo = true;
                finalBossPhaseTwoHealth = -1;
                CreateEncounter(false);
                return;
            }
            StartFight();
        }

        public void ToggleDeveloperTools()
        {
            if (startup != null || Phase == DuelPhase.MissionEntry || VictoryPresentation) return;
            if(DeveloperToolsOpen)
            {
                DeveloperToolsOpen=false;
                MetricsStage();
                input?.SuppressUiFireUntilRelease();
                EventSystem.current?.SetSelectedGameObject(null);
                bool resume=developerResumeOnClose;developerResumeOnClose=false;
                if(resume&&Paused)SetPause(false);else ui.Show();
                return;
            }
            DeveloperToolsOpen=true;
            MetricsStage();
            developerResumeOnClose=!Paused&&(Phase==DuelPhase.Prepare||Phase==DuelPhase.Fight||Phase==DuelPhase.Training);
            if(developerResumeOnClose)SetPause(true);else ui.Show();
        }
#endif
    }
}
