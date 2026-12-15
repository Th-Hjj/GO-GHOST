using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GoGhost.Duel
{
    public sealed partial class DuelGame
    {
        Coroutine startup, preload;
        bool assetsReady;
        string assetsFailure;
        // Upload is a fixed scan: two passes of the line, then one flash.
        const float UploadSeconds = 2.1f, UploadFinishSeconds = .32f;
        const float PreloadStallSeconds = 30f;
        double preloadProgressAt;
        internal float StartupProgress { get; private set; } = -1f;
        internal bool StartupFailed { get; private set; }

        // Voice and sound load while the player draws, a few milliseconds a frame, so Upload never waits on them.
        void BeginPreload()
        {
            if (preload != null) StopCoroutine(preload);
            assetsReady = false;
            assetsFailure = null;
            preloadProgressAt = Time.realtimeSinceStartupAsDouble;
            preload = StartCoroutine(PreloadAssets());
        }

        internal void StartGame()
        {
            if (Phase != DuelPhase.CharacterCreation || DeveloperToolsOpen || startup != null) return;
            StartupFailed = false;
            SetStartupProgress(0f);
            startup = StartCoroutine(PrepareGame());
        }

        void SetStartupProgress(float value)
        {
            StartupProgress = value;
            ui.ShowStartupProgress(value);
        }

        IEnumerator PrepareGame()
        {
            // StartCoroutine runs up to the first yield before assigning its handle.
            // Never finish a failed upload synchronously and leave a stale handle.
            yield return null;
            if (!assetsReady && preload == null) BeginPreload();
            float started = Time.unscaledTime;
            while (true)
            {
                if (assetsFailure != null) { FailStartup(assetsFailure); yield break; }
                if (!assetsReady && Time.realtimeSinceStartupAsDouble - preloadProgressAt >= PreloadStallSeconds)
                {
                    if (preload != null) StopCoroutine(preload);
                    preload = null;
                    FailStartup("Audio loading stopped making progress.");
                    yield break;
                }
                float part = (Time.unscaledTime - started) / UploadSeconds;
                if (part >= 1 && assetsReady) break;
                SetStartupProgress(Mathf.Min(part, .99f));
                yield return null;
            }
            SetStartupProgress(1f);
            yield return new WaitForSecondsRealtime(UploadFinishSeconds);
            startup = null;
            CompleteCharacterCreation();
        }

        IEnumerator PreloadAssets()
        {
            // "Who are you?" and its three words land first.
            yield return new WaitForSecondsRealtime(1.5f);
            float frame = Time.realtimeSinceStartup;
            var clips = new HashSet<AudioClip>();
            sounds?.CollectAudioClips(clips);
            music?.CollectAudioClips(clips);
            // The prefabs and their visual dependencies are direct references in the loaded
            // duel scene. Only their audio sample data can still be pending.
            foreach (var prefab in new[] { combatPrefab, gunnerPrefab, swordsmanPrefab })
            {
                if (prefab == null) { PreloadFailed("Missing encounter prefab."); yield break; }
                foreach (var set in prefab.GetComponentsInChildren<SfxSet>(true)) set.CollectAudioClips(clips);
            }
            // On Web, waiting one frame per voice line can leave Upload at 99% for
            // many seconds. Keep a small batch in flight and consume it in order.
            var lines = VoiceStudioCatalog.Current.lines;
            const int batchSize = 12;
            var pending = new ResourceRequest[batchSize];
            for (int first = 0; first < lines.Length; first += batchSize)
            {
                int count = Mathf.Min(batchSize, lines.Length - first);
                for (int i = 0; i < count; i++)
                {
                    string key = lines[first + i].key;
                    pending[i] = handler.TryGetLine(key, out _) ? null : Resources.LoadAsync<AudioClip>(key);
                }
                for (int i = 0; i < count; i++)
                {
                    preloadProgressAt = Time.realtimeSinceStartupAsDouble;
                    var entry = lines[first + i];
                    if (!handler.TryGetLine(entry.key, out var clip))
                    {
                        var request = pending[i];
                        if (request != null && !request.isDone)
                        {
                            yield return request;
                            frame = Time.realtimeSinceStartup;
                        }
                        clip = request?.asset as AudioClip;
                        if (clip == null) { PreloadFailed("Missing voice line " + entry.key); yield break; }
                        handler.CacheLine(entry.key, clip);
                    }
                    if (entry.profileMission > 0) preparationVoice.CacheLine(entry.key, clip);
                    clips.Add(clip);
                }
            }
            foreach (var clip in clips)
            {
                preloadProgressAt = Time.realtimeSinceStartupAsDouble;
                if (clip.loadState == AudioDataLoadState.Loaded) continue;
                if (Time.realtimeSinceStartup - frame > .004f) { yield return null; frame = Time.realtimeSinceStartup; }
                if (clip.loadState != AudioDataLoadState.Loading && !clip.LoadAudioData())
                { PreloadFailed("Could not load " + clip.name); yield break; }
                while (clip.loadState == AudioDataLoadState.Loading) { yield return null; frame = Time.realtimeSinceStartup; }
                if (clip.loadState != AudioDataLoadState.Loaded)
                { PreloadFailed("Could not prepare " + clip.name); yield break; }
            }
            assetsReady = true;
            preload = null;
        }

        void PreloadFailed(string reason)
        {
            preload = null;
            assetsFailure = reason;
        }

        void FailStartup(string reason)
        {
            Debug.LogWarning("Start Game: " + reason, this);
            startup = null;
            StartupProgress = -1f;
            StartupFailed = true;
            ui.Show();
        }
    }
}
