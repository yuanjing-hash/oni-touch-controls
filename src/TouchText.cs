using System;

namespace OniTouchControls
{
    internal enum TouchSourceState
    {
        WaitingForWindow, Unavailable, AttachRejected, WaitingForTouch, AttachFailed,
        StaleContact, MessageCanceled, FrameCanceled, Pointer, Legacy, QueueFull
    }

    // The selected game locale is used for the lifetime of the game's touch UI.
    // The native receiver and trace tags remain independent of localization.
    internal struct TouchText
    {
        private readonly bool chinese;

        internal TouchText(string languageCode)
        {
            string code = languageCode == null ? string.Empty : languageCode.Trim();
            chinese = code.StartsWith("zh", StringComparison.OrdinalIgnoreCase) &&
                (code.Length == 2 || code[2] == '-' || code[2] == '_');
        }

        internal string Select(string zh, string en) { return chinese ? zh : en; }

        internal string SourceStatus(TouchSourceState state, string error)
        {
            switch (state)
            {
                case TouchSourceState.WaitingForWindow: return Select("等待游戏窗口", "Waiting for game window");
                case TouchSourceState.Unavailable: return Select("当前平台不支持 Windows 触控输入", "Windows touch input unavailable on this platform");
                case TouchSourceState.AttachRejected: return Select("无法连接游戏窗口", "Could not attach to the game window");
                case TouchSourceState.WaitingForTouch: return Select("已连接游戏窗口，等待触控输入", "Game window attached; waiting for touch");
                case TouchSourceState.AttachFailed: return Select("Windows 触控连接失败：", "Windows touch attachment failed: ") + error;
                case TouchSourceState.StaleContact: return Select("触控已取消：触点无更新", "Touch canceled: no contact updates");
                case TouchSourceState.MessageCanceled: return Select("触控消息已取消：", "Touch message canceled: ") + error;
                case TouchSourceState.FrameCanceled: return Select("Windows Touch 帧已取消：", "Windows Touch frame canceled: ") + error;
                case TouchSourceState.Pointer: return Select("正在接收 Windows Pointer 触控", "Receiving Windows Pointer touch");
                case TouchSourceState.Legacy: return Select("正在接收 Windows Touch 消息", "Receiving Windows Touch messages");
                case TouchSourceState.QueueFull: return Select("触控已取消：输入队列已满", "Touch canceled: input queue saturated");
                default: return Select("接收已暂停", "Reception paused");
            }
        }

        internal string Route(TouchRoute route)
        {
            switch (route)
            {
                case TouchRoute.Ui: return Select("界面", "UI");
                case TouchRoute.Browse: return Select("地图", "Map");
                case TouchRoute.Tool: return Select("工具", "Tool");
                case TouchRoute.Research: return Select("研究", "Research");
                case TouchRoute.StarMap: return Select("星图", "Starmap");
                default: return Select("忽略", "Ignored");
            }
        }

        // Trace actions are invariant tags. Translate only when rendering their labels.
        internal string Gesture(string action)
        {
            switch (action)
            {
                case "Down": return Select("按下", "Down");
                case "Tap": return Select("轻点", "Tap");
                case "TapPending": return Select("等待轻点确认", "Tap pending");
                case "DelayedTap": return Select("确认轻点", "Delayed tap");
                case "LongPress": return Select("长按", "Long press");
                case "AlternateTap": return Select("备用操作", "Alternate tap");
                case "DragEnd": return Select("结束拖动", "Drag ended");
                case "Cancel": return Select("取消", "Canceled");
                case "WaitForRelease": return Select("等待抬起", "Waiting for release");
                case "Idle": return Select("空闲", "Idle");
                default: return action;
            }
        }

        internal string Contact(ContactPhase phase)
        {
            switch (phase)
            {
                case ContactPhase.Down: return Select("按下", "Down");
                case ContactPhase.Move: return Select("移动", "Move");
                case ContactPhase.Up: return Select("抬起", "Up");
                default: return Select("取消", "Cancel");
            }
        }
    }
}
