# 第三方组件与引用声明 / Third-Party Notices

本项目在原项目的基础上扩展而来，并使用了若干第三方开源组件。
下面逐项列出**引用了什么、来自哪里、以什么方式使用、遵循什么许可**。

---

## 1. 原项目（本项目的基础）

**抖音 PC 版 —— 强制最高画质**

| 项 | 内容 |
|---|---|
| 仓库 | <https://github.com/GUAPIXIA/Douyin_Mandatory_maximum_graphics_quality> |
| 作者 | GUAPIXIA |
| 许可 | MIT（见其仓库 LICENSE） |
| 引用方式 | **派生开发**：画质强制方案、注入点定位、版本指纹机制、GUI 与 CLI 骨架均来自该项目，在其基础上继续开发 |

继承自该项目的部分：

- `injector/payload.js` —— 画质强制器（sessionStorage `MANUAL_SWITCH` 的写入与看护逻辑）
- `tools/patch-preload.js` —— preload 注入实现
- `douyin-quality.ps1`、`douyin-quality-gui.ps1`、`gui.xaml` —— 命令行与 PowerShell 图形界面
- `versions.json` —— 抖音版本兼容性清单的结构与 8.7.0 指纹
- `exe-src/` 的 WPF 单文件 EXE 骨架
- README / CHANGELOG 的项目结构与说明风格

在这些基础上**新增**的功能（见 [CHANGELOG.md](CHANGELOG.md)）：
结束抖音进程、抖音优化脚本集成、GM 兼容层、左侧栏设置入口、
注入内容三选一、上传脚本更新、preload 延迟注入修复。

按 MIT 许可要求，原项目的版权与许可声明予以保留。

---

## 2. 「抖音优化」用户脚本

**WhiteSevs/TamperMonkeyScript —— 抖音优化**

| 项 | 内容 |
|---|---|
| 仓库 | <https://github.com/WhiteSevs/TamperMonkeyScript> |
| 作者 | WhiteSevs |
| 脚本名 | 抖音优化（`@name`） |
| 使用的版本 | 上游 `2026.10.23`；本仓库本地改动版标记为 `2026.12.24`（便于软件界面区分内置脚本版本） |
| 许可 | **GPL-3.0-only**（脚本头部 `@license`） |
| 引用方式 | **内嵌 + 本地小改动**：以上游原文为基础，仅含下文「本地改动」表格列出的几处，通过 GM 兼容层运行 |

文件位置：

- `injector/vendor/douyin-optimize.js` —— 上游脚本原文 + 下文列出的本地改动
- `injector/userscript.bundle.js` —— 由 `tools/build-userscript.js` 生成的打包产物
  （GM 兼容层 + 依赖库 + 上面那份脚本）

**本地改动（相对上游 `2026.10.23`）**

| 位置 | 改动 | 原因 |
|---|---|---|
| `autoHideBottomControls()` 的 `info` / `controls` 选择器列表（`injector/vendor/douyin-optimize.js`） | 两组各加入 `.xgplayer-recommend-tag` | 底部左侧「共 xx 人推荐」是播放器的独立浮层，不在 `xg-controls.xgplayer-controls` / `.douyin-player-controls` 容器里，上游自动隐藏的选择器漏了它，导致标签常驻 |
| `supportVideoDownloader()` 的 `showParseInfoDialog()`（`injector/vendor/douyin-optimize.js`） | 解析页面改为直接弹出视频分辨率/图片/音乐下载选项；点击下载立即关闭弹窗；自动尝试备用地址；下载期间在视频画面显示小进度条 | 简化下载流程，并且下载后不再需要手动关闭解析页 |
| 解析下载设置（`injector/vendor/douyin-optimize.js`） | 新增「默认下载路径」输入项（键 `dy-video-parseVideo-downloadDir`） | 允许指定视频/图片/音乐的保存目录，留空时使用系统下载目录 |

**重要：GPL-3.0**

该脚本以 GPL-3.0-only 授权。当它与本项目一起打包进 `userscript.bundle.js`
或内嵌进 `抖音画质助手.exe` 时，**该打包产物属于 GPL-3.0 的组合作品**，
分发时必须同时提供完整对应源码并保留 GPL-3.0 许可。

