using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OniTouchControls
{
    public sealed class TouchHud : ITouchHud, ITouchAreaPreview, ITouchRoutePreview, IDisposable
    {
        private static readonly Color Ink = new Color32(236, 244, 241, 255);
        private static readonly Color Muted = new Color32(176, 200, 201, 255);
        private static readonly Color Panel = new Color32(18, 30, 39, 247);
        private static readonly Color ButtonFill = new Color32(35, 57, 68, 255);
        private static readonly Color Accent = new Color32(33, 99, 96, 255);
        private static readonly Color GroupFill = new Color32(27, 44, 53, 255);
        private static readonly Color AimColor = new Color32(255, 215, 121, 255);
        private static readonly Vector2 Center = new Vector2(0.5f, 0.5f);
        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 DiagnosticsSize = new Vector2(595f, 146f);
        private const float RowHeight = 42f;
        private const float DockWidth = 88f;
        private const float LauncherHeight = 36f;
        private const float ToolbarWidth = 290f;
        private const float ToolbarHeight = 134f;
        private const float OverlayWidth = 226f;
        private const float OverlayHeight = 156f;
        private const float BuildStripWidth = 290f;
        private const float BuildStripHeight = 60f;
        private const float MinimumBuildStripScale = 0.9f;
        private const int MaxPreviewRouteSegments = 96;
        private const float MenuGap = 8f;
        private const float DockMargin = 10f;

        private readonly TouchSettings settings;
        private readonly System.Action<TouchCommand> runGameCommand;
        private readonly System.Action settingsChanged;
        private readonly RectTransform root;
        private readonly RectTransform dock;
        private readonly Image launcher;
        private readonly TextMeshProUGUI launcherLabel;
        private readonly TouchDockDrag dockDrag;
        private readonly RectTransform dockDragShield;
        private readonly RectTransform toolbar;
        private readonly Image precisionButton;
        private readonly TextMeshProUGUI precisionButtonLabel;
        private readonly Image overlayButton;
        private readonly RectTransform overlays;
        private readonly RectTransform buildStrip;
        private readonly Button buildPlace;
        private readonly Button buildRotate;
        private readonly Button buildExit;
        private readonly RectTransform toolPreview;
        private readonly RectTransform previewArea;
        private readonly RectTransform previewLine;
        private readonly RectTransform previewRoute;
        private readonly RectTransform[] previewRouteSegments = new RectTransform[MaxPreviewRouteSegments];
        private readonly RectTransform aim;
        private readonly RectTransform aimCaptionPanel;
        private readonly TextMeshProUGUI aimCaption;
        private readonly TextMeshProUGUI diagnostics;
        private readonly RectTransform diagnosticsPanel;
        private readonly List<System.Action> refreshSettings = new List<System.Action>();
        private readonly bool chinese;
        private RectTransform modal;
        private RectTransform settingsDialog;
        private Vector2 settingsDialogSize;
        private bool inGame;
        private bool toolbarExpanded;
        private bool building;
        private string currentStatus;
        private int viewportWidth;
        private int viewportHeight;
        private Vector2 viewportHudSize;
        private TouchDockBounds dockBounds;
        private Vector2 dockDragStart;
        private Vector2 dockDragOrigin;
        private bool dockMoved;
        private float dockScale;
        private int visibleRouteSegments;

        public TouchHud(TouchSettings settings, System.Action<TouchCommand> runGameCommand, System.Action settingsChanged)
        {
            this.settings = settings;
            this.runGameCommand = runGameCommand;
            this.settingsChanged = settingsChanged;
            string language = Localization.GetCurrentLanguageCode();
            chinese = !string.IsNullOrEmpty(language)
                ? language.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                : Application.systemLanguage == SystemLanguage.Chinese || Application.systemLanguage == SystemLanguage.ChineseSimplified
                    || Application.systemLanguage == SystemLanguage.ChineseTraditional;

            var container = new GameObject("OniTouchControls.Hud", typeof(RectTransform));
            root = container.GetComponent<RectTransform>();
            var canvas = container.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 16000;
            var scaler = container.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            container.AddComponent<GraphicRaycaster>();
            UnityEngine.Object.DontDestroyOnLoad(container);

            toolPreview = CreateRect(root, "Touch tool preview");
            Place(toolPreview, Center, Center, Vector2.zero, Vector2.zero);
            previewArea = CreatePanel(toolPreview, "Preview area", new Color32(255, 215, 121, 34), false);
            SetPreviewEdge(CreatePanel(previewArea, "Top edge", AimColor, false), true, 1);
            SetPreviewEdge(CreatePanel(previewArea, "Bottom edge", AimColor, false), true, 0);
            SetPreviewEdge(CreatePanel(previewArea, "Left edge", AimColor, false), false, 0);
            SetPreviewEdge(CreatePanel(previewArea, "Right edge", AimColor, false), false, 1);
            previewLine = CreatePanel(toolPreview, "Preview line", AimColor, false);
            previewRoute = CreateRect(toolPreview, "Preview build route");
            Stretch(previewRoute, 0, 0, 0, 0);
            previewRoute.gameObject.SetActive(false);
            toolPreview.gameObject.SetActive(false);

            aim = CreateRect(root, "Precision crosshair");
            Place(aim, Center, Center, Vector2.zero, Vector2.zero);
            CreateAimLine(new Vector2(0, -11), new Vector2(2, 14));
            CreateAimLine(new Vector2(0, 11), new Vector2(2, 14));
            CreateAimLine(new Vector2(-11, 0), new Vector2(14, 2));
            CreateAimLine(new Vector2(11, 0), new Vector2(14, 2));
            aimCaptionPanel = CreatePanel(aim, "Aim details", Panel, false);
            aimCaption = CreateLabel(aimCaptionPanel, string.Empty, 14f, TextAlignmentOptions.Center);
            Stretch(aimCaption.rectTransform, 6, 2, 6, 2);
            aim.gameObject.SetActive(false);

            diagnosticsPanel = CreatePanel(root, "Touch diagnostics", Panel, false);
            Place(diagnosticsPanel, Vector2.zero, Vector2.zero, new Vector2(14, 74), DiagnosticsSize);
            diagnostics = CreateLabel(diagnosticsPanel, string.Empty, 14, TextAlignmentOptions.MidlineLeft);
            Stretch(diagnostics.rectTransform, 10, 4, 10, 4);
            diagnostics.textWrappingMode = TextWrappingModes.Normal;

            dock = CreateRect(root, "Touch controls");
            Place(dock, Center, TopLeft, Vector2.zero, new Vector2(DockWidth, LauncherHeight));
            launcher = AddButton(dock, L("触控设置", "Touch setup"), 14, ToggleLauncher, Accent,
                TopLeft, TopLeft, Vector2.zero, new Vector2(DockWidth, LauncherHeight));
            launcherLabel = launcher.GetComponentInChildren<TextMeshProUGUI>();
            dockDrag = launcher.gameObject.AddComponent<TouchDockDrag>();
            dockDrag.Initialize(this);

            toolbar = CreatePanel(dock, "Touch toolbar", Panel);
            Place(toolbar, TopLeft, TopLeft, Vector2.zero, new Vector2(ToolbarWidth, ToolbarHeight));
            AddControlButton(toolbar, L("暂停／继续", "Pause / Play"), TouchCommand.Pause, 8, 8, 100, 36);
            overlayButton = AddControlButton(toolbar, L("覆盖层", "Overlays"), TouchCommand.ToggleOverlays, 114, 8, 84, 36);
            AddControlButton(toolbar, L("设置", "Settings"), TouchCommand.ToggleSettings, 204, 8, 78, 36);

            RectTransform speeds = CreatePanel(toolbar, "Playback speed", GroupFill, false);
            Place(speeds, TopLeft, TopLeft, new Vector2(8, -50), new Vector2(274, 34));
            TextMeshProUGUI speedLabel = CreateLabel(speeds, L("速度", "Speed"), 14, TextAlignmentOptions.MidlineLeft);
            speedLabel.color = Muted;
            Place(speedLabel.rectTransform, TopLeft, TopLeft, new Vector2(9, 0), new Vector2(54, 34));
            AddControlButton(speeds, "1×", TouchCommand.SpeedOne, 66, 0, 64, 34);
            AddControlButton(speeds, "2×", TouchCommand.SpeedTwo, 136, 0, 64, 34);
            AddControlButton(speeds, "3×", TouchCommand.SpeedThree, 206, 0, 68, 34);

            RectTransform construction = CreatePanel(toolbar, "Construction controls", GroupFill, false);
            Place(construction, TopLeft, TopLeft, new Vector2(8, -90), new Vector2(274, 36));
            AddControlButton(construction, L("取消", "Cancel"), TouchCommand.Cancel, 0, 0, 45, 36);
            AddControlButton(construction, L("旋转", "Rotate"), TouchCommand.Rotate, 49, 0, 47, 36);
            AddControlButton(construction, L("优−", "P−"), TouchCommand.PriorityDown, 100, 0, 40, 36);
            AddControlButton(construction, L("优+", "P+"), TouchCommand.PriorityUp, 144, 0, 40, 36);
            precisionButton = AddControlButton(construction, L("精确施工", "Precision aim"), TouchCommand.TogglePrecision, 188, 0, 86, 36);
            precisionButtonLabel = precisionButton.GetComponentInChildren<TextMeshProUGUI>();

            overlays = CreatePanel(dock, "Overlay shortcuts", Panel);
            Place(overlays, TopLeft, TopLeft, Vector2.zero, new Vector2(OverlayWidth, OverlayHeight));
            AddOverlayButton(0, L("氧气", "Oxygen"), TouchCommand.OverlayOxygen);
            AddOverlayButton(1, L("电力", "Power"), TouchCommand.OverlayPower);
            AddOverlayButton(2, L("温度", "Temperature"), TouchCommand.OverlayTemperature);
            AddOverlayButton(3, L("液体管道", "Plumbing"), TouchCommand.OverlayPlumbing);
            AddOverlayButton(4, L("气体管道", "Ventilation"), TouchCommand.OverlayVentilation);
            AddOverlayButton(5, L("自动化", "Automation"), TouchCommand.OverlayAutomation);
            AddOverlayButton(6, L("运输轨道", "Conveyors"), TouchCommand.OverlayConveyors);
            overlays.gameObject.SetActive(false);
            toolbar.gameObject.SetActive(false);

            buildStrip = CreatePanel(dock, "Touch building controls", Panel);
            Place(buildStrip, TopLeft, TopLeft, Vector2.zero, new Vector2(BuildStripWidth, BuildStripHeight));
            buildExit = AddBuildButton(L("退出建造", "Exit build"), TouchCommand.ExitBuild, ButtonFill, 104);
            buildRotate = AddBuildButton(L("旋转", "Rotate"), TouchCommand.Rotate, ButtonFill, 68);
            buildPlace = AddBuildButton(L("放置", "Place"), TouchCommand.CommitBuild, Accent, 94);
            buildRotate.interactable = false;
            buildPlace.interactable = false;
            buildStrip.gameObject.SetActive(false);

            // A captured HUD drag must not send its release to a Unity drop target underneath.
            dockDragShield = CreatePanel(root, "Floating controls drag shield", new Color32(0, 0, 0, 1));
            Stretch(dockDragShield, 0, 0, 0, 0);
            dockDragShield.gameObject.SetActive(false);
            viewportWidth = Screen.width;
            viewportHeight = Screen.height;
            ApplySettings();
        }

        public void SetInGame(bool value)
        {
            int width = Screen.width;
            int height = Screen.height;
            bool resized = viewportWidth != width || viewportHeight != height || viewportHudSize != root.rect.size;
            if (inGame == value && !resized)
                return;
            viewportWidth = width;
            viewportHeight = height;
            inGame = value;
            if (!inGame)
                toolbarExpanded = false;
            if (!value || resized)
            {
                dockDrag.Finish();
                CloseTransient();
                SetToolPreview(null, null, false);
                SetAim(null, null);
            }
            ApplySettings();
        }

        public void RefreshSettings()
        {
            ApplySettings();
        }

        internal bool HasOpenDialog => modal != null;

        internal void SetBuildContext(bool isActive, bool canPlace, bool canRotate)
        {
            if (building == isActive && buildPlace.interactable == canPlace && buildRotate.interactable == canRotate)
                return;

            building = isActive;
            buildPlace.interactable = canPlace;
            buildRotate.interactable = canRotate;
            UpdateBuildStrip();
        }

        internal void FinishDockDrag()
        {
            dockDrag.Finish();
        }

        internal void BeginDockDrag(Vector2 pressPosition)
        {
            dockDragStart = ScreenToHud(pressPosition);
            dockDragOrigin = dock.anchoredPosition;
            dockMoved = false;
            dockDragShield.gameObject.SetActive(true);
        }

        internal void MoveDockDrag(Vector2 screenPosition)
        {
            Vector2 requested = dockDragOrigin + ScreenToHud(screenPosition) - dockDragStart;
            TouchPoint fraction = dockBounds.Fraction(new TouchPoint(requested.x, requested.y));
            TouchPoint next = dockBounds.Position(fraction.X, fraction.Y);
            if (dock.anchoredPosition == new Vector2(next.X, next.Y))
                return;
            settings.DockPositionX = fraction.X;
            settings.DockPositionY = fraction.Y;
            dockMoved = true;
            PositionDock(next);
        }

        internal void EndDockDrag()
        {
            dockDragShield.gameObject.SetActive(false);
            if (dockMoved)
                settingsChanged?.Invoke();
        }

        internal void SetInputDiagnostics(string sourceStatus, int count, TouchContact? contact, Vector3 mousePosition,
            string gesture, string tap, string selected, string lastMouseDown)
        {
            string source = sourceStatus ?? L("接收已暂停", "Reception paused");
            string status = source + " | " + L("当前触点 ", "Active contacts ") + count.ToString(CultureInfo.InvariantCulture);
            string detail = L("等待触点", "Waiting for a contact");
            if (contact.HasValue)
            {
                TouchContact latest = contact.Value;
                detail = string.Format(CultureInfo.InvariantCulture,
                    L("触点 {0} ({1:0}, {2:0}) · 分发前引擎鼠标 ({3:0}, {4:0})",
                        "Touch {0} ({1:0}, {2:0}) · Engine mouse before ({3:0}, {4:0})"),
                    PhaseText(latest.Phase), latest.Point.X, latest.Point.Y, mousePosition.x, mousePosition.y);
            }
            status += "\n" + detail;
            if (gesture != null)
                status += "\n" + L("手势 ", "Gesture ") + gesture;
            if (tap != null)
                status += "\n" + tap;
            status += "\n" + L("当前选中 ", "Current selection ") + (selected ?? "—")
                + " · " + L("左键 ", "Left mouse ") + (lastMouseDown ?? "—");
            if (string.Equals(currentStatus, status, StringComparison.Ordinal))
                return;
            currentStatus = status;
            diagnostics.text = status;
        }

        private string PhaseText(ContactPhase phase)
        {
            switch (phase)
            {
                case ContactPhase.Down: return L("按下", "Down");
                case ContactPhase.Move: return L("移动", "Move");
                case ContactPhase.Up: return L("抬起", "Up");
                default: return L("取消", "Cancel");
            }
        }

        public void ShowTargets(IList<TouchTarget> targets, TouchPoint near)
        {
            if (targets == null || targets.Count == 0)
                return;

            Rect dimensions = root.rect;
            float width = Mathf.Min(340f, dimensions.width - 24f);
            float height = Mathf.Min(56f + targets.Count * 48f, Mathf.Min(350f, dimensions.height - 24f));
            if (width < 150f || height < 105f)
                return;

            var team = CreateModal(L("选择目标", "Select target"), new Vector2(width, height));
            Vector2 point = ScreenToHud(near);
            float side = settings.LeftHanded ? 28f : -28f;
            float x = Mathf.Clamp(point.x + side - width * 0.5f, dimensions.xMin + 12f, dimensions.xMax - width - 12f);
            float y = Mathf.Clamp(point.y + 24f, dimensions.yMin + 12f, dimensions.yMax - height - 12f);
            Place(team, Center, Vector2.zero, new Vector2(x, y), new Vector2(width, height));
            RectTransform content = CreateScrollPanel(team, targets.Count * 48f);
            for (int i = 0; i < targets.Count; i++)
            {
                TouchTarget target = targets[i];
                if (target == null)
                    continue;
                RectTransform row = AddButton(content, target.Name, 15, () => SelectTarget(target), ButtonFill,
                    new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 48), new Vector2(width - 34, 43)).rectTransform;
                TextMeshProUGUI label = row.GetComponentInChildren<TextMeshProUGUI>();
                label.alignment = TextAlignmentOptions.MidlineLeft;
                if (!string.IsNullOrEmpty(target.Detail))
                {
                    Stretch(label.rectTransform, 12, 19, 12, 2);
                    TextMeshProUGUI detail = CreateLabel(row, target.Detail, 11, TextAlignmentOptions.MidlineLeft);
                    detail.color = Muted;
                    Place(detail.rectTransform, Vector2.zero, Vector2.zero, new Vector2(12, 3), new Vector2(width - 60, 16));
                }
                else
                    Stretch(label.rectTransform, 12, 2, 12, 2);
            }
        }

        public void SetAim(TouchPoint? point, string detail)
        {
            if (!point.HasValue || !inGame || !settings.Enabled)
            {
                aim.gameObject.SetActive(false);
                return;
            }

            Vector2 local = ScreenToHud(point.Value);
            Rect dimensions = root.rect;
            aim.anchoredPosition = local;
            aim.gameObject.SetActive(true);
            aimCaptionPanel.gameObject.SetActive(!string.IsNullOrEmpty(detail));
            if (string.IsNullOrEmpty(detail))
                return;

            if (!string.Equals(aimCaption.text, detail, StringComparison.Ordinal))
                aimCaption.text = detail;
            float width = Mathf.Min(216f, dimensions.width - 24f);
            if (width <= 0f)
                return;
            float captionX = local.x + (settings.LeftHanded ? 22f : -width - 22f);
            captionX = Mathf.Clamp(captionX, dimensions.xMin + 8f, dimensions.xMax - width - 8f);
            float captionY = Mathf.Clamp(local.y + 14f, dimensions.yMin + 8f, dimensions.yMax - 38f);
            Place(aimCaptionPanel, Center, Vector2.zero, new Vector2(captionX, captionY) - local, new Vector2(width, 30));
        }

        public void SetToolPreview(TouchPoint? start, TouchPoint? end, bool line)
        {
            if (previewRoute.gameObject.activeSelf)
                previewRoute.gameObject.SetActive(false);
            if (!start.HasValue || !end.HasValue || !inGame || !settings.Enabled)
            {
                toolPreview.gameObject.SetActive(false);
                return;
            }

            Vector2 a = ScreenToHud(start.Value);
            Vector2 b = ScreenToHud(end.Value);
            Vector2 middle = (a + b) * 0.5f;
            Vector2 length = b - a;
            bool useLine = line && length.sqrMagnitude > 1f;
            previewLine.gameObject.SetActive(useLine);
            previewArea.gameObject.SetActive(!useLine);
            if (useLine)
                PositionPreviewLine(previewLine, middle, length);
            else
            {
                var size = new Vector2(Mathf.Max(18f, Mathf.Abs(length.x)), Mathf.Max(18f, Mathf.Abs(length.y)));
                Place(previewArea, Center, Center, middle, size);
            }
            toolPreview.gameObject.SetActive(true);
        }

        public void SetBuildRoutePreview(IReadOnlyList<TouchPoint> points)
        {
            if (points == null || points.Count < 2 || !inGame || !settings.Enabled || modal != null)
            {
                SetToolPreview(null, null, false);
                return;
            }

            previewArea.gameObject.SetActive(false);
            previewLine.gameObject.SetActive(false);
            // Show consecutive samples of a long route near the aim point without a chord across omitted bends.
            int first = Math.Max(0, points.Count - 1 - MaxPreviewRouteSegments);
            Vector2 previous = ScreenToHud(points[first]);
            int shown = 0;
            for (int i = first + 1; i < points.Count; ++i)
            {
                Vector2 next = ScreenToHud(points[i]);
                Vector2 length = next - previous;
                if (length.sqrMagnitude <= 1f)
                    continue;

                var segment = previewRouteSegments[shown];
                if (segment == null)
                {
                    segment = CreatePanel(previewRoute, "Build route segment", AimColor, false);
                    previewRouteSegments[shown] = segment;
                }
                PositionPreviewLine(segment, (previous + next) * 0.5f, length);
                if (shown >= visibleRouteSegments)
                    segment.gameObject.SetActive(true);
                ++shown;
                previous = next;
            }

            for (int i = shown; i < visibleRouteSegments; ++i)
                previewRouteSegments[i].gameObject.SetActive(false);
            visibleRouteSegments = shown;
            previewRoute.gameObject.SetActive(shown != 0);
            toolPreview.gameObject.SetActive(shown != 0);
        }

        private static void PositionPreviewLine(RectTransform line, Vector2 middle, Vector2 length)
        {
            Place(line, Center, Center, middle, new Vector2(length.magnitude, 3f));
            line.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(length.y, length.x) * Mathf.Rad2Deg);
        }

        public bool CloseTransient()
        {
            if (modal != null)
            {
                modal.gameObject.SetActive(false);
                if (modal != settingsDialog)
                    UnityEngine.Object.Destroy(modal.gameObject);
                modal = null;
                UpdateBuildStrip();
                return true;
            }
            if (overlays.gameObject.activeSelf)
            {
                SetOverlays(false);
                return true;
            }
            return false;
        }

        public void Dispose()
        {
            if (root == null)
                return;
            dockDrag.Finish();
            root.gameObject.SetActive(false);
            refreshSettings.Clear();
            UnityEngine.Object.Destroy(root.gameObject);
        }

        private void SelectTarget(TouchTarget target)
        {
            CloseTransient();
            if (target.Select != null)
                target.Select();
        }

        private void Execute(TouchCommand command)
        {
            switch (command)
            {
                case TouchCommand.ToggleOverlays:
                    SetOverlays(!overlays.gameObject.activeSelf);
                    return;
                case TouchCommand.TogglePrecision:
                    settings.Precision = !settings.Precision;
                    ApplySettingsChange();
                    return;
                case TouchCommand.ToggleDiagnostics:
                    settings.Diagnostics = !settings.Diagnostics;
                    ApplySettingsChange();
                    return;
                case TouchCommand.ToggleSettings:
                    OpenSettings();
                    return;
                case TouchCommand.Cancel:
                    if (CloseTransient())
                        return;
                    break;
            }
            if (runGameCommand != null)
                runGameCommand(command);
        }

        private bool ToolbarAvailable => inGame && settings.Enabled && settings.Toolbar;

        private void ToggleLauncher()
        {
            if (!ToolbarAvailable)
            {
                OpenSettings();
                return;
            }

            toolbarExpanded = !toolbarExpanded;
            UpdateToolbar();
        }

        private void OpenSettings()
        {
            dockDrag.Finish();
            Rect dimensions = root.rect;
            float width = Mathf.Min(410f, dimensions.width - 32f);
            float height = Mathf.Min(548f, dimensions.height - 32f);
            if (width < 150f || height < 105f)
                return;

            Vector2 size = new Vector2(width, height);
            if (settingsDialog != null && settingsDialogSize == size)
            {
                CloseTransient();
                SetOverlays(false);
                modal = settingsDialog;
                modal.gameObject.SetActive(true);
                UpdateBuildStrip();
                RefreshSettingsFields();
                return;
            }
            if (settingsDialog != null)
            {
                CloseTransient();
                UnityEngine.Object.Destroy(settingsDialog.gameObject);
                refreshSettings.Clear();
            }

            var popup = CreateModal(L("触控设置", "Touch settings"), size);
            settingsDialog = modal;
            settingsDialogSize = size;
            const int rows = 13;
            RectTransform content = CreateScrollPanel(popup, rows * RowHeight);
            float rowWidth = width - 34f;
            AddAdjustment(content, 0, rowWidth, L("悬浮控件大小", "Floating controls size"), () => settings.DockScalePercent,
                value => settings.DockScalePercent = value, 5f, TouchSettings.MinimumDockScalePercent,
                TouchSettings.MaximumDockScalePercent, "0", "%");
            AddSettingTitle(content, 1, rowWidth, L("悬浮控件位置", "Floating controls position"), 84);
            AddButton(content, L("重置", "Reset"), 14, ResetDockPosition, ButtonFill,
                TopLeft, TopLeft, new Vector2(rowWidth - 70f, -RowHeight), new Vector2(66f, 35f));
            AddToggle(content, 2, rowWidth, L("启用触控", "Touch controls"), () => settings.Enabled, value => settings.Enabled = value);
            AddToggle(content, 3, rowWidth, L("游戏内工具栏", "In-game toolbar"), () => settings.Toolbar, value => settings.Toolbar = value);
            AddToggle(content, 4, rowWidth, L("精确施工", "Precision aim"), () => settings.Precision, value => settings.Precision = value,
                L("已开启", "Enabled"), L("已关闭", "Disabled"));
            AddToggle(content, 5, rowWidth, L("左手布局", "Left-handed layout"), () => settings.LeftHanded, value => settings.LeftHanded = value);
            AddToggle(content, 6, rowWidth, L("输入诊断", "Input diagnostics"), () => settings.Diagnostics, value => settings.Diagnostics = value);
            AddToggle(content, 7, rowWidth, L("双击执行备用操作", "Double tap for alternate action"), () => settings.DoubleTapAlternate, value => settings.DoubleTapAlternate = value);
            AddToggle(content, 8, rowWidth, L("双指轻点取消工具", "Two-finger tap cancels tool"), () => settings.TwoFingerTapCancel, value => settings.TwoFingerTapCancel = value);
            AddAdjustment(content, 9, rowWidth, L("拖动阈值", "Drag threshold"), () => settings.DragThreshold,
                value => settings.DragThreshold = value, 2f, 4f, 36f, "0", " px");
            AddAdjustment(content, 10, rowWidth, L("长按时长", "Long press"), () => settings.LongPressSeconds,
                value => settings.LongPressSeconds = value, 0.05f, 0.25f, 1.25f, "0.00", " s");
            AddAdjustment(content, 11, rowWidth, L("缩放灵敏度", "Zoom sensitivity"), () => settings.ZoomSensitivity,
                value => settings.ZoomSensitivity = value, 0.1f, 0.4f, 2.5f, "0.0", "");
            AddAdjustment(content, 12, rowWidth, L("准星偏移", "Aim offset"), () => settings.AimOffset,
                value => settings.AimOffset = value, 6f, 0f, 110f, "0", " px");
        }

        private void ResetDockPosition()
        {
            settings.DockPositionX = null;
            settings.DockPositionY = null;
            ApplySettingsChange();
        }

        private RectTransform CreateModal(string title, Vector2 size)
        {
            CloseTransient();
            SetOverlays(false);
            modal = CreateRect(root, "Touch dialog");
            UpdateBuildStrip();
            Stretch(modal, 0, 0, 0, 0);

            RectTransform backdrop = CreatePanel(modal, "Dismiss dialog", new Color32(0, 0, 0, 85));
            Stretch(backdrop, 0, 0, 0, 0);
            Button dismiss = backdrop.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = backdrop.GetComponent<Image>();
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(() => CloseTransient());

            RectTransform popup = CreatePanel(modal, "Dialog", Panel);
            Place(popup, Center, Center, Vector2.zero, size);
            TextMeshProUGUI titleLabel = CreateLabel(popup, title, 20, TextAlignmentOptions.MidlineLeft);
            Place(titleLabel.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(14, -5), new Vector2(size.x - 104, 34));
            AddButton(popup, L("关闭", "Close"), 13, () => CloseTransient(), ButtonFill,
                new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -8), new Vector2(70, 30));
            return popup;
        }

        private RectTransform CreateScrollPanel(RectTransform popup, float height)
        {
            RectTransform bounds = CreatePanel(popup, "Scrollable settings or targets", new Color32(10, 19, 27, 222));
            Stretch(bounds, 10, 9, 10, 47);
            bounds.gameObject.AddComponent<RectMask2D>();
            var scroll = bounds.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.inertia = true;
            scroll.scrollSensitivity = 22f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.viewport = bounds;

            RectTransform content = CreateRect(bounds, "Scrollable content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0, 1);
            content.sizeDelta = new Vector2(-14, height + 12);
            content.anchoredPosition = new Vector2(7, -6);
            scroll.content = content;
            scroll.verticalNormalizedPosition = 1f;
            return content;
        }

        private void AddToggle(RectTransform content, int row, float width, string title, Func<bool> read, System.Action<bool> write,
            string onText = null, string offText = null)
        {
            TextMeshProUGUI label = AddSettingTitle(content, row, width, title, 84);
            Image toggle = AddButton(content, string.Empty, 14, () =>
            {
                write(!read());
                ApplySettingsChange();
            }, ButtonFill, TopLeft, TopLeft, new Vector2(width - 70, -row * RowHeight), new Vector2(66, 35));
            TextMeshProUGUI state = toggle.GetComponentInChildren<TextMeshProUGUI>();
            string enabledText = onText ?? L("开", "On");
            string disabledText = offText ?? L("关", "Off");
            System.Action refresh = () =>
            {
                bool enabled = read();
                state.text = enabled ? enabledText : disabledText;
                toggle.color = enabled ? Accent : ButtonFill;
                label.color = enabled ? Ink : Muted;
            };
            refreshSettings.Add(refresh);
            refresh();
        }

        private void AddAdjustment(RectTransform content, int row, float width, string title, Func<float> read,
            System.Action<float> write, float step, float minimum, float maximum, string format, string unit)
        {
            AddSettingTitle(content, row, width, title, 152);
            float y = -row * RowHeight;
            AddButton(content, "−", 17, () => Adjust(read, write, -step, minimum, maximum), ButtonFill,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(width - 142, y), new Vector2(34, 35));
            TextMeshProUGUI display = CreateLabel(content, string.Empty, 14, TextAlignmentOptions.Center);
            Place(display.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(width - 102, y), new Vector2(58, 35));
            AddButton(content, "+", 17, () => Adjust(read, write, step, minimum, maximum), ButtonFill,
                new Vector2(0, 1), new Vector2(0, 1), new Vector2(width - 38, y), new Vector2(34, 35));
            System.Action refresh = () => display.text = read().ToString(format, CultureInfo.InvariantCulture) + unit;
            refreshSettings.Add(refresh);
            refresh();
        }

        private TextMeshProUGUI AddSettingTitle(RectTransform content, int row, float width, string title, float reserved)
        {
            TextMeshProUGUI label = CreateLabel(content, title, 14, TextAlignmentOptions.MidlineLeft);
            label.textWrappingMode = TextWrappingModes.Normal;
            Place(label.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(6, -row * RowHeight),
                new Vector2(Mathf.Max(28f, width - reserved), 35));
            return label;
        }

        private void Adjust(Func<float> read, System.Action<float> write, float delta, float minimum, float maximum)
        {
            write(Mathf.Clamp(read() + delta, minimum, maximum));
            ApplySettingsChange();
        }

        private void ApplySettingsChange()
        {
            ApplySettings();
            if (settingsChanged != null)
                settingsChanged();
        }

        private void ApplySettings()
        {
            string precisionText = settings.Precision ? L("精确施工 开", "Aim On") : L("精确施工 关", "Aim Off");
            if (!string.Equals(precisionButtonLabel.text, precisionText, StringComparison.Ordinal))
            {
                precisionButtonLabel.text = precisionText;
                precisionButton.color = settings.Precision ? Accent : ButtonFill;
            }
            if (!settings.Enabled || !settings.Precision)
                aim.gameObject.SetActive(false);
            if (!settings.Enabled)
                SetToolPreview(null, null, false);

            float edge = settings.LeftHanded ? 0f : 1f;
            float offset = settings.LeftHanded ? DockMargin : -DockMargin;
            viewportHudSize = root.rect.size;
            dockScale = settings.DockScalePercent / 100f;
            dock.localScale = new Vector3(dockScale, dockScale, 1f);
            dockBounds = new TouchDockBounds(viewportHudSize.x, viewportHudSize.y,
                DockWidth * dockScale, LauncherHeight * dockScale, DockMargin);
            TouchPoint position = dockBounds.Position(settings.DockPositionX ?? edge, settings.DockPositionY ?? 0.5f);
            dock.anchoredPosition = new Vector2(position.X, position.Y);
            buildExit.GetComponent<RectTransform>().anchoredPosition = new Vector2(settings.LeftHanded ? 180 : 6, -6);
            buildRotate.GetComponent<RectTransform>().anchoredPosition = new Vector2(settings.LeftHanded ? 106 : 116, -6);
            buildPlace.GetComponent<RectTransform>().anchoredPosition = new Vector2(settings.LeftHanded ? 6 : 190, -6);
            UpdateToolbar();

            diagnosticsPanel.gameObject.SetActive(settings.Diagnostics);
            if (!settings.Diagnostics && currentStatus != null)
            {
                currentStatus = null;
                diagnostics.text = string.Empty;
            }
            Vector2 diagnosticAnchor = new Vector2(1f - edge, 0);
            Place(diagnosticsPanel, diagnosticAnchor, diagnosticAnchor, new Vector2(-offset, 74), DiagnosticsSize);
            if (settingsDialog != null && modal == settingsDialog)
                RefreshSettingsFields();
        }

        private void RefreshSettingsFields()
        {
            foreach (System.Action refresh in refreshSettings)
                refresh();
        }

        private void UpdateToolbar()
        {
            bool available = ToolbarAvailable;
            if (!available)
                toolbarExpanded = false;
            string text = !available ? L("触控设置", "Touch setup")
                : toolbarExpanded ? L("触控 −", "Touch −") : L("触控 +", "Touch +");
            if (!string.Equals(launcherLabel.text, text, StringComparison.Ordinal))
                launcherLabel.text = text;

            if (toolbar.gameObject.activeSelf != toolbarExpanded)
                toolbar.gameObject.SetActive(toolbarExpanded);
            if (toolbarExpanded)
                PositionMenus();
            else
                SetOverlays(false);
            UpdateBuildStrip(true);
        }

        private void SetOverlays(bool visible)
        {
            if (overlays.gameObject.activeSelf == visible)
                return;
            overlays.gameObject.SetActive(visible);
            overlayButton.color = visible ? Accent : ButtonFill;
            if (visible)
                PositionMenus();
            UpdateBuildStrip(true);
        }

        private void PositionDock(TouchPoint position)
        {
            dock.anchoredPosition = new Vector2(position.X, position.Y);
            if (toolbarExpanded)
                PositionMenus();
            UpdateBuildStrip(true);
        }

        private void PositionMenus()
        {
            Vector2 origin = dock.anchoredPosition;
            Vector2 toolbarSize = new Vector2(ToolbarWidth, ToolbarHeight) * dockScale;
            float launcherWidth = DockWidth * dockScale;
            float gap = MenuGap * dockScale;
            bool opensRight = origin.x + launcherWidth * 0.5f < 0f;
            float toolbarX = opensRight ? origin.x + launcherWidth + gap : origin.x - toolbarSize.x - gap;
            float toolbarY = origin.y + (toolbarSize.y - LauncherHeight * dockScale) * 0.5f;
            Vector2 panel = ClampMenu(toolbarX, toolbarY, toolbarSize);
            toolbar.anchoredPosition = (panel - origin) / dockScale;

            if (!overlays.gameObject.activeSelf)
                return;
            Vector2 overlaySize = new Vector2(OverlayWidth, OverlayHeight) * dockScale;
            float bottom = panel.y - toolbarSize.y;
            float verticalLimit = viewportHudSize.y * 0.5f - DockMargin;
            float spaceBelow = bottom + verticalLimit;
            float spaceAbove = verticalLimit - panel.y;
            bool opensAbove = spaceBelow < overlaySize.y + gap && spaceAbove > spaceBelow;
            float overlayY = opensAbove ? panel.y + gap + overlaySize.y : bottom - gap;
            Vector2 overlay = ClampMenu(panel.x + (toolbarSize.x - overlaySize.x) * 0.5f, overlayY, overlaySize);
            overlays.anchoredPosition = (overlay - origin) / dockScale;
        }

        private Vector2 ClampMenu(float x, float y, Vector2 size)
        {
            float halfWidth = viewportHudSize.x * 0.5f;
            float halfHeight = viewportHudSize.y * 0.5f;
            float left = -halfWidth + DockMargin;
            float top = halfHeight - DockMargin;
            float right = Mathf.Max(left, halfWidth - DockMargin - size.x);
            float bottom = Mathf.Min(top, -halfHeight + DockMargin + size.y);
            return new Vector2(Mathf.Clamp(x, left, right), Mathf.Clamp(y, bottom, top));
        }

        private void UpdateBuildStrip(bool reflow = false)
        {
            bool visible = building && inGame && settings.Enabled && modal == null;
            if (!visible && previewRoute.gameObject.activeSelf)
                SetToolPreview(null, null, false);
            if (buildStrip.gameObject.activeSelf != visible)
            {
                buildStrip.gameObject.SetActive(visible);
                reflow = visible;
            }
            if (visible && reflow)
                PositionBuildStrip();
        }

        private void PositionBuildStrip()
        {
            float scale = Mathf.Min(Mathf.Max(dockScale, MinimumBuildStripScale),
                Mathf.Min((viewportHudSize.x - 2 * DockMargin) / BuildStripWidth,
                    (viewportHudSize.y - 2 * DockMargin) / BuildStripHeight));
            scale = Mathf.Max(0.01f, scale);
            buildStrip.localScale = Vector3.one * (scale / dockScale);

            Vector2 origin = dock.anchoredPosition;
            float launcherWidth = DockWidth * dockScale;
            float top = origin.y;
            float bottom = top - LauncherHeight * dockScale;
            if (toolbar.gameObject.activeSelf)
                IncludeDockMenu(OriginY(toolbar), ToolbarHeight * dockScale, ref top, ref bottom);
            if (overlays.gameObject.activeSelf)
                IncludeDockMenu(OriginY(overlays), OverlayHeight * dockScale, ref top, ref bottom);

            var size = new Vector2(BuildStripWidth, BuildStripHeight) * scale;
            float limit = viewportHudSize.y * 0.5f - DockMargin;
            float below = bottom + limit;
            float above = limit - top;
            bool opensAbove = below < size.y + MenuGap && above > below;
            float y = opensAbove ? top + MenuGap + size.y : bottom - MenuGap;
            float x = origin.x + launcherWidth * 0.5f < 0f ? origin.x : origin.x + launcherWidth - size.x;
            buildStrip.anchoredPosition = (ClampMenu(x, y, size) - origin) / dockScale;
        }

        private float OriginY(RectTransform menu) => dock.anchoredPosition.y + menu.anchoredPosition.y * dockScale;

        private static void IncludeDockMenu(float menuTop, float menuHeight, ref float top, ref float bottom)
        {
            top = Mathf.Max(top, menuTop);
            bottom = Mathf.Min(bottom, menuTop - menuHeight);
        }

        private void CreateAimLine(Vector2 position, Vector2 size)
        {
            RectTransform outline = CreatePanel(aim, "Crosshair outline", new Color32(0, 0, 0, 235), false);
            Place(outline, Center, Center, position, size + new Vector2(2, 2));
            RectTransform line = CreatePanel(aim, "Crosshair line", AimColor, false);
            Place(line, Center, Center, position, size);
        }

        private static void SetPreviewEdge(RectTransform edge, bool horizontal, float side)
        {
            edge.anchorMin = horizontal ? new Vector2(0, side) : new Vector2(side, 0);
            edge.anchorMax = horizontal ? new Vector2(1, side) : new Vector2(side, 1);
            edge.pivot = horizontal ? new Vector2(0.5f, side) : new Vector2(side, 0.5f);
            edge.anchoredPosition = Vector2.zero;
            edge.sizeDelta = horizontal ? new Vector2(0, 2) : new Vector2(2, 0);
        }

        private Image AddControlButton(RectTransform parent, string title, TouchCommand command,
            float left, float top, float width, float height)
        {
            return AddButton(parent, title, 14, () => Execute(command), ButtonFill, TopLeft, TopLeft,
                new Vector2(left, -top), new Vector2(width, height));
        }

        private Button AddBuildButton(string title, TouchCommand command, Color fill, float width)
        {
            return AddButton(buildStrip, title, 17, () => Execute(command), fill, TopLeft, TopLeft,
                Vector2.zero, new Vector2(width, 48)).GetComponent<Button>();
        }

        private void AddOverlayButton(int index, string title, TouchCommand command)
        {
            AddButton(overlays, title, 14, () =>
            {
                SetOverlays(false);
                Execute(command);
            }, ButtonFill, TopLeft, TopLeft, new Vector2(8 + index % 2 * 108, -8 - index / 2 * 36), new Vector2(102, 31));
        }

        private Vector2 ScreenToHud(TouchPoint point)
        {
            return ScreenToHud(new Vector2(point.X, point.Y));
        }

        private Vector2 ScreenToHud(Vector2 point)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(root, point, null, out local);
            return local;
        }

        private string L(string zh, string en) { return chinese ? zh : en; }

        private static RectTransform CreateRect(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(RectTransform));
            var rect = node.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static RectTransform CreatePanel(Transform parent, string name, Color color, bool blocksInput = true)
        {
            RectTransform rect = CreateRect(parent, name);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = blocksInput;
            return rect;
        }

        private static TextMeshProUGUI CreateLabel(Transform parent, string value, float fontSize, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = CreateRect(parent, "Label").gameObject.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = Localization.FontAsset;
            if (font != null)
                label.font = font;
            label.text = value ?? string.Empty;
            label.fontSize = fontSize;
            label.alignment = alignment;
            label.color = Ink;
            label.richText = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            return label;
        }

        private static Image AddButton(Transform parent, string label, float fontSize, System.Action click, Color fill,
            Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            RectTransform rect = CreatePanel(parent, label.Length == 0 ? "Toggle" : label, fill);
            Place(rect, anchor, pivot, position, size);
            Image image = rect.GetComponent<Image>();
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.87f, 0.96f, 1f, 1f);
            colors.pressedColor = new Color(0.67f, 0.82f, 0.84f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() => click());
            var text = CreateLabel(rect, label, fontSize, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 3, 0, 3, 0);
            return image;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
