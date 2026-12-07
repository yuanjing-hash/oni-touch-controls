using System;
using System.Collections.Generic;
using UnityEngine;
using GAction = global::Action;

namespace OniTouchControls
{
    public interface ITouchAreaPreview
    {
        void SetToolPreview(TouchPoint? start, TouchPoint? end, bool line);
    }

    public interface ITouchRoutePreview
    {
        void SetBuildRoutePreview(IReadOnlyList<TouchPoint> points);
    }

    public sealed partial class GameTouchActions : ITouchActions
    {
        private readonly TouchSettings settings;
        private readonly ITouchHud hud;
        private readonly TouchText text;
        private readonly List<KSelectable> selectables = new List<KSelectable>();
        private readonly List<StrokePoint> stroke = new List<StrokePoint>();
        private InterfaceTool strokeTool;
        private bool strokeIsLine;
        private int strokeWorld;

        internal string LastTapDiagnostic { get; private set; }
        internal System.Action<TouchPoint> OnMapTap { get; set; }

        private static readonly System.Reflection.MethodInfo DragMode =
            typeof(DragTool).GetMethod("GetMode", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

        public GameTouchActions(TouchSettings settings, ITouchHud hud)
            : this(settings, hud, new TouchText(Localization.GetCurrentLanguageCode()))
        {
        }

        internal GameTouchActions(TouchSettings settings, ITouchHud hud, TouchText text)
        {
            this.settings = settings;
            this.hud = hud;
            this.text = text;
        }

        public TouchRoute HitTest(TouchPoint point)
        {
            TouchRoute screen = SurfaceAt(point, true);
            if (screen != TouchRoute.Browse)
                return screen;

            var player = PlayerController.Instance;
            if (player == null || !player.isActiveAndEnabled || Game.Instance == null)
                return TouchRoute.Ignore;
            var tool = player.ActiveTool;
            return tool != null && tool.isActiveAndEnabled && !player.IsUsingDefaultTool()
                ? TouchRoute.Tool : TouchRoute.Browse;
        }

        public void Tap(TouchRoute route, TouchPoint point)
        {
            bool report = settings.Diagnostics;
            if (report)
                LastTapDiagnostic = text.Select("轻点 ", "Tap ") + text.Route(route);
            if (IsScreen(route))
            {
                ClickUi(point, false);
                return;
            }
            if (route == TouchRoute.Tool)
            {
                StartStroke(point);
                FinishStroke(point);
                return;
            }
            if (route != TouchRoute.Browse)
                return;
            var surface = SurfaceAt(point);
            if (surface != TouchRoute.Browse)
            {
                if (report)
                    LastTapDiagnostic = text.Select("地图轻点被拦截：", "Map tap blocked by ") + text.Route(surface);
                return;
            }

            var player = PlayerController.Instance;
            var select = SelectTool.Instance;
            if (player == null || select == null || player.ActiveTool != select)
            {
                if (report)
                    LastTapDiagnostic = text.Select("地图轻点时选择工具未启用", "Map tap without an active select tool");
                return;
            }

            Vector3 position;
            int cell;
            if (!TryWorldPoint(point, out position, out cell))
            {
                if (report)
                    LastTapDiagnostic = text.Select("轻点位置不在当前世界内", "Map tap outside the active world");
                return;
            }

            string before = report ? DescribeSelection(select.selected) : null;
            var hit = TouchWorldSelection.Tap(select, point, position, cell);
            OnMapTap?.Invoke(point);
            if (report)
                LastTapDiagnostic = text.Select("地图轻点 #", "Map tap #") + cell + text.Select(" | 原选中 ", " | Before ") + before +
                    text.Select(" | 命中 ", " | Hit ") + DescribeSelection(hit) +
                    text.Select(" | 选中 ", " | Selected ") + DescribeSelection(select.selected);
        }

        internal void ClearTapDiagnostic()
        {
            LastTapDiagnostic = null;
        }

        internal static string DescribeSelection(KSelectable target)
        {
            if (target == null)
                return "—";
            string label = target.GetName();
            if (string.IsNullOrEmpty(label))
                label = target.gameObject.name ?? "?";
            label = STRINGS.UI.StripLinkFormatting(label);
            if (label.Length > 14)
                label = label.Substring(0, 14) + "…";
            int cell = Grid.PosToCell(target.gameObject);
            var select = SelectTool.Instance;
            if (select != null && select.selected == target)
            {
                var proxy = target.GetComponent<CellSelectionObject>();
                var backwall = target.GetComponent<BackwallSelectionObject>();
                if (proxy != null)
                    cell = proxy.SelectedCell;
                else if (backwall != null)
                    cell = backwall.SelectedCell;
            }
            return label.Replace('\r', ' ').Replace('\n', ' ') + "@" + cell;
        }

        public void LongPress(TouchRoute route, TouchPoint point)
        {
            if (route != TouchRoute.Browse || SurfaceAt(point) != TouchRoute.Browse)
                return;
            var select = SelectTool.Instance;
            var player = PlayerController.Instance;
            Vector3 position;
            int cell;
            if (select == null || player == null || player.ActiveTool != select ||
                !TryWorldPoint(point, out position, out cell))
                return;

            selectables.Clear();
            var targets = new List<TouchTarget>();
            TouchWorldSelection.Collect(select, point, cell, selectables, () => AddTouchTargets(select, point, cell, targets));
            selectables.Clear();
            if (targets.Count > 0)
                hud.ShowTargets(targets, point);
        }

        private void AddTouchTargets(SelectTool select, TouchPoint point, int cell, List<TouchTarget> targets)
        {
            foreach (var candidate in selectables)
            {
                if (candidate == null || !candidate.isActiveAndEnabled || !candidate.IsSelectable)
                    continue;
                var target = candidate;
                string label = target.GetName();
                if (string.IsNullOrEmpty(label))
                    label = target.gameObject.name;
                targets.Add(new TouchTarget(label, TargetDetail(target), delegate
                {
                    if (select != null && target != null && target.isActiveAndEnabled && target.IsSelectable)
                        TouchWorldSelection.SelectChoice(select, target, point, cell);
                }));
            }
        }

        public void AlternateTap(TouchRoute route, TouchPoint point)
        {
            if (IsScreen(route))
            {
                ClickUi(point, true);
                return;
            }
            if (route == TouchRoute.Tool)
                ClearStroke();
            if ((route == TouchRoute.Tool || route == TouchRoute.Browse) && SurfaceAt(point) == TouchRoute.Browse)
            {
                var player = PlayerController.Instance;
                var tool = player == null ? null : player.ActiveTool;
                if (IsConstructionTool(tool))
                {
                    ExitTouchBuild();
                    return;
                }
                Vector3 position;
                int cell;
                var controller = InputController();
                if (tool == null || controller == null || !TryWorldPoint(point, out position, out cell))
                    return;
                using (new CursorScope(point))
                {
                    tool.OnRightClickDown(position, new KButtonEvent(controller, InputEventType.KeyDown, GAction.MouseRight));
                    if (tool != null && player.ActiveTool == tool)
                        tool.OnRightClickUp(position);
                }
            }
        }

        public void DragStart(TouchRoute route, TouchPoint point)
        {
            if (route == TouchRoute.Tool)
                StartStroke(point);
            else if (route == TouchRoute.Ui)
                StartUiDrag(point);
        }

        public void DragMove(TouchRoute route, TouchPoint previous, TouchPoint point)
        {
            if (route == TouchRoute.Tool)
                AddStrokePoint(point);
            else if (route == TouchRoute.Ui)
                MoveUiDrag(point);
            else if (route == TouchRoute.Browse || route == TouchRoute.Research || route == TouchRoute.StarMap)
                Transform(route, previous, point, 1f);
        }

        public void DragEnd(TouchRoute route, TouchPoint point)
        {
            if (route == TouchRoute.Tool)
                FinishStroke(point);
            else if (route == TouchRoute.Ui)
                FinishUiDrag(point, false);
        }

        public void Cancel(TouchRoute route)
        {
            ClearStroke();
            FinishUiDrag(default(TouchPoint), true);
        }

        public void Reset()
        {
            Cancel(TouchRoute.Ignore);
            hud.CloseTransient();
        }

        public void RunCommand(TouchCommand command)
        {
            var speed = SpeedControlScreen.Instance;
            switch (command)
            {
                case TouchCommand.Pause:
                    if (speed != null) speed.TogglePause(true);
                    break;
                case TouchCommand.SpeedOne:
                case TouchCommand.SpeedTwo:
                case TouchCommand.SpeedThree:
                    if (speed != null)
                    {
                        speed.SetSpeed((int)command - (int)TouchCommand.SpeedOne);
                        if (speed.IsPaused) speed.Unpause(false);
                    }
                    break;
                case TouchCommand.Cancel:
                    RunCancel();
                    break;
                case TouchCommand.Rotate: RotateTouchBuild(); break;
                case TouchCommand.CommitBuild: CommitTouchBuild(); break;
                case TouchCommand.ExitBuild: ExitTouchBuild(); break;
                case TouchCommand.PriorityDown: ChangePriority(-1); break;
                case TouchCommand.PriorityUp: ChangePriority(1); break;
                case TouchCommand.OverlayOxygen: SetOverlay(OverlayModes.Oxygen.ID); break;
                case TouchCommand.OverlayPower: SetOverlay(OverlayModes.Power.ID); break;
                case TouchCommand.OverlayTemperature: SetOverlay(OverlayModes.Temperature.ID); break;
                case TouchCommand.OverlayPlumbing: SetOverlay(OverlayModes.LiquidConduits.ID); break;
                case TouchCommand.OverlayVentilation: SetOverlay(OverlayModes.GasConduits.ID); break;
                case TouchCommand.OverlayAutomation: SetOverlay(OverlayModes.Logic.ID); break;
                case TouchCommand.OverlayConveyors: SetOverlay(OverlayModes.SolidConveyor.ID); break;
            }
        }

        private void RunCancel()
        {
            Cancel(TouchRoute.Ignore);
            if (hud.CloseTransient())
                return;
            if (ExitTouchBuild())
                return;
            var controller = InputController();
            var screens = KScreenManager.Instance;
            if (controller != null && screens != null)
            {
                var press = new KButtonEvent(controller, InputEventType.KeyDown, GAction.Escape);
                screens.OnKeyDown(press);
                screens.OnKeyUp(new KButtonEvent(controller, InputEventType.KeyUp, GAction.Escape));
                if (press.Consumed)
                    return;
            }
            var player = PlayerController.Instance;
            if (player != null)
            {
                player.OnCancelInput();
                if (SelectTool.Instance != null)
                {
                    if (player.IsUsingDefaultTool()) SelectTool.Instance.Select(null, false);
                    else SelectTool.Instance.Activate();
                }
            }
        }

        private static KInputController InputController()
        {
            var input = Global.GetInputManager();
            return input != null && input.GetControllerCount() > 0 ? input.GetDefaultController() : null;
        }

        private static void ChangePriority(int direction)
        {
            var menu = ToolMenu.Instance;
            var screen = menu == null ? null : menu.PriorityScreen;
            if (screen == null)
                return;
            PrioritySetting priority = screen.GetLastSelectedPriority();
            var newValue = Mathf.Clamp(priority.priority_value + direction, 1, 9);
            screen.SetScreenPriority(new PrioritySetting(PriorityScreen.PriorityClass.basic, newValue), true);
        }

        private static void SetOverlay(HashedString mode)
        {
            var overlay = OverlayScreen.Instance;
            if (overlay != null)
                overlay.ToggleOverlay(overlay.GetMode() == mode ? OverlayModes.None.ID : mode, false);
        }

        private string TargetDetail(KSelectable item)
        {
            if (item.GetComponent<Building>() != null)
                return text.Select("建筑", "Building");
            if (item.GetComponent<Pickupable>() != null)
                return text.Select("可拾取", "Pickup item");
            return string.Empty;
        }

        private void StartStroke(TouchPoint point)
        {
            ClearStroke();
            var player = PlayerController.Instance;
            var cluster = ClusterManager.Instance;
            if (player == null || cluster == null || cluster.activeWorld == null || player.IsUsingDefaultTool())
                return;
            var tool = player.ActiveTool;
            if (tool == null || !tool.isActiveAndEnabled)
                return;
            var drag = tool as DragTool;
            if (drag != null && drag.Dragging)
                return;

            if (IsConstructionTool(tool))
            {
                if (!TryBeginTouchBuild(drag))
                    return;
                strokeIsLine = tool is BaseUtilityBuildTool;
            }
            else
            {
                strokeIsLine = drag != null && DragMode != null &&
                    string.Equals(Convert.ToString(DragMode.Invoke(drag, null)), "Line", StringComparison.Ordinal);
            }
            strokeTool = tool;
            strokeWorld = cluster.activeWorldId;
            AddStrokePoint(point);
        }

        private void AddStrokePoint(TouchPoint raw)
        {
            var tool = strokeTool;
            var player = PlayerController.Instance;
            if (tool == null || player == null || player.ActiveTool != tool || !tool.isActiveAndEnabled)
            {
                ClearStroke();
                return;
            }
            TouchPoint point = PrecisionPoint(raw);
            Vector3 world;
            int cell;
            if (!TryWorldPoint(point, out world, out cell))
            {
                ClearTouchBuildPlan();
                return;
            }

            if (buildPlan != null)
            {
                AddTouchBuildPoint(raw, new StrokePoint(point, world, cell));
                return;
            }

            AddStrokeSample(new StrokePoint(point, world, cell));
            ShowStrokePreview(point, cell);
        }

        private bool AddStrokeSample(StrokePoint sample)
        {
            if (stroke.Count != 0 && stroke[stroke.Count - 1].Cell == sample.Cell)
                return false;
            if (stroke.Count < 2048) stroke.Add(sample);
            else stroke[stroke.Count - 1] = sample;
            return true;
        }

        private void ShowStrokePreview(TouchPoint point, int cell)
        {
            ShowStrokeAim(point, cell);
            var preview = hud as ITouchAreaPreview;
            if (preview != null)
                preview.SetToolPreview(stroke[0].Screen, point, strokeIsLine);
        }

        private void ShowStrokeAim(TouchPoint point, int cell)
        {
            var start = stroke[0].Cell;
            int width = Math.Abs(Grid.CellColumn(cell) - Grid.CellColumn(start)) + 1;
            int height = Math.Abs(Grid.CellRow(cell) - Grid.CellRow(start)) + 1;
            hud.SetAim(point, width == 1 && height == 1 ? text.Select("1 格", "1 tile") : width + " × " + height);
        }

        private void FinishStroke(TouchPoint raw)
        {
            var tool = strokeTool;
            var drag = tool as DragTool;
            var player = PlayerController.Instance;
            var cluster = ClusterManager.Instance;
            Vector3 releasedWorld;
            int releasedCell;
            if (tool == null || player == null || cluster == null || cluster.activeWorldId != strokeWorld ||
                player.ActiveTool != tool || !tool.isActiveAndEnabled || (drag != null && drag.Dragging) ||
                SurfaceAt(raw) != TouchRoute.Browse ||
                !TryWorldPoint(PrecisionPoint(raw), out releasedWorld, out releasedCell))
            {
                ClearStroke();
                return;
            }
            AddStrokePoint(raw);
            if (stroke.Count == 0)
            {
                ClearStroke();
                return;
            }

            if (buildPlan != null)
            {
                buildPlan.ReleasePoint = raw;
                buildPlan.Ready = true;
                return;
            }

            // Brush-mode native tools can commit on mouse-down or move.
            // Replay their stroke only after a valid finger release.
            ReplayStroke(player, tool, drag, drag != null);
        }

        private void ReplayStroke(PlayerController player, InterfaceTool tool, DragTool drag, bool useSamples)
        {
            var last = stroke[stroke.Count - 1];
            var first = useSamples ? stroke[0] : last;
            var plan = buildPlan;
            bool pressed = false;
            bool released = false;
            try
            {
                using (var cursor = new CursorScope(first.Screen))
                {
                    // Some stock placements (including logic gates) consult the ghost at mouse-down.
                    if (plan != null)
                    {
                        tool.OnMouseMove(first.World);
                        if (!CanReplayStroke(player, tool, plan))
                            return;
                    }
                    pressed = true;
                    tool.OnLeftClickDown(first.World);
                    for (int i = 1; useSamples && i < stroke.Count && CanReplayStroke(player, tool, plan); ++i)
                    {
                        cursor.Set(stroke[i].Screen);
                        tool.OnMouseMove(stroke[i].World);
                    }
                    if (CanReplayStroke(player, tool, plan))
                    {
                        cursor.Set(last.Screen);
                        // The native brush interpolator stops before the endpoint of a fractional cell step.
                        if (plan != null && useSamples && stroke.Count > 1)
                            tool.OnMouseMove(last.World);
                        if (CanReplayStroke(player, tool, plan))
                        {
                            tool.OnLeftClickUp(last.World);
                            released = drag == null || !drag.Dragging;
                        }
                    }
                }
            }
            finally
            {
                try
                {
                    try
                    {
                        if (plan != null && pressed && !released && player.ActiveTool == tool && tool is BaseUtilityBuildTool utility)
                            CancelUtilityBuildReplay(utility);
                    }
                    finally
                    {
                        if (drag != null && drag.Dragging)
                            drag.CancelDragging();
                    }
                }
                finally
                {
                    ClearStroke();
                }
            }
        }

        private bool CanReplayStroke(PlayerController player, InterfaceTool tool, TouchBuildPlan plan)
        {
            return tool != null && player.ActiveTool == tool && (plan == null ||
                (ReferenceEquals(plan, buildPlan) && IsTouchBuildSelectionCurrent()));
        }

        private void ClearStroke()
        {
            if (strokeTool == null && stroke.Count == 0 && buildPlan == null)
                return;
            var buildTool = buildPlan == null ? null : strokeTool as DragTool;
            var buildWorld = buildPlan?.World;
            if (buildPlan != null)
                ReleaseBuildFocus();
            buildPlan = null;
            strokeTool = null;
            stroke.Clear();
            buildRoute.Clear();
            hud.SetAim(null, null);
            var preview = hud as ITouchAreaPreview;
            if (preview != null)
                preview.SetToolPreview(null, null, false);
            if (buildTool != null)
                RestoreNativeBuildPreview(buildTool, buildWorld);
        }

        private TouchPoint PrecisionPoint(TouchPoint point)
        {
            if (!settings.Precision)
                return point;
            float offset = Mathf.Max(0f, settings.AimOffset);
            float x = point.X + (settings.LeftHanded ? offset : -offset) * 0.55f;
            return new TouchPoint(Mathf.Clamp(x, 0, Screen.width - 1), Mathf.Clamp(point.Y + offset, 0, Screen.height - 1));
        }

        private static bool TryWorldPoint(TouchPoint screen, out Vector3 position, out int cell)
        {
            position = Vector3.zero;
            cell = -1;
            var player = PlayerController.Instance;
            if (player == null || ClusterManager.Instance == null || Camera.main == null || !Grid.IsInitialized())
                return false;
            position = PlayerController.GetCursorPos(new Vector3(screen.X, screen.Y, 0f));
            cell = Grid.PosToCell(position);
            return Grid.IsValidCell(cell) && Grid.IsActiveWorld(cell);
        }

        private static bool IsScreen(TouchRoute route)
        {
            return route == TouchRoute.Ui || route == TouchRoute.Research || route == TouchRoute.StarMap;
        }

        private struct StrokePoint
        {
            internal readonly TouchPoint Screen;
            internal readonly Vector3 World;
            internal readonly int Cell;

            internal StrokePoint(TouchPoint screen, Vector3 world, int cell)
            {
                Screen = screen;
                World = world;
                Cell = cell;
            }
        }
    }
}
