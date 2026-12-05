using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UiEventSystem = UnityEngine.EventSystems.EventSystem;

namespace OniTouchControls
{
    public sealed partial class GameTouchActions
    {
        private static readonly FieldInfo BuildDefinition = typeof(BuildTool).GetField("def", InstanceFields);
        private static readonly FieldInfo BuildMaterials = typeof(BuildTool).GetField("selectedElements", InstanceFields);
        private static readonly FieldInfo BuildFacade = typeof(BuildTool).GetField("facadeID", InstanceFields);
        private static readonly FieldInfo UtilityDefinition = typeof(BaseUtilityBuildTool).GetField("def", InstanceFields);
        private static readonly FieldInfo UtilityMaterials = typeof(BaseUtilityBuildTool).GetField("selectedElements", InstanceFields);
        private static readonly FieldInfo UtilityFacade = typeof(BaseUtilityBuildTool).GetField("facadeID", InstanceFields);
        private static readonly FieldInfo UtilityLastCell = typeof(BaseUtilityBuildTool).GetField("lastCell", InstanceFields);
        private static readonly MethodInfo StopUtilityPreview = AccessTools.DeclaredMethod(typeof(BaseUtilityBuildTool), "StopVisUpdater");
        private static DragTool previewOwner;

        private readonly List<TouchPoint> buildRoute = new List<TouchPoint>();
        private TouchBuildPlan buildPlan;

        internal static void InstallBuildFocus(Harmony harmony)
        {
            var original = AccessTools.DeclaredMethod(typeof(DragTool), nameof(DragTool.OnFocus));
            var prefix = AccessTools.DeclaredMethod(typeof(GameTouchActions), nameof(KeepBuildPreviewVisible));
            harmony.Patch(original, prefix: new HarmonyMethod(prefix));
        }

        internal static void ReleaseBuildFocus()
        {
            previewOwner = null;
        }

        private static void KeepBuildPreviewVisible(DragTool __instance, ref bool __0)
        {
            // PlayerController normally hides the active ghost when the desktop pointer rests over a menu.
            // A staged world touch has already hit-tested its own pointer against that menu.
            if (ReferenceEquals(previewOwner, __instance) && !__instance.Dragging)
                __0 = true;
        }

        internal bool GetBuildContext(out bool canPlace, out bool canRotate)
        {
            canPlace = canRotate = false;
            var tool = ActiveConstructionTool();
            if (tool == null || !IsBuildSurface())
            {
                ClearTouchBuildPlan();
                return false;
            }

            if (buildPlan != null)
            {
                if (!IsTouchBuildSelectionCurrent() || tool.Dragging)
                    ClearTouchBuildPlan();
                else if (stroke.Count != 0)
                {
                    var target = stroke[stroke.Count - 1];
                    // The stock player update can also move the ghost after pointer or camera input.
                    // Keep the touch preview anchored, without rerunning native validation every frame.
                    if (LastNativeBuildCell(tool) != target.Cell)
                        ShowNativeBuildPreview(tool, target);
                    canPlace = buildPlan.Ready;
                }
            }

            var build = tool as BuildTool;
            canRotate = build != null && !tool.Dragging && build.CanRotate();
            return true;
        }

        internal void ClearTouchBuildPlan()
        {
            if (buildPlan != null)
                ClearStroke();
        }

        private bool TryBeginTouchBuild(DragTool tool)
        {
            var camera = Camera.main;
            var world = ClusterManager.Instance?.activeWorld;
            if (!IsBuildSurface() || camera == null || world == null)
                return false;

            var selection = new BuildSelection(tool);
            if (selection.Definition == null || selection.Materials == null)
                return false;

            buildPlan = new TouchBuildPlan(selection, world, camera, tool is BaseUtilityBuildTool || selection.Definition.DragBuild);
            return true;
        }

