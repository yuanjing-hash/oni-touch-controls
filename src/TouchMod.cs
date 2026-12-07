using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace OniTouchControls
{
    public sealed class TouchMod : KMod.UserMod2
    {
        private const string ExistingTouchMod = "XiaoQvan.TouchOptimization";

        public override void OnAllModsLoaded(Harmony harmony, IReadOnlyList<KMod.Mod> mods)
        {
            base.OnAllModsLoaded(harmony, mods);
            if (Application.platform != RuntimePlatform.WindowsPlayer)
                return;

            var text = new TouchText(Localization.GetCurrentLanguageCode());
            foreach (KMod.Mod mod in mods)
            {
                if (mod.staticID == ExistingTouchMod && mod.IsEnabledForActiveDlc())
                {
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] " + text.Select(
                        "停用 ONI Touch Optimization 后重启游戏，即可启用殖民地触控。",
                        "Disable ONI Touch Optimization and restart the game to use ONI Touch Controls."));
                    return;
                }
            }

            var host = new GameObject("ONI Touch Controls");
            UnityEngine.Object.DontDestroyOnLoad(host);
            try
            {
                bool hoverAvailable = false;
                try
                {
                    hoverAvailable = TouchHoverCard.Install(harmony);
                }
                catch (Exception error)
                {
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] " + text.Select("无法启用触控悬浮信息卡：", "Could not enable touch hover cards: ") + error.Message);
                }
                try
                {
                    GameTouchActions.InstallBuildFocus(harmony);
                }
                catch (Exception error)
                {
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] " + text.Select("无法锁定触控建造预览：", "Could not keep the touch build preview focused: ") + error.Message);
                }
                host.AddComponent<TouchRuntime>().Initialize(hoverAvailable, text);
            }
            catch (Exception error)
            {
                UnityEngine.Object.Destroy(host);
                UnityEngine.Debug.LogError("[ONI Touch Controls] " + text.Select("无法初始化殖民地触控：", "Could not initialize the touch mod: ") + error);
            }
        }
    }

    public sealed class TouchRuntime : MonoBehaviour
    {
        private TouchPreferences preferences;
        private TouchText text;
        private TouchSettings settings;
        private TouchHud hud;
        private GameTouchActions game;
        private TouchGestureRecognizer recognizer;
        private WindowsTouchSource source;
        private System.Action<TouchContact> feed;
        private double nextAttach;
        private double nextStatus;
        private double saveAt = -1d;
        private bool focused = true;
        private bool attachedLogged;
        private bool shownInGame;
        private bool hoverAvailable;
        private double newestTouchDown = double.NegativeInfinity;
        private bool hasTouchHover;
        private bool mouseTookBuildInput;
        private double buildTouchAfter = double.NegativeInfinity;
        private bool diagnosticsFeed;
        private TouchContact? diagnosticContact;
        private Vector3 diagnosticMousePosition;
        private string diagnosticGesture;

        internal void Initialize(bool enableHover, TouchText text)
        {
            this.text = text;
            preferences = new TouchPreferences(Util.RootFolder());
            settings = preferences.Load();
            hud = new TouchHud(settings, RunCommand, SettingsChanged, text);
            game = new GameTouchActions(settings, hud, text);
            recognizer = new TouchGestureRecognizer(settings, game);
            hoverAvailable = enableHover;
            if (hoverAvailable)
                game.OnMapTap = TrackTouchHover;
            feed = CaptureAndFeed;
            ConfigureDiagnosticFeed();
            shownInGame = false;
            hud.SetInGame(false);
        }

        private void Update()
        {
            if (settings == null)
                return;

            double now = WindowsTouchSource.Now;
            bool inGame = Game.Instance != null;
            if (inGame != shownInGame)
            {
                ResetGesture();
                shownInGame = inGame;
            }
            hud.SetInGame(inGame);

            if (Input.GetKey(KeyCode.LeftControl) && Input.GetKey(KeyCode.LeftShift) && Input.GetKeyDown(KeyCode.F8))
            {
                settings.Enabled = !settings.Enabled;
                hud.RefreshSettings();
                SettingsChanged();
            }

            if (!settings.Enabled && source != null)
                ReleaseInput();
            else if (settings.Enabled && focused)
                UpdateInput(now);

            bool canPlace = false;
            bool canRotate = false;
            if (hud.HasOpenDialog)
                game.ClearTouchBuildPlan();
            bool showBuild = inGame && settings.Enabled && focused && !hud.HasOpenDialog &&
                game.GetBuildContext(out canPlace, out canRotate);
            hud.SetBuildContext(showBuild, canPlace, canRotate);

            if (now >= nextStatus)
            {
                nextStatus = now + .25d;
                if (settings.Diagnostics)
                {
                    string status = source != null && focused ? source.GetDisplayStatus(text) : null;
                    hud.SetInputDiagnostics(status, source?.ActiveCount ?? 0, diagnosticContact, diagnosticMousePosition,
                        diagnosticGesture, game.LastTapDiagnostic, CurrentSelection(), LatestMouseDown());
                }
            }

            if (saveAt >= 0d && now >= saveAt)
                SaveSettings();
        }

        private void UpdateInput(double now)
        {
            try
            {
                if (source == null)
                {
                    source = new WindowsTouchSource(MoonoPointerPosition.IsAvailable
                        ? (System.Action<Vector2>)MoonoPointerPosition.Set : null);
                    source.TrackMouseButtons = diagnosticsFeed;
                    source.TrackMouseActivity = true;
                    source.MouseActivity = OnMouseActivity;
                }

                if (!source.IsAttached && attachedLogged)
                {
                    recognizer.Reset();
                    game.ClearTouchBuildPlan();
                    ClearDiagnosticContact();
                    ClearTouchHover();
                    attachedLogged = false;
                }

                if (!source.IsAttached && now >= nextAttach)
                {
                    nextAttach = now + 1d;
                    if (source.TryAttach() && !attachedLogged)
                    {
                        attachedLogged = true;
                        UnityEngine.Debug.Log("[ONI Touch Controls] " + source.GetDisplayStatus(text));
                    }
                }

                if (!source.IsAttached)
                    return;

                if (mouseTookBuildInput)
                {
                    mouseTookBuildInput = false;
                    if (game.GetBuildContext(out _, out _))
                    {
                        buildTouchAfter = source.LastMouseActivitySeconds ?? now;
                        recognizer.Reset();
                    }
                    game.ClearTouchBuildPlan();
                }
                source.Drain(feed);
                recognizer.Tick(now);
            }
            catch (Exception error)
            {
                settings.Enabled = false;
                ReleaseInput();
                hud.RefreshSettings();
                UnityEngine.Debug.LogError("[ONI Touch Controls] " + text.Select("触控发生异常，已暂停：", "Touch input paused after an error: ") + error);
            }
        }

        private void RunCommand(TouchCommand command)
        {
            game.RunCommand(command);
        }

        private void ConfigureDiagnosticFeed()
        {
            if (diagnosticsFeed == settings.Diagnostics)
                return;
            diagnosticsFeed = settings.Diagnostics;
            if (source != null)
                source.TrackMouseButtons = diagnosticsFeed;
            if (diagnosticsFeed)
            {
                recognizer.TraceGesture = CaptureGesture;
            }
            else
            {
                recognizer.TraceGesture = null;
            }
            ClearDiagnosticContact();
        }

        private void CaptureAndFeed(TouchContact contact)
        {
            if (contact.Phase == ContactPhase.CancelAll)
                game.ClearTouchBuildPlan();
            else if (contact.Seconds <= buildTouchAfter)
                return; // A real mouse event superseded this queued touch.

            if (hoverAvailable)
            {
                if (contact.Phase == ContactPhase.Down)
                    newestTouchDown = contact.Seconds;
                if (contact.Phase == ContactPhase.Down || contact.Phase == ContactPhase.Cancel || contact.Phase == ContactPhase.CancelAll)
                    ClearTouchHover();
            }
            // A settings tap can change diagnostics while the current queue is still draining.
            if (diagnosticsFeed)
            {
                if (contact.Phase == ContactPhase.CancelAll)
                    ClearDiagnosticContact();
                else
                {
                    diagnosticMousePosition = Input.mousePosition;
                    diagnosticContact = contact;
                }
            }
            recognizer.Feed(contact);
        }

        private void TrackTouchHover(TouchPoint point)
        {
            double tapSeconds = recognizer.LastTapSeconds;
            if (tapSeconds < newestTouchDown || MouseActivitySince(tapSeconds))
                return;
            hasTouchHover = true;
            TouchHoverCard.Set(point);
        }

        private bool MouseActivitySince(double seconds)
        {
            var mouseActivity = source?.LastMouseActivitySeconds;
            return mouseActivity.HasValue && mouseActivity.Value >= seconds;
        }

        private void ClearTouchHover()
        {
            if (hasTouchHover)
                TouchHoverCard.Clear();
            hasTouchHover = false;
        }

        private void OnMouseActivity()
        {
            ClearTouchHover();
            GameTouchActions.ReleaseBuildFocus();
            mouseTookBuildInput = true;
        }

        private void CaptureGesture(TouchRoute route, string action)
        {
            if (action == "Down")
                game.ClearTapDiagnostic();
            diagnosticGesture = $"{text.Route(route)}/{text.Gesture(action)} · {game.LastSurfaceDiagnostic}";
        }

        private static string CurrentSelection()
        {
            var tool = SelectTool.Instance;
            return GameTouchActions.DescribeSelection(tool == null ? null : tool.selected);
        }

        private string LatestMouseDown()
        {
            var latest = source?.LastMouseDown;
            if (!latest.HasValue)
                return null;
            var mouse = latest.Value;
            string value = FormattableString.Invariant($"#{mouse.Sequence} ({mouse.ClientX}, {mouse.ClientY})");
            if (diagnosticContact.HasValue)
            {
                double delta = (mouse.Seconds - diagnosticContact.Value.Seconds) * 1000d;
                value += " · " + delta.ToString("+0;-0;0", CultureInfo.InvariantCulture) + text.Select(" 毫秒", " ms");
            }
            return value;
        }

        private void ClearDiagnosticContact()
        {
            diagnosticContact = null;
            diagnosticMousePosition = default(Vector3);
            diagnosticGesture = null;
            game?.ClearTapDiagnostic();
            if (game != null)
                game.LastSurfaceDiagnostic = null;
            nextStatus = 0d;
        }

        private void SettingsChanged()
        {
            ConfigureDiagnosticFeed();
            saveAt = WindowsTouchSource.Now + .4d;
        }

        private void OnApplicationFocus(bool value)
        {
            focused = value;
            if (!value)
                ResetGesture();
        }

        private void OnDisable()
        {
            ReleaseInput();
        }

        private void OnDestroy()
        {
            ReleaseInput();
            if (saveAt >= 0d)
                SaveSettings();
            if (hud != null)
                hud.Dispose();
        }

        private void ResetGesture()
        {
            ClearDiagnosticContact();
            ClearTouchHover();
            mouseTookBuildInput = false;
            buildTouchAfter = double.NegativeInfinity;
            game?.ClearTouchBuildPlan();
            newestTouchDown = double.NegativeInfinity;
            if (source != null)
                source.Reset();
            if (recognizer != null)
                recognizer.Reset();
            if (hud != null)
                hud.FinishDockDrag();
        }

        private void ReleaseInput()
        {
            ResetGesture();
            if (source != null)
            {
                source.Dispose();
                source = null;
                attachedLogged = false;
            }
        }

        private void SaveSettings()
        {
            saveAt = -1d;
            preferences.Save(settings);
        }

    }
}
