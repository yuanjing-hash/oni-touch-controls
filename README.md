# 殖民地触控 | ONI Touch Controls

《缺氧》的独立 Windows 触控模组，优先适配 Oni Moono。游戏窗口接收的标准触点来自本机触屏或支持透传的远控端。一根触点支持点按和拖动，两根独立触点才能使用捏合。

## 操作

在地图上点按选择，单指拖动镜头，双指平移或捏合缩放。长按有多个目标的位置可选中想要的对象。选好施工工具后，拖动预览范围，抬手提交，加入第二指可取消当次预览。

点一下悬浮的「触控设置」打开设置，按住同一个按钮拖动可移动整组控件。「悬浮控件大小」可以调节按钮和工具栏的尺寸，「悬浮控件位置」可重置摆放位置。

完整的手势、工具栏、设置和恢复方法见 [中文使用指南](docs/install.txt)，安装 ZIP 也附带一份。

## 构建和安装

使用 Windows PowerShell 7、Roslyn `csc.exe` 及游戏构建 766087 的 Managed 目录。运行：

```powershell
pwsh -File ./build.ps1 -GameManaged '<Steam game>/OxygenNotIncluded_Data/Managed' -Compiler '<Roslyn>/csc.exe' -OutputDirectory ./build/delivery-test
```

输出安装 ZIP 和 SHA-256 文件。解压合并 `mods` 到《缺氧》的文档目录。启用本 Mod 前，在游戏内停用 Touch Optimization。安装方法见 [使用说明](docs/install.txt)。

基线为 Windows 64 位、游戏构建 766087 及 Oni Moono 2026.12.03.02。编译和离线回归与真机原生触控、远程触控验收分别记录。

创意工坊的打包方式、标签和订阅验证步骤见 [发布说明](docs/workshop.md)。