本项目仓库本身就是公开的，包含该组合所需的全部源码，满足这一要求。
如果你要再分发 `dist/` 下的可执行文件，请一并保留本文件与 LICENSE。

**不想承担 GPL 义务？** 界面「注入内容」选 **② 只装最高画质**，
或用 `tools/build-userscript.js --src none` 的方式构建不含脚本的版本，
此时产物只包含 MIT 许可的原创代码。

---

## 3. 用户脚本依赖的 UMD 库

「抖音优化」脚本原本通过 `@require` 从 CDN 加载下列库。客户端里没有油猴，
所以本项目把它们落到 `injector/vendor/` 并一起打包。**版本与脚本头部
`@require` 中标注的一致**；其中 `pops` 与 `qmsg` 含下表的本地小改动（均与原生全屏下弹窗不可见有关）。

| 库 | 版本 | 许可 | 上游 |
|---|---|---|---|
| `@whitesev/utils` | 2.15.2 | MIT | <https://www.npmjs.com/package/@whitesev/utils> |
| `@whitesev/domutils` | 2.0.12 | MIT | <https://www.npmjs.com/package/@whitesev/domutils> |
| `@whitesev/pops` | 4.2.10 | MIT | <https://www.npmjs.com/package/@whitesev/pops> |
| `qmsg` | 1.7.3 | MIT | <https://www.npmjs.com/package/qmsg> |

**UMD 库本地改动**

| 文件 / 位置 | 改动 | 原因 |
|---|---|---|
| `injector/vendor/pops.umd.js` `popsDOMUtils.appendBody()` | 存在 `document.fullscreenElement` 时把弹窗节点挂进全屏元素而不是 `document.body` | HTML5 原生全屏只渲染 fullscreenElement 子树，挂 body 的解析弹窗/设置面板在全屏下不可见 |
| `injector/vendor/qmsg.umd.js` 默认配置与根容器查找 | 默认父节点优先取 `document.fullscreenElement`，并在当前父节点下复用 `.qmsg-shadow-container` | 全屏下的成功/失败提示需要挂进全屏元素才能显示 |

对应文件：`injector/vendor/utils.umd.js`、`domutils.umd.js`、`pops.umd.js`、`qmsg.umd.js`

重新获取：`pwsh -File tools/fetch-vendor.ps1`

---

## 4. 运行环境依赖（不随项目分发）

| 组件 | 用途 | 说明 |
|---|---|---|
| 抖音 PC 客户端 | 目标程序 | 本项目**不包含**其任何文件；用户自行安装 |
| .NET Framework 4.8（WPF） | EXE 运行环境 | Windows 自带 / 系统更新提供 |
| Node.js | 构建脚本与注入文件生成 | 仅开发时需要，最终用户无需安装 |

---

## 5. 免责声明

- 本项目仅出于**互操作性**目的，修改用户自己电脑上安装的客户端中的一个文件
  （`resources\app.asar.unpacked\preload.js`），不涉及绕过付费、破解或内容盗取。
- 不包含、不转发任何来自抖音 / 字节跳动的版权文件或数据。
- 使用风险自负；随时可用界面「② 还原官方原版」恢复。

---

## 引用一览（简表）

| 项目 | 作者 | 许可 | 关系 |
|---|---|---|---|
| [Douyin_Mandatory_maximum_graphics_quality](https://github.com/GUAPIXIA/Douyin_Mandatory_maximum_graphics_quality) | GUAPIXIA | MIT | 原项目，本项目在其基础上派生开发 |
| [TamperMonkeyScript](https://github.com/WhiteSevs/TamperMonkeyScript)（抖音优化） | WhiteSevs | GPL-3.0-only | 原样内嵌并集成到客户端 |
| [@whitesev/utils](https://www.npmjs.com/package/@whitesev/utils) | WhiteSevs | MIT | 用户脚本依赖，原样打包 |
| [@whitesev/domutils](https://www.npmjs.com/package/@whitesev/domutils) | WhiteSevs | MIT | 用户脚本依赖，原样打包 |
| [@whitesev/pops](https://www.npmjs.com/package/@whitesev/pops) | WhiteSevs | MIT | 用户脚本依赖，原样打包 |
| [qmsg](https://www.npmjs.com/package/qmsg) | WhiteSevs | MIT | 用户脚本依赖，原样打包 |