        private void AddTouchBuildPoint(TouchPoint raw, StrokePoint point)
        {
            var tool = strokeTool as DragTool;
            if (tool == null || tool.Dragging || !IsTouchBuildSelectionCurrent())
            {
                ClearStroke();
                return;
            }
            if (stroke.Count != 0 && stroke[stroke.Count - 1].Cell == point.Cell)
                return;
            if (SurfaceAt(raw) != TouchRoute.Browse)
            {
                ClearStroke();
                return;
            }

            if (!buildPlan.CanDrag && stroke.Count != 0)
                stroke[0] = point;
            else
                AddStrokeSample(point);
            ShowNativeBuildPreview(tool, point);
            if (buildPlan.CanDrag)
            {
                if (buildRoute.Count < stroke.Count)
                    buildRoute.Add(point.Screen);
                else
                    buildRoute[buildRoute.Count - 1] = point.Screen;
                ShowStrokeAim(point.Screen, point.Cell);
                (hud as ITouchRoutePreview)?.SetBuildRoutePreview(buildRoute);
            }
            else if (settings.Precision)
                hud.SetAim(point.Screen, null);
        }

        private void CommitTouchBuild()
        {
            if (buildPlan == null || !buildPlan.Ready)
                return;

            var player = PlayerController.Instance;
            var tool = strokeTool as DragTool;
            var target = stroke[stroke.Count - 1];
            Vector3 world;
            int cell;
            if (tool == null || tool.Dragging || !IsTouchBuildSelectionCurrent() ||
                SurfaceAt(buildPlan.ReleasePoint) != TouchRoute.Browse ||
                !TryWorldPoint(target.Screen, out world, out cell) || cell != target.Cell)
            {
                ClearStroke();
                return;
            }

            buildPlan.Ready = false;
            ReplayStroke(player, tool, tool, buildPlan.CanDrag);
        }

        private bool ExitTouchBuild()
        {
            var tool = ActiveConstructionTool();
            var select = SelectTool.Instance;
            if (tool == null || select == null || !IsBuildSurface())
                return false;

            ClearTouchBuildPlan();
            if (tool.Dragging)
                tool.CancelDragging();
            // Return to the same selection tool the game activates when it closes construction.
            select.Activate();
            if (tool is BaseUtilityBuildTool)
                Game.Instance.Trigger((int)GameHashes.BuildToolDeactivated, null);
            return true;
        }

        private void RotateTouchBuild()
        {
            var build = ActiveConstructionTool() as BuildTool;
            if (build == null || build.Dragging || !build.CanRotate() || !IsBuildSurface())
                return;

            if (buildPlan != null && !IsTouchBuildSelectionCurrent())
                ClearTouchBuildPlan();
            if (buildPlan == null || stroke.Count == 0)
            {
                build.TryRotate();
                return;
            }

            var target = stroke[stroke.Count - 1];
            using (new CursorScope(target.Screen))
            {
                build.OnMouseMove(target.World);
                build.TryRotate();
                buildPlan.Orientation = build.GetBuildingOrientation;
            }
        }

        private bool IsTouchBuildSelectionCurrent()
        {
            var tool = ActiveConstructionTool();
            var cluster = ClusterManager.Instance;
            return buildPlan != null && tool != null && tool == strokeTool &&
                cluster != null && cluster.activeWorld == buildPlan.World && cluster.activeWorldId == strokeWorld &&
                buildPlan.MatchesViewport() && buildPlan.MatchesSelection(new BuildSelection(tool));
        }

        private static void RestoreNativeBuildPreview(DragTool tool, WorldContainer previousWorld)
        {
            var cluster = ClusterManager.Instance;
            if (tool.Dragging || tool != ActiveConstructionTool() ||
                cluster == null || previousWorld == null || cluster.activeWorld != previousWorld ||
                !IsBuildSurface())
                return;

            var eventSystem = UiEventSystem.current;
            tool.OnFocus(eventSystem == null || !eventSystem.IsPointerOverGameObject());
            var mouse = KInputManager.GetMousePos();
            Vector3 world;
            int cell;
            if (TryWorldPoint(new TouchPoint(mouse.x, mouse.y), out world, out cell))
                tool.OnMouseMove(world);
        }

