# 殖民地触控创意工坊发布

## 更新现有条目

在 Uploader 选中「殖民地触控」条目 `3850627680`，点 **Edit**。勾 **Update Data**，选择新版上传目录中的 `content` 文件夹，再点 **Publish!**。更新功能只需要上传数据。如果也要更新页面介绍，可勾 **Update Details** 并粘贴新版介绍。发布后可在现有条目页的 **Change Notes** 填写改动说明。

## 创建首个条目

在 Steam 库的「工具」里打开 **Oxygen Not Included Uploader**，点 **Add**。这里的字段与之前发布的间歇泉 Mod 一样。发布后保留新条目的 ID，今后通过 **Edit** 更新同一条目。参考 [Klei 的模组元数据指南](https://kleiforums.com/forums/topic/158363-setting-up-mod_infoyaml-and-archived_versions/)。

| Uploader 字段 | 选项 |
|---|---|
| Update Data | 选择 `content` 文件夹 |
| Update Preview Image | 选择 `content` 同级的 `preview.jpg` |
| Update Details → Name | 粘贴 `title.txt` |
| Update Details → Description | 粘贴 `description.bbcode.txt` 全文 |
| Mod Type | 勾选 `new features` 和 `ui` |
| DLC Compatibility | 先勾选已使用的 `Spaced Out!` |

选择好以后点 **Publish!**。首次上传时，Steam 可能提示接受创意工坊协议。上传后在 Steam 条目页可以检查可见性和填写改动说明。参考 [Steamworks 创意工坊指南](https://partner.steamgames.com/doc/features/workshop/implementation)。

自己订阅测试时，先停用本地版「殖民地触控」和旧 ONI Touch Optimization，再启用新订阅的条目。进存档试单指、双指，以及把悬浮栏缩小和移动。退出再进一次可以检查设置是否保留。

## 打包说明

从通过校验的便携 ZIP 提取 DLL、`mod.yaml`、`mod_info.yaml`、`LICENSE.txt` 和 `SOURCE-LICENSE.txt` 到 `content` 根目录，保留字节和静态 ID `OniTouchControls`。在 `content` 附一份订阅版使用说明。封面与条目资料放在 `content` 外。Uploader 的 DLC 标签记录已用过的模式，运行时清单未声明 DLC 依赖。

封面由内置 ImageGen 生成，归档为 [preview.jpg](../workshop/preview.jpg)。

> Square Steam Workshop cover art for an independently built Oxygen Not Included touch-controls mod. Create original science-fiction editorial illustration. Deep slate and cyan color palette with warm amber glints. Main visual: a clearly readable pair of fingertips gently pinching a bright cyan holographic map with simplified terraced underground corridors, subtle oxygen bubbles and machinery silhouettes. Strong graphic silhouette with restrained detail, crisp dark space, polished and friendly. Compose centered with all important content well inside the square; top quarter reserved for a large highly readable Simplified Chinese title spelled exactly 殖民地触控, with one understated English line beneath spelled exactly ONI TOUCH CONTROLS. Make text readable at Steam tile size. No other text, no watermark, no company logo, no recognizable game characters, no imitation of the game's exact interface, no screenshots. Original promotional art.
