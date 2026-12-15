using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GoGhost.Duel
{
    // Override UI, stage 7: Settings, Key Bindings, Credits, the New Game confirmation and the flashing-lights notice.
    public sealed partial class DuelUI
    {
        enum OverlayPage { None, Settings, Bindings, Confirm, Notice, Difficulty }
        OverlayPage overlay;
        static readonly GameDifficulty[] DifficultyOptions = { GameDifficulty.Easy, GameDifficulty.Normal, GameDifficulty.Hard };
        GameDifficulty newRunDifficulty;
        bool newRunTutorial;
        GameDifficulty? titleDifficulty;
        int listeningBinding = -1, listeningSince;
        // Typing the name must not open the menu when Pause is bound to a letter.
        public bool TextEntryFocused => EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null
            && EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>() is TMP_InputField field && field.isFocused;
        internal bool OverlayOpen => overlay != OverlayPage.None;
        // Escape first closes an overlay or the rule being edited; only then does it open the menu.
        internal bool EscapeClaimed => game.Phase == DuelPhase.Configure && !game.Paused && selectorRow >= 0
            && GameSettings.BindingPath(GameSettings.Pause) == "<Keyboard>/escape";

        void OpenOverlay(OverlayPage value)
        {
            if (value == OverlayPage.Settings && game.Phase == DuelPhase.Menu) titleDifficulty = game.ReadTitleDifficulty();
            if (value == OverlayPage.Difficulty)
            {
                newRunDifficulty = GameDifficulty.Normal;
                newRunTutorial = true;
            }
            overlay = value; listeningBinding = -1; resolutionOpen = false; Show();
        }
        void CloseOverlay()
        {
            listeningBinding = -1;
            // Esc or Back with the resolution list open closes the list first.
            if (resolutionOpen) { resolutionOpen = false; Show(); return; }
            // Key Bindings opened from the menu goes back to the menu; opened from Settings, back to Settings.
            overlay = overlay == OverlayPage.Bindings && !bindingsFromMenu ? OverlayPage.Settings : OverlayPage.None;
            bindingsFromMenu = false;
            Show();
        }

        RectTransform OvOverlayFrame(string title, bool back = true)
        {
            page.sizeDelta = (Vector2)layoutScreen / canvas.GetComponent<Canvas>().scaleFactor;
            // Opaque over a paused fight too: the arena must not show through the rows.
            OvFill(page, OverridePalette.Ink);
            var frame = OvFrame();
            // The flashing-lights notice stays a still screen.
            bool still = overlay == OverlayPage.Notice;
            if (back)
                OvButton("« Back", frame, At(56, 44, 170, 52), new Vector2(170, 52), CloseOverlay, OverrideButtonKind.Tertiary, 30,
                    enterDelay: Enter(0), align: TextAlignmentOptions.Capline).name = "OverlayBack";
            if (title != null)
            {
                OvArrive(OvText(title, frame, new Vector2(56 + 600 - 800, 450 - 122 - 56), new Vector2(1200, 112), 112, OverridePalette.Text,
                    TextAlignmentOptions.CaplineLeft, true, -.5f), new Vector2(-120, 0), 0);
                OvArrive(OvPageRule(frame, 244), Vector2.zero, 1);
            }
            // Everything under the heading arrives as one block.
            var content = Rect("Content", frame, Vector2.zero, new Vector2(1600, 900));
            if (!still) OvArrive(content, new Vector2(0, -28), 2);
            return content;
        }

        void BuildOverrideOverlay()
        {
            switch (overlay)
            {
                case OverlayPage.Settings: BuildOverrideSettings(); break;
                case OverlayPage.Bindings: BuildOverrideBindings(); break;
                case OverlayPage.Confirm: BuildOverrideConfirm(); break;
                case OverlayPage.Notice: BuildOverrideNotice(); break;
                case OverlayPage.Difficulty: BuildDifficultySelection(); break;
            }
        }

        Button OvToggle(string name, string label, RectTransform frame, float left, float top, float width, bool selected, UnityEngine.Events.UnityAction click)
        {
            return OvOption(name, label, frame, At(left, top, width, 52), new Vector2(width, 52), click,
                selected ? OverridePalette.Text : OverridePalette.Surface, selected ? OverridePalette.Ink : OverridePalette.Text, 30, -1, -1,
                align: TextAlignmentOptions.Capline);
        }

        // Two columns of rows under group headings, as on S1 of the design canvas.
        const float SettingsLeft = 56, SettingsRight = 832, SettingsWidth = 712, SettingsRow = 68, SettingsPitch = 78;
        bool resolutionOpen;

        void OvSettingsGroup(string title, RectTransform frame, float left, float top)
        {
            OvText(title, frame, At(left, top, 400, 24), new Vector2(400, 24), 24, OverridePalette.TextDim, TextAlignmentOptions.CaplineLeft, false, 4);
        }

        // One setting on a slab that lights under the pointer. Its controls are its children, so the row stays lit over them.
        RectTransform OvSettingsRow(string label, RectTransform frame, float left, float top)
        {
            var row = Rect(label + " row", frame, At(left, top, SettingsWidth, SettingsRow), new Vector2(SettingsWidth, SettingsRow));
            var slab = row.gameObject.AddComponent<SlabGraphic>();
            slab.color = OverridePalette.Surface;
            row.gameObject.AddComponent<SettingRow>().Slab = slab;
            OvText(label, row, new Vector2(-SettingsWidth / 2 + 34 + 170, 0), new Vector2(340, SettingsRow), 34, OverridePalette.Text,
                TextAlignmentOptions.CaplineLeft, false, 1);
            return row;
        }

        Button OvChip(string name, string label, RectTransform row, float centre, float width, bool selected, UnityEngine.Events.UnityAction click)
        {
            return OvOption(name, label, row, new Vector2(centre, 0), new Vector2(width, 44), click,
                selected ? OverridePalette.Text : OverridePalette.Neutral, selected ? OverridePalette.Ink : OverridePalette.TextDim, 28, -1, -1,
                OverridePalette.Neutral, TextAlignmentOptions.Capline);
        }

        void OvOnOff(string name, RectTransform row, bool on, System.Action<bool> set)
        {
            OvChip(name + "On", "On", row, 194, 84, on, () => set(true));
            OvChip(name + "Off", "Off", row, 284, 84, !on, () => set(false));
        }

        // Ten cells that are one control: press or drag anywhere along them, and the left end is zero.
        void OvVolume(string label, int group, RectTransform frame, float top)
        {
            var row = OvSettingsRow(label, frame, SettingsLeft, top);
            const float cell = 30, step = 34, width = 336;
            var hit = Rect(label + "Bar", row, new Vector2(86, 0), new Vector2(width + 16, SettingsRow));
            hit.gameObject.AddComponent<Image>().color = Color.clear;
            var bar = hit.gameObject.AddComponent<VolumeBar>();
            bar.Row = row.GetComponent<SettingRow>();
            bar.Cells = new SlabGraphic[GameSettings.Steps];
            for (int i = 0; i < bar.Cells.Length; i++)
            {
                var graphic = Rect("Cell", hit, new Vector2(-width / 2 + cell / 2 + i * step, 0), new Vector2(cell, 36)).gameObject.AddComponent<SlabGraphic>();
                graphic.raycastTarget = false;
                bar.Cells[i] = graphic;
            }
            bar.Value = OvText("0", row, new Vector2(294, 0), new Vector2(64, SettingsRow), 36, OverridePalette.TextDim, TextAlignmentOptions.CaplineRight);
            bar.Left = -width / 2; bar.Width = width;
            bar.Changed = level => { SetVolume(group, level); PlayUiHover(); };
            bar.Released = () => { GameSettings.Save(); if (group == 3) PlayVoiceCheck(); };
            bar.Set(group == 0 ? GameSettings.Master : group == 1 ? GameSettings.Music : group == 2 ? GameSettings.Effects : GameSettings.Voice);
        }

        void BuildOverrideSettings()
        {
            var frame = OvOverlayFrame("Settings");
            const float top = 286, first = top + 38, groupGap = 28;
            OvSettingsGroup("Audio", frame, SettingsLeft, top);
            string[] audio = { "Master", "Music", "Effects", "Voice" };
            for (int i = 0; i < audio.Length; i++) OvVolume(audio[i], i, frame, first + i * SettingsPitch);
            float y = first + (audio.Length - 1) * SettingsPitch + SettingsRow + groupGap;
            OvSettingsGroup("Controls", frame, SettingsLeft, y);
            var keys = OvButton("Key Bindings", frame, At(SettingsLeft, y + 38, SettingsWidth, SettingsRow), new Vector2(SettingsWidth, SettingsRow),
                () => OpenOverlay(OverlayPage.Bindings), OverrideButtonKind.Tertiary, 34, true);
            keys.name = "KeyBindings";
            var keysSlab = keys.GetComponent<SlabButton>();
            keysSlab.Fill = OverridePalette.Surface;
            // The label starts where the row labels start.
            keysSlab.Label.rectTransform.sizeDelta = new Vector2(SettingsWidth - 68, SettingsRow);

            OvSettingsGroup("Display", frame, SettingsRight, top);
            y = first;
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            if (web) GameSettings.Fullscreen = Screen.fullScreen;
            OvOnOff("Fullscreen", OvSettingsRow("Fullscreen", frame, SettingsRight, y), GameSettings.Fullscreen, on => SetDisplay(on, GameSettings.VSync));
            float listTop = 0;
            if (!web)
            {
                y += SettingsPitch;
                var row = OvSettingsRow("Resolution", frame, SettingsRight, y);
                var current = CurrentResolution();
                Color fill = resolutionOpen ? OverridePalette.Signal : OverridePalette.Neutral;
                OvOption("Resolution", current.x + " × " + current.y, row, new Vector2(201, 0), new Vector2(250, 44), () => { resolutionOpen = !resolutionOpen; Show(); },
                    fill, resolutionOpen ? OverridePalette.Ink : OverridePalette.Text, 28, -1, -1, fill, TextAlignmentOptions.Capline);
                listTop = y + SettingsRow + 4;
                y += SettingsPitch;
                OvOnOff("VSync", OvSettingsRow("VSync", frame, SettingsRight, y), GameSettings.VSync, on => SetDisplay(GameSettings.Fullscreen, on));
            }
            y += SettingsRow + groupGap;
            OvSettingsGroup("Accessibility", frame, SettingsRight, y);
            y += 38;
            OvOnOff("ReduceFlashing", OvSettingsRow("Reduce Flashing", frame, SettingsRight, y), GameSettings.ReduceFlashing, SetReduceFlashing);
            BuildDifficultySetting(frame, y + SettingsRow + groupGap);
            if (resolutionOpen && !web) BuildResolutionList(frame, listTop);
        }

        static Vector2Int CurrentResolution() => new Vector2Int(GameSettings.Width > 0 ? GameSettings.Width : Screen.width,
            GameSettings.Height > 0 ? GameSettings.Height : Screen.height);

        // The sizes the display reports in its own shape, largest seven: a list the page can hold and pick from directly.
        static System.Collections.Generic.List<Vector2Int> ResolutionChoices()
        {
            var all = new System.Collections.Generic.List<Vector2Int>();
            foreach (var mode in Screen.resolutions)
            {
                var size = new Vector2Int(mode.width, mode.height);
                if (!all.Contains(size)) all.Add(size);
            }
            float aspect = Display.main.systemWidth / (float)Mathf.Max(1, Display.main.systemHeight);
            var matching = all.FindAll(size => size.y >= 720 && Mathf.Abs(size.x / (float)size.y - aspect) < aspect * .01f);
            var sizes = matching.Count >= 2 ? matching : all;
            sizes.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            if (sizes.Count > 7) sizes.RemoveRange(0, sizes.Count - 7);
            return sizes;
        }

        void BuildResolutionList(RectTransform frame, float top)
        {
            var sizes = ResolutionChoices();
            if (sizes.Count == 0) return;
            var current = CurrentResolution();
            // A click anywhere else closes the list.
            var away = Rect("ResolutionAway", frame, Vector2.zero, new Vector2(ScreenSpan, ScreenSpan));
            away.gameObject.AddComponent<Image>().color = Color.clear;
            var close = away.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            close.onClick.AddListener(() => { resolutionOpen = false; Show(); });
            // No panel: the rest of the column goes dark and the sizes stand alone in a column under the chip.
            // The chip's lower edge is 16 above this top, so starting 4 higher puts the same gap above the first size.
            const float width = 250, option = 48, gap = 12, shadeLeft = SettingsRight - 20, shadeWidth = SettingsWidth + 40;
            float rowTop = top - SettingsRow - 4, left = SettingsRight + 432, above = rowTop - 5 - 270, below = 900 - (rowTop + SettingsRow + 5);
            var shade = new Color(OverridePalette.Ink.r, OverridePalette.Ink.g, OverridePalette.Ink.b, .78f);
            Image(frame, At(shadeLeft, 270, shadeWidth, above), new Vector2(shadeWidth, above), shade);
            Image(frame, At(shadeLeft, rowTop + SettingsRow + 5, shadeWidth, below), new Vector2(shadeWidth, below), shade);
            // The dimmed controls under the column would show in the gaps between the sizes.
            float listHeight = sizes.Count * option + (sizes.Count - 1) * gap;
            Image(frame, At(left, top - 4, width, listHeight), new Vector2(width, listHeight), OverridePalette.Ink);
            for (int i = 0; i < sizes.Count; i++)
            {
                var size = sizes[i];
                Color fill = size == current ? OverridePalette.Text : OverridePalette.SurfaceHover;
                OvOption("Resolution" + size.x + "x" + size.y, size.x + " × " + size.y, frame,
                    At(left, top - 4 + i * (option + gap), width, option), new Vector2(width, option), () => SetResolution(size),
                    fill, size == current ? OverridePalette.Ink : OverridePalette.Text, 30, -1, -1, fill, TextAlignmentOptions.Capline);
            }
        }

        void BuildDifficultySelection()
        {
            var frame = OvOverlayFrame("Difficulty");
            for (int i = 0; i < DifficultyOptions.Length; i++)
            {
                var option = DifficultyOptions[i];
                bool selected = option == newRunDifficulty;
                OvOption("Choose" + option, option.ToString(), frame, At(56 + i * 504, 356, 480, 116), new Vector2(480, 116),
                    () => { newRunDifficulty = option; Show(); }, selected ? OverridePalette.Text : OverridePalette.Surface,
                    selected ? OverridePalette.Ink : OverridePalette.Text, 68, Enter(2 + i), -1, align: TextAlignmentOptions.Capline);
            }
            BuildNewRunTutorial(frame);
            OvButton("Continue", frame, At(56, 646, 420, 76), new Vector2(420, 76), () =>
            {
                overlay = OverlayPage.None;
                game.StartNewRun(newRunDifficulty, newRunTutorial);
            }, OverrideButtonKind.Primary, 48, true, Enter(5)).name = "ConfirmDifficulty";
        }

        void BuildNewRunTutorial(RectTransform frame)
        {
            const float top = 530;
            OvText("Tutorial", frame, At(60, top, 172, 52), new Vector2(172, 52), 36,
                OverridePalette.TextDim, TextAlignmentOptions.CaplineLeft, false, 1);
            var buttons = new SlabButton[2];
            for (int i = 0; i < buttons.Length; i++)
            {
                bool on = i == 0;
                var button = OvToggle(on ? "TutorialOn" : "TutorialOff", on ? "On" : "Off",
                    frame, 236 + i * 124, top, 116, on == newRunTutorial, () => SelectTutorial(on));
                buttons[i] = button.GetComponent<SlabButton>();
            }

            void SelectTutorial(bool on)
            {
                if (newRunTutorial == on) return;
                newRunTutorial = on;
                var selected = buttons[on ? 0 : 1];
                var other = buttons[on ? 1 : 0];
                selected.Sweep(selected.Fill, selected.Ink);
                selected.Fill = OverridePalette.Text;
                selected.Ink = OverridePalette.Ink;
                other.Fill = OverridePalette.Surface;
                other.Ink = OverridePalette.Text;
            }
        }

        void BuildDifficultySetting(RectTransform frame, float top)
        {
            bool title = game.Phase == DuelPhase.Menu;
            if ((title && !titleDifficulty.HasValue) || (game.Phase == DuelPhase.Complete && game.Wave == DuelGame.FinalBossWave)) return;
            GameDifficulty selected = title ? titleDifficulty.Value : game.GhostArena ? GameDifficulty.Normal : game.Difficulty;
            OvSettingsGroup("Difficulty", frame, SettingsRight, top);
            bool locked = !title && !game.CanChangeDifficulty;
            const float gap = 8;
            float width = (SettingsWidth - gap * 2) / 3;
            for (int i = 0; i < DifficultyOptions.Length; i++)
            {
                var option = DifficultyOptions[i];
                bool on = option == selected;
                var size = new Vector2(width, SettingsRow);
                var pos = At(SettingsRight + i * (width + gap), top + 38, width, SettingsRow);
                if (locked)
                {
                    // Locked through an encounter: the three stay in place, dark, with the run's difficulty a step lighter.
                    var slab = Rect("Locked" + option, frame, pos, size).gameObject.AddComponent<SlabGraphic>();
                    slab.color = on ? OverridePalette.Neutral : OverridePalette.DisabledFill; slab.raycastTarget = false;
                    var label = OvText(option.ToString(), slab.transform, Vector2.zero, size, 38, on ? OverridePalette.TextDim : OverridePalette.Disabled,
                        TextAlignmentOptions.Capline, false, 1);
                    if (on) label.name = "LockedDifficulty";
                    continue;
                }
                OvOption("SetDifficulty" + option, option.ToString(), frame, pos, size, () =>
                {
                    if (option == selected) return;
                    if (game.SetDifficulty(option) && title) titleDifficulty = option;
                    Show();
                }, on ? OverridePalette.Text : OverridePalette.Surface, on ? OverridePalette.Ink : OverridePalette.Text, 38, -1, -1,
                    align: TextAlignmentOptions.Capline);
            }
        }

        // Called for every step of a drag: the page is not rebuilt, and the value is saved when the bar is let go.
        void SetVolume(int group, int value)
        {
            value = Mathf.Clamp(value, 0, GameSettings.Steps);
            if (group == 0) GameSettings.Master = value;
            else if (group == 1) GameSettings.Music = value;
            else if (group == 2) GameSettings.Effects = value;
            else GameSettings.Voice = value;
            GameSettings.Apply(false);
            if (voiceCheck != null) voiceCheck.volume = VoiceStudioCatalog.Current.Volume(false) * GameSettings.VoiceScale;
        }

        // Happy tries her voice at the level just set: one of three lines in turn, heard and not shown.
        static readonly string[] VoiceChecks = { "Handler/VoiceCheckMic", "Handler/VoiceCheckHello", "Handler/VoiceCheckLoud" };
        AudioSource voiceCheck;
        int nextVoiceCheck;

        void PlayVoiceCheck()
        {
            // A story line that is being spoken keeps the floor.
            if (GameSettings.Voice <= 0 || game.ConfigurationVoice != null && game.ConfigurationVoice.Audible) return;
            var clip = Resources.Load<AudioClip>(VoiceChecks[nextVoiceCheck]);
            if (clip == null) return;
            nextVoiceCheck = (nextVoiceCheck + 1) % VoiceChecks.Length;
            if (voiceCheck == null)
            {
                voiceCheck = gameObject.AddComponent<AudioSource>();
                voiceCheck.playOnAwake = false; voiceCheck.spatialBlend = 0; voiceCheck.priority = 32;
                // The menu over a fight pauses the listener; Settings is open exactly then.
                voiceCheck.ignoreListenerPause = true;
            }
            voiceCheck.Stop();
            voiceCheck.clip = clip;
            voiceCheck.volume = VoiceStudioCatalog.Current.Volume(false) * GameSettings.VoiceScale;
            voiceCheck.Play();
        }

        void SetDisplay(bool fullscreen, bool vsync)
        {
            GameSettings.Fullscreen = fullscreen; GameSettings.VSync = vsync;
            GameSettings.Apply(true);
            GameSettings.Save();
            Show();
        }

        void SetResolution(Vector2Int size)
        {
            GameSettings.Width = size.x; GameSettings.Height = size.y;
            GameSettings.Apply(true);
            GameSettings.Save();
            resolutionOpen = false;
            Show();
        }

        void SetReduceFlashing(bool value)
        {
            GameSettings.ReduceFlashing = value;
            GameSettings.Save();
            Show();
        }


        void BuildOverrideBindings()
        {
            var frame = OvOverlayFrame("Key Bindings");
            for (int i = 0; i < GameSettings.BindingNames.Length; i++)
            {
                int index = i;
                float top = 268 + i * 56;
                bool listening = listeningBinding == i;
                OvText(GameSettings.BindingNames[i], frame, At(60, top, 320, 48), new Vector2(320, 48), 34, OverridePalette.Text, TextAlignmentOptions.CaplineLeft, false, 1);
                var key = OvOption("Binding" + i, listening ? "Press a key" : GameSettings.BindingLabel(i), frame, At(400, top, 300, 48), new Vector2(300, 48),
                    () => { listeningBinding = index; listeningSince = Time.frameCount; Show(); },
                    listening ? OverridePalette.Signal : OverridePalette.Text, OverridePalette.Ink, 30, -1, -1);
                key.GetComponent<SlabButton>().Label.alignment = TextAlignmentOptions.Capline;
            }
            OvButton("Reset to Defaults", frame, At(56, 740, 400, 64), new Vector2(400, 64), () => { listeningBinding = -1; GameSettings.ResetBindings(); Show(); },
                OverrideButtonKind.Tertiary, 36).name = "ResetBindings";
        }

        // The next key or mouse button is bound. Esc cancels listening.
        void UpdateOverlayInput()
        {
            if (overlay == OverlayPage.Settings && Application.platform == RuntimePlatform.WebGLPlayer
                && GameSettings.Fullscreen != Screen.fullScreen)
            {
                GameSettings.Fullscreen = Screen.fullScreen;
                Show();
            }
            // Leaving Settings cuts the voice check off.
            if (overlay != OverlayPage.Settings && voiceCheck != null && voiceCheck.isPlaying) voiceCheck.Stop();
            if (!OverlayOpen) return;
            var keyboard = Keyboard.current;
            if (listeningBinding < 0)
            {
                if (overlay != OverlayPage.Notice && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) CloseOverlay();
                return;
            }
            if (Time.frameCount <= listeningSince + 1) return;
            string path = null;
            if (keyboard != null)
                foreach (var key in keyboard.allKeys)
                    if (key != null && key.wasPressedThisFrame) { path = "<Keyboard>/" + key.name; break; }
            var mouse = Mouse.current;
            if (path == null && mouse != null)
                path = mouse.leftButton.wasPressedThisFrame ? "<Mouse>/leftButton" : mouse.rightButton.wasPressedThisFrame ? "<Mouse>/rightButton"
                    : mouse.middleButton.wasPressedThisFrame ? "<Mouse>/middleButton" : null;
            if (path == null) return;
            int index = listeningBinding;
            // S stays Drop Through, and a mouse button for Pause would turn every click into the menu: keep listening.
            // A swap would hand Pause this action's mouse button just the same.
            bool mouseToPause = index == GameSettings.Pause ? path.StartsWith("<Mouse>")
                : GameSettings.BindingPath(GameSettings.Pause) == path && GameSettings.BindingPath(index).StartsWith("<Mouse>");
            if (path == "<Keyboard>/s" || mouseToPause) return;
            listeningBinding = -1;
            if (path != "<Keyboard>/escape") GameSettings.Bind(index, path);
            Show();
        }

        void BuildOverrideConfirm()
        {
            var frame = OvOverlayFrame(null, false);
            OvText("Start a new game?", frame, new Vector2(180 + 600 - 800, 450 - 330), new Vector2(1200, 150), 150, OverridePalette.Text,
                TextAlignmentOptions.CaplineLeft, true, -.5f);
            OvBodyAt("Your saved run will be replaced.", frame, At(186, 430, 1100, 44), new Vector2(1100, 44), 26, QuietCardText);
            OvButton("Cancel", frame, At(180, 520, 440, 96), new Vector2(440, 96), CloseOverlay, OverrideButtonKind.Primary, 62).name = "ConfirmCancel";
            OvButton("New Game", frame, At(180, 632, 300, 68), new Vector2(300, 68), () => OpenOverlay(OverlayPage.Difficulty),
                OverrideButtonKind.Secondary, 40).name = "ConfirmNewGame";
        }

        void BuildOverrideNotice()
        {
            var frame = OvOverlayFrame(null, false);
            OvText("Flashing Lights", frame, new Vector2(180 + 600 - 800, 450 - 280 - 75), new Vector2(1200, 150), 150, OverridePalette.Text,
                TextAlignmentOptions.CaplineLeft, true, -.5f);
            OvBodyAt("This game contains flashing lights and fast screen effects.", frame, At(186, 452, 1100, 44), new Vector2(1100, 44), 28, QuietCardText);
            OvButton("Continue", frame, At(180, 540, 440, 96), new Vector2(440, 96), () => AcknowledgeNotice(OverlayPage.None), OverrideButtonKind.Primary, 62).name = "NoticeContinue";
            OvButton("Settings", frame, At(180, 652, 240, 64), new Vector2(240, 64), () => AcknowledgeNotice(OverlayPage.Settings), OverrideButtonKind.Tertiary, 38).name = "NoticeSettings";
        }

        void AcknowledgeNotice(OverlayPage next)
        {
            GameSettings.NoticeSeen = true;
            GameSettings.Save();
            OpenOverlay(next);
        }

        // New Game replaces a saved run only after the player confirms.
        void RequestNewGame()
        {
            if (GameSave.Exists) OpenOverlay(OverlayPage.Confirm);
            else OpenOverlay(OverlayPage.Difficulty);
        }
    }

    // A settings row lights while the pointer is anywhere on it, its controls included.
    public sealed class SettingRow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public SlabGraphic Slab;
        bool hovered;
        float hover;
        public float Hover => hover;

        void OnEnable() { hovered = false; hover = 0; }
        public void OnPointerEnter(PointerEventData data) => hovered = true;
        public void OnPointerExit(PointerEventData data) => hovered = false;

        void LateUpdate()
        {
            if (Slab == null) return;
            hover = Mathf.MoveTowards(hover, hovered ? 1 : 0, Time.unscaledDeltaTime / (hovered ? .07f : .18f));
            Slab.color = Color.Lerp(OverridePalette.Surface, OverridePalette.SurfaceHover, hover);
        }
    }

    // A volume as ten cells: a press or a drag sets the level from where the pointer is, zero at the left end.
    public sealed class VolumeBar : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
    {
        public SlabGraphic[] Cells;
        public TMP_Text Value;
        // The cells' left edge and total width in this rect.
        public float Left, Width;
        public System.Action<int> Changed;
        public System.Action Released;
        // Filled cells rest grey and turn white while the pointer is on this bar's row.
        public SettingRow Row;
        int level;
        bool held;

        public void Set(int value) { level = value; Refresh(); }
        public void OnInitializePotentialDrag(PointerEventData data) => data.useDragThreshold = false;

        public void OnPointerDown(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left) return;
            held = true;
            Follow(data);
            Refresh();
        }

        public void OnDrag(PointerEventData data) { if (held) Follow(data); }
        public void OnPointerUp(PointerEventData data) => Release();
        void OnDisable() => Release();

        void Release()
        {
            if (!held) return;
            held = false;
            Refresh();
            Released?.Invoke();
        }

        void Follow(PointerEventData data)
        {
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, data.position, data.pressEventCamera, out var point)) return;
            // The padding at the left is mute. Each band up to the next gap fills its cell.
            int next = Mathf.Clamp(Mathf.CeilToInt((point.x - Left) / Width * Cells.Length), 0, Cells.Length);
            if (next == level) return;
            level = next;
            Changed?.Invoke(level);
            Refresh();
        }

        void LateUpdate() { if (Cells != null && Value != null) Refresh(); }

        void Refresh()
        {
            Color lit = Color.Lerp(OverridePalette.TextDim, OverridePalette.Text, Row != null ? Row.Hover : 0);
            for (int i = 0; i < Cells.Length; i++)
                Cells[i].color = i >= level ? OverridePalette.Neutral : held ? OverridePalette.Signal : lit;
            string text = (level * 10).ToString();
            if (Value.text != text) Value.text = text;
            Value.color = held ? OverridePalette.SignalText : lit;
        }
    }
}
