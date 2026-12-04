# Windows 触控窗口测试

在 Windows 上从仓库根目录运行以下命令。

```powershell
pwsh -File ./tests/windows/Run.ps1 -GameManaged '<Steam game>/OxygenNotIncluded_Data/Managed'
```

测试在独立进程中创建屏幕外的窗口，检查触控挂接、阻止重复挂接、恢复原触控注册和销毁窗口时清理。游戏内手势和实际设备的触点传递需要在游戏里验收。
