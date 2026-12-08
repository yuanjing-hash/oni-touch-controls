# 殖民地触控 | ONI Touch Controls

《缺氧》的独立 Windows 触控模组，优先适配 Oni Moono。游戏窗口接收的标准触点来自本机触屏或支持透传的远控端。一根触点支持点按和拖动，两根独立触点才能使用捏合。

## 操作

在地图上点按选择，单指拖动镜头，双指平移或捏合缩放。长按有多个目标的位置可选中想要的对象。选好建筑后，手指点按或拖动来摆预览，再点「放置」提交。建造时出现的触控小栏也可以直接退出建造。挖掘等其他工具仍用抬手提交。

鼠标和触屏可以交替使用。工具栏和触控设置均显示精确施工的开关状态。

点一下悬浮的「触控 +」展开工具栏，再点「设置」可调节大小和重置位置。按住悬浮入口拖动可移动整组控件。关闭游戏内工具栏时，悬浮入口仍可直接打开触控设置。

完整的手势、工具栏、设置和恢复方法见 [中文使用指南](docs/install.txt)，安装 ZIP 也附带一份。

## 构建和安装

使用 Windows PowerShell 7、Roslyn `csc.exe` 及游戏构建 766087 的 Managed 目录。运行：

```powershell
pwsh -File ./build.ps1 -GameManaged '<Steam game>/OxygenNotIncluded_Data/Managed' -Compiler '<Roslyn>/csc.exe' -OutputDirectory ./build/delivery-test
```

输出安装 ZIP 和 SHA-256 文件。解压合并 `mods` 到《缺氧》的文档目录。启用本 Mod 前，在游戏内停用 Touch Optimization。安装方法见 [使用说明](docs/install.txt)。

基线为 Windows 64 位、游戏构建 766087 及 Oni Moono 2026.12.03.02。编译和离线回归与真机原生触控、远程触控验收分别记录。

创意工坊的打包方式、标签和订阅验证步骤见 [发布说明](docs/workshop.md)。

## 代码许可证 / Source code license

原创模组代码使用 **MPL-2.0**，包括已发布的 v0.1.8。工坊封面按其适用的权利处理。

The original mod code is licensed under **MPL-2.0**, including the code in the published v0.1.8. The Workshop cover has separate applicable rights.

[许可证 / License](LICENSE) · [授权范围与对应源码 / License scope and corresponding source](SOURCE-LICENSE.txt)
