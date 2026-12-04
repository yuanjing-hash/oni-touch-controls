using System;
using System.Collections.Generic;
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

            foreach (KMod.Mod mod in mods)
            {
                if (mod.staticID == ExistingTouchMod && mod.IsEnabledForActiveDlc())
                {
                    UnityEngine.Debug.LogWarning("[ONI Touch Controls] 停用 ONI Touch Optimization 后重启游戏，即可启用新的触控模组。");
                    return;
                }
            }

            var host = new GameObject("ONI Touch Controls");
            UnityEngine.Object.DontDestroyOnLoad(host);
            try
            {
                host.AddComponent<TouchRuntime>().Initialize();
            }
            catch (Exception error)
            {
                UnityEngine.Object.Destroy(host);
                UnityEngine.Debug.LogError("[ONI Touch Controls] Could not initialize the touch mod: " + error);
            }
        }
    }

    public sealed class TouchRuntime : MonoBehaviour
    {
        private TouchPreferences preferences;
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

        internal void Initialize()
        {
            preferences = new TouchPreferences(Util.RootFolder());
            settings = preferences.Load();
            hud = new TouchHud(settings, RunCommand, SettingsChanged);
            game = new GameTouchActions(settings, hud);
            recognizer = new TouchGestureRecognizer(settings, game);
            feed = recognizer.Feed;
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

            if (now >= nextStatus)
            {
                nextStatus = now + .25d;
                if (settings.Diagnostics)
                    hud.SetStatus(source == null ? "接收已暂停 / inactive" : source.Status + " | " + source.ActiveCount);
            }

            if (saveAt >= 0d && now >= saveAt)
                SaveSettings();
        }

        private void UpdateInput(double now)
        {
            try
            {
                if (source == null)
                    source = new WindowsTouchSource();

                if (!source.IsAttached && attachedLogged)
                {
                    recognizer.Reset();
                    attachedLogged = false;
                }

                if (!source.IsAttached && now >= nextAttach)
                {
                    nextAttach = now + 1d;
                    if (source.TryAttach() && !attachedLogged)
                    {
                        attachedLogged = true;
                        UnityEngine.Debug.Log("[ONI Touch Controls] " + source.Status);
                    }
                }

                if (!source.IsAttached)
                    return;

                source.Drain(feed);
                recognizer.Tick(now);
            }
            catch (Exception error)
            {
                settings.Enabled = false;
                ReleaseInput();
                hud.RefreshSettings();
                UnityEngine.Debug.LogError("[ONI Touch Controls] 待排查的触控异常，已暂停触控 / touch paused: " + error);
            }
        }

        private void RunCommand(TouchCommand command)
        {
            game.RunCommand(command);
        }

        private void SettingsChanged()
        {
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
