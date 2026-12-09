using System;
using System.Collections.Generic;
using UnityEngine;

// Existing serialized indices 0-9 are retained; encounter cues are appended.
public enum Sfx
{
    Shot = 0, BulletHit = 1, PlayerHurt = 2, BladeSwing = 3, Counter = 4,
    Glitch = 5, Click = 6, Equip = 7, Victory = 8, Defeat = 9,
    BossBurst = 10, BeamCharge = 11, BeamLock = 12, BeamFire = 13,
    CamoEnter = 14, CamoExit = 15, BladeLight = 16, BladeHeavy = 17,
    DrawPrepare = 18, DashCut = 19, ReturnPrepare = 20, GuardBlock = 21,
    Footstep = 22, Land = 23, Reload = 24, BossDefeat = 25, EmpBurst = 26,
    AxeFlight = 27, AxePlant, JabAir, HeavyFist, AxeSwing, MeteorGround, AxeCommand, EmpGather,
    EnemyHit, RuleTrigger, Headshot
}

/// <summary>One existing attempt/menu sound scope; only accepted public events request cues.</summary>
[RequireComponent(typeof(PresentationOneShot))]
public sealed class SfxSet : MonoBehaviour
{
    public const int CueCount = (int)Sfx.Headshot + 1;
    [Tooltip("Indexed by Sfx. Original ten indices are unchanged; Boss cues are appended.")]
    [SerializeField] private AudioClip[] clips = new AudioClip[CueCount];
    [SerializeField] private float gain = 1f;
    private PresentationOneShot output;
    private AudioClip defeatCue, empBurst, clearedCue;
    private readonly AudioClip[] finalBossClips = new AudioClip[CueCount-(int)Sfx.AxeFlight];
    private readonly int[] requested = new int[CueCount];
    private readonly Dictionary<(int actor, int cue), int> lastFrame = new Dictionary<(int, int), int>();
    private readonly HashSet<(int actor, int attack, int phase, int cue)> accepted = new HashSet<(int, int, int, int)>();
    private readonly Queue<(int actor, int attack, int phase, int cue)> recent = new Queue<(int, int, int, int)>();

    private void Awake() => output = GetComponent<PresentationOneShot>();

    public void BeginScope()
    {
        if (output == null) output = GetComponent<PresentationOneShot>();
        lastFrame.Clear();
        accepted.Clear();
        recent.Clear();
        Array.Clear(requested, 0, requested.Length);
        output?.BeginScope();
    }

    public void EndScope()
    {
        output?.EndScope();
        lastFrame.Clear();
        accepted.Clear();
        recent.Clear();
    }

    public void SetPaused(bool value) => output?.SetPaused(value);
    public void CollectAudioClips(HashSet<AudioClip> destination)
    {
        if (Clip(Sfx.EmpBurst) is AudioClip burst) destination.Add(burst);
        if (Clip(Sfx.Victory) is AudioClip cleared) destination.Add(cleared);
        for (int i=(int)Sfx.AxeFlight;i<CueCount;i++)
            if (Clip((Sfx)i) is AudioClip clip) destination.Add(clip);
        if (clips == null) return;
        foreach (var clip in clips) if (clip != null) destination.Add(clip);
    }
    public void StopActor(int actorId) => output?.StopActor(actorId);
    public void StopAttack(int actorId, int attackId) => output?.StopAttack(actorId, attackId);
    public void SetAttackPan(int actorId,int attackId,float pan) => output?.SetAttackPan(actorId,attackId,pan);

    // Existing callers keep their API and same-frame impact coalescing.
    public void Play(Sfx id) => Play(id, 0, 0);

    /// <summary>
    /// actorId distinguishes simultaneous Boss cues. A nonzero attackId deduplicates one accepted event;
    /// phase is an event ordinal (for example the shot index within a burst or the slash index in a chain).
    /// With attackId zero, only identical actor/cue requests in the same frame are merged.
    /// </summary>
    public void Play(Sfx id, int actorId, int attackId = 0, int phase = 0)
        => PlayPanned(id,0f,actorId,attackId,phase);

    public void PlayPanned(Sfx id,float pan,int actorId,int attackId,int phase=0,float coverSeconds=0,float level=1f,float pitch=1f)
    {
        int index = (int)id;
        if (output == null || !output.ScopeOpen || AudioListener.pause || output.Paused
            || index < 0 || index >= CueCount) return;
        AudioClip clip = Clip(id);
        if (clip == null) return;
        if (attackId != 0)
        {
            var key = (actorId, attackId, phase, index);
            if (!accepted.Add(key)) return;
            recent.Enqueue(key);
            if (recent.Count > 256) accepted.Remove(recent.Dequeue());
        }
        else
        {
            var key = (actorId, index);
            if (lastFrame.TryGetValue(key, out int frame) && frame == Time.frameCount) return;
            lastFrame[key] = Time.frameCount;
        }
        requested[index]++;
        // No gameplay Random consumption: sound variation must not change tactics or combat outcomes.
        if (id == Sfx.BossBurst || id == Sfx.Footstep || id == Sfx.EnemyHit)
        {
            uint variation = unchecked((uint)(actorId * 397 ^ attackId * 31 ^ phase * 17 ^ requested[index]));
            pitch += ((variation % 7) - 3f) * .01f;
        }
        output.TryPlay(clip, gain * Level(id) * level, Priority(id), pitch, pan, actorId, attackId,coverSeconds);
    }