        private static void ShowNativeBuildPreview(DragTool tool, StrokePoint target)
        {
            // Native hover updates the ghost, rotation, tile and validity visuals without starting a drag.
            if (!ReferenceEquals(previewOwner, tool))
            {
                previewOwner = tool;
                tool.OnFocus(true);
            }
            using (new CursorScope(target.Screen))
                tool.OnMouseMove(target.World);
        }

        private static int LastNativeBuildCell(DragTool tool)
        {
            var build = tool as BuildTool;
            if (build != null)
                return build.GetLastCell;
            return UtilityLastCell == null ? Grid.InvalidCell : (int)UtilityLastCell.GetValue(tool);
        }

        private static void CancelUtilityBuildReplay(BaseUtilityBuildTool tool)
        {
            // Native mouse-up would submit a utility path. Stop its preview directly on an aborted replay.
            StopUtilityPreview?.Invoke(tool, null);
            ResourceRemainingDisplayScreen.instance?.SetNumberOfPendingConstructions(0);
        }

        private static DragTool ActiveConstructionTool()
        {
            var player = PlayerController.Instance;
            var tool = player == null || !player.isActiveAndEnabled ? null : player.ActiveTool;
            return IsConstructionTool(tool) && tool.isActiveAndEnabled ? (DragTool)tool : null;
        }

        private static bool IsConstructionTool(InterfaceTool tool)
        {
            return tool is BuildTool || tool is BaseUtilityBuildTool;
        }

        private static bool IsBuildSurface()
        {
            return Game.Instance != null && CurrentModal() == null && CurrentResearch() == null &&
                CurrentLegacyStarmap() == null && CurrentClusterMap() == null;
        }

        private readonly struct BuildSelection
        {
            internal readonly BuildingDef Definition;
            internal readonly IList<Tag> Materials;
            internal readonly string Facade;
            internal readonly Orientation Orientation;

            internal BuildSelection(DragTool tool)
            {
                var build = tool as BuildTool;
                bool utility = build == null;
                Definition = (utility ? UtilityDefinition : BuildDefinition)?.GetValue(tool) as BuildingDef;
                Materials = (utility ? UtilityMaterials : BuildMaterials)?.GetValue(tool) as IList<Tag>;
                Facade = (utility ? UtilityFacade : BuildFacade)?.GetValue(tool) as string;
                Orientation = utility ? default(Orientation) : build.GetBuildingOrientation;
            }
        }

        private sealed class TouchBuildPlan
        {
            private readonly BuildingDef definition;
            private readonly Tag[] materials;
            private readonly string facade;
            private readonly Camera camera;
            private readonly Vector3 cameraPosition;
            private readonly float cameraSize;
            private readonly Rect viewport;
            private readonly int width;
            private readonly int height;

            internal readonly bool CanDrag;
            internal readonly WorldContainer World;
            internal Orientation Orientation;
            internal TouchPoint ReleasePoint;
            internal bool Ready;

            internal TouchBuildPlan(BuildSelection selection, WorldContainer world, Camera camera, bool canDrag)
            {
                definition = selection.Definition;
                materials = new Tag[selection.Materials.Count];
                selection.Materials.CopyTo(materials, 0);
                facade = selection.Facade;
                Orientation = selection.Orientation;
                this.camera = camera;
                cameraPosition = camera.transform.position;
                cameraSize = camera.orthographicSize;
                viewport = camera.pixelRect;
                width = Screen.width;
                height = Screen.height;
                CanDrag = canDrag;
                World = world;
            }

            internal bool MatchesViewport()
            {
                return camera != null && camera == Camera.main && camera.transform.position == cameraPosition &&
                    camera.orthographicSize == cameraSize && camera.pixelRect == viewport &&
                    Screen.width == width && Screen.height == height;
            }

            internal bool MatchesSelection(BuildSelection selection)
            {
                if (selection.Definition != definition || selection.Facade != facade || selection.Orientation != Orientation ||
                    selection.Materials == null || selection.Materials.Count != materials.Length)
                    return false;
                for (int i = 0; i < materials.Length; ++i)
                {
                    if (selection.Materials[i] != materials[i])
                        return false;
                }
                return true;
            }
        }
    }
}
