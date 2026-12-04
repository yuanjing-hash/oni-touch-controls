# 殖民地触控 | ONI Touch Controls

《缺氧》的独立 Windows 触控模组，优先适配 Oni Moono。游戏窗口接收的标准触点来自本机触屏或支持透传的远控端。一根触点支持点按和拖动，两根独立触点才能使用捏合。

## 操作

在地图上点按选择，单指拖动镜头，双指平移缩放。长按密集位置打开目标选择。施工时拖动预览，抬手提交；第二指介入或窗口失焦取消当次预览。触控栏提供暂停和倍速、取消、旋转、优先级、覆盖层、精确施工及设置。科研和星图使用自己的手势范围，列表滑动和按钮点击在各自界面中处理。

设置支持触控总开关、工具栏、左右手偏移、手势阈值、缩放灵敏度和诊断。键鼠恢复快捷键为左 Ctrl + 左 Shift + F8。

## 构建和安装

使用 Windows PowerShell 7、Roslyn `csc.exe` 及游戏构建 766087 的 Managed 目录。运行：

```powershell
pwsh -File ./build.ps1 -GameManaged '<Steam game>/OxygenNotIncluded_Data/Managed' -Compiler '<Roslyn>/csc.exe' -OutputDirectory ./build/delivery-test
```

输出安装 ZIP 和 SHA-256 文件。解压合并 `mods` 到《缺氧》的文档目录。启用本 Mod 前，在游戏内停用 Touch Optimization。安装方法见 [使用说明](docs/install.txt)。

基线为 Windows 64 位、游戏构建 766087 及 Oni Moono 2026.12.03.02。编译和离线回归与真机原生触控、远程触控验收分别记录。
