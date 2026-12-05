using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace OniTouchControls
{
    internal static class TouchHoverCard
    {
        private delegate void DrawCard(InterfaceTool tool, List<KSelectable> targets);

        private static readonly DrawCard UpdateHoverElements = BindDrawCard();
        private static readonly List<KSelectable> Targets = new List<KSelectable>();
        private static TouchPoint anchor;
        private static int anchorWorld;
        private static bool hasAnchor;
        private static bool installed;
        private static bool mouseHoverNeedsRefresh;

        internal static bool Install(Harmony harmony)
        {
            if (installed)
                return true;
            if (harmony == null || UpdateHoverElements == null)
                return false;

            var lateUpdate = AccessTools.DeclaredMethod(typeof(InterfaceTool), nameof(InterfaceTool.LateUpdate));
            var mouseClick = AccessTools.DeclaredMethod(typeof(SelectTool), nameof(SelectTool.OnLeftClickDown));
            var latePrefix = AccessTools.DeclaredMethod(typeof(TouchHoverCard), nameof(RenderTouchCard));
            var mousePrefix = AccessTools.DeclaredMethod(typeof(TouchHoverCard), nameof(RefreshMouseCard));
            if (lateUpdate == null || mouseClick == null || latePrefix == null || mousePrefix == null)
                return false;

            try
            {
                harmony.Patch(lateUpdate, prefix: new HarmonyMethod(latePrefix));
                harmony.Patch(mouseClick, prefix: new HarmonyMethod(mousePrefix));
                installed = true;
                return true;
            }
            catch (Exception error)
            {
                // A partial installation stays inert because the flag is set only after both patches.
                UnityEngine.Debug.LogWarning("[ONI Touch Controls] Could not install touch hover: " + error.Message);
                return false;
            }
        }

        internal static void Set(TouchPoint point)
        {
            var cluster = ClusterManager.Instance;
            if (!installed || cluster == null)
                return;
            anchor = point;
            anchorWorld = cluster.activeWorldId;
            hasAnchor = true;
        }

        internal static void Clear()
        {
            hasAnchor = false;
        }

        private static bool RenderTouchCard(InterfaceTool __instance)
        {
            if (!installed || (!hasAnchor && !mouseHoverNeedsRefresh))
                return true;
            if (!(__instance is SelectTool tool) || tool != SelectTool.Instance)
                return true;
            if (!hasAnchor)
            {
                mouseHoverNeedsRefresh = false;
                return true;
            }

            var cluster = ClusterManager.Instance;
            if (cluster == null || cluster.activeWorldId != anchorWorld)
            {
                hasAnchor = false;
                mouseHoverNeedsRefresh = false;
                return true;
            }

            var player = PlayerController.Instance;
            if (player == null || player.ActiveTool != tool)
                return true;

            var screen = HoverTextScreen.Instance;
            if (screen == null || screen.drawer == null)
                return false;
            var camera = Camera.main;
            var menu = ManagementMenu.Instance;
            if (camera == null || menu == null || menu.IsFullscreenUIActive() || OverlayScreen.Instance == null)
            {
                screen.drawer.SetEnabled(false);
                return false;
            }

            Vector3 position = camera.ScreenToWorldPoint(new Vector3(anchor.X, anchor.Y, 0f));
            int cell = Grid.PosToCell(position);
            if (!Grid.IsValidCell(cell) || !Grid.IsVisible(cell) || !cluster.IsPositionInActiveWorld(position))
            {
                screen.drawer.SetEnabled(false);
                return false;
            }

            // HoverTextScreen.Update used the mouse earlier in the frame. The touch card uses map visibility.
            screen.drawer.SetEnabled(true);
            using (new CursorScope(anchor))
            {
                try
                {
                    TouchWorldSelection.CollectHoverTargets(tool, cell, Targets);
                    mouseHoverNeedsRefresh = true;
                    UpdateHoverElements(tool, Targets);
                }
                finally
                {
                    Targets.Clear();
                }
            }
            // The stock drawing path above does not change InterfaceTool.hover or dispatch native hover events.
            return false;
        }

        private static void RefreshMouseCard(SelectTool __instance)
        {
            if (!installed || hasAnchor || !mouseHoverNeedsRefresh || KInputManager.isMousePosLocked)
                return;
            mouseHoverNeedsRefresh = false;
            // The first native click may arrive before the first normal LateUpdate after mouse takeover.
            __instance.LateUpdate();
        }

        private static DrawCard BindDrawCard()
        {
            var method = typeof(InterfaceTool).GetMethod("UpdateHoverElements", BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(List<KSelectable>) }, null);
            if (method == null)
                return null;
            try
            {
                return (DrawCard)method.CreateDelegate(typeof(DrawCard));
            }
            catch (ArgumentException)
            {
                return null;
            }
            catch (MemberAccessException)
            {
                return null;
            }
        }
    }
}