    public AudioClip Clip(Sfx id)
    {
        if (id == Sfx.Defeat)
        {
            if (defeatCue == null) defeatCue = CreateDefeatCue();
            return defeatCue;
        }
        // The Relay result cue (Thomas, 2026-12-08); the serialized clip stands in if it is missing.
        if (id == Sfx.Victory && (clearedCue != null || (clearedCue = Resources.Load<AudioClip>("UiSfx/UiCleared")) != null))
            return clearedCue;
        if (id == Sfx.EmpBurst) return empBurst != null ? empBurst : empBurst = Resources.Load<AudioClip>("EmpBurst");
        int index = (int)id;
        if (index>=(int)Sfx.AxeFlight && index<CueCount)
        {
            int slot=index-(int)Sfx.AxeFlight;
            return finalBossClips[slot]!=null ? finalBossClips[slot] :
                finalBossClips[slot]=Resources.Load<AudioClip>((index>(int)Sfx.EmpGather ? "CombatSfx/" : "FinalBossSfx/")+id);
        }
        return clips != null && index >= 0 && index < clips.Length ? clips[index] : null;
    }

    // Two quiet, fixed-pitch sine tones: no voice, pitch slide, noise or reverb.
    private static AudioClip CreateDefeatCue()
    {
        const int sampleRate = 44100;
        const float duration = .32f;
        var samples = new float[Mathf.RoundToInt(sampleRate * duration)];
        for (int i = 0; i < samples.Length; i++)
        {
            float time = i / (float)sampleRate;
            bool first = time < .12f;
            float localTime = first ? time : time - .14f;
            float length = first ? .12f : .18f;
            if (localTime < 0f) continue;
            float envelope = Mathf.SmoothStep(0f, 1f, localTime / .008f)
                * Mathf.SmoothStep(0f, 1f, (length - localTime) / .045f);
            samples[i] = .65f * envelope * Mathf.Sin(2f * Mathf.PI * (first ? 220f : 165f) * localTime);
        }
        var clip = AudioClip.Create("Simple defeat cue", samples.Length, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private void OnDestroy()
    {
        if (defeatCue != null) Destroy(defeatCue);
    }

    /// <summary>Gameplay request evidence only; this does not claim an audible listening check.</summary>
    public int Requested(Sfx id)
    {
        int index = (int)id;
        return index >= 0 && index < requested.Length ? requested[index] : 0;
    }

    private static int Priority(Sfx id)
    {
        switch (id)
        {
            case Sfx.BeamLock: return 24;
            case Sfx.EmpBurst: return 40;
            case Sfx.EmpGather: case Sfx.MeteorGround: return 40;
            case Sfx.AxeFlight: case Sfx.AxePlant: case Sfx.AxeCommand: return 48;
            case Sfx.AxeSwing: case Sfx.HeavyFist: case Sfx.JabAir: return 64;
            case Sfx.DrawPrepare: case Sfx.ReturnPrepare: return 32;
            case Sfx.BeamCharge: case Sfx.BeamFire: case Sfx.DashCut: return 48;
            case Sfx.PlayerHurt: case Sfx.Victory: case Sfx.Defeat: case Sfx.RuleTrigger: return 64;
            case Sfx.EnemyHit: case Sfx.Headshot: return 96;
            case Sfx.Footstep: return 224;
            case Sfx.BulletHit: case Sfx.Land: return 192;
            default: return 128;
        }
    }

    private static float Level(Sfx id)
    {
        switch (id)
        {
            // Original player laser mix; handling and other cues keep their tuned levels.
            case Sfx.Shot: return .38f;
            case Sfx.BossBurst: return .38f;
            case Sfx.BulletHit: return .24f;
            case Sfx.EnemyHit: case Sfx.Headshot: return .38f;
            case Sfx.RuleTrigger: return .40f;
            case Sfx.PlayerHurt: return .72f;
            case Sfx.Glitch: return .42f;
            case Sfx.Equip: return .25f;
            case Sfx.Click: return .50f;
            case Sfx.Victory: return .46f; // Tools/make_ui_sfx.py, at this scope's gain of 1
            case Sfx.Defeat: return .40f;
            case Sfx.BeamCharge: return .32f;
            case Sfx.BeamLock: return .60f;
            case Sfx.BeamFire: return .46f;
            case Sfx.EmpBurst: return .65f;
            case Sfx.EmpGather: return .63f;
            case Sfx.AxeFlight: case Sfx.AxeSwing: return .54f;
            case Sfx.AxePlant: return .54f;
            case Sfx.MeteorGround: return .52f;
            case Sfx.AxeCommand: return .55f;
            case Sfx.JabAir: case Sfx.HeavyFist: return .58f;
            case Sfx.DrawPrepare: case Sfx.ReturnPrepare: return .56f;
            case Sfx.CamoEnter: case Sfx.CamoExit: return .23f;
            case Sfx.BladeLight: return .30f;
            case Sfx.BladeHeavy: case Sfx.DashCut: return .42f;
            case Sfx.GuardBlock: return .38f;
            case Sfx.Footstep: return .12f;
            case Sfx.Land: return .15f;
            case Sfx.Reload: return .24f;
            case Sfx.BossDefeat: return .36f;
            default: return 1f; // Keep the original menu/legacy cues' existing mix.
        }
    }
}
