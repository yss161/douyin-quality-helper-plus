# 更新日志

本项目版本号规则：`主版本.次版本.修订号`
- **主版本**：注入方式或兼容性策略发生不兼容变化
- **次版本**：新增功能（GUI、版本检查等）
- **修订号**：修 bug、调整文案

工具版本号记录在 [versions.json](versions.json) 的 `tool.version`，界面与 `-Action version` 都会显示。

---

## [2.3.2] - 2026-12-27

**调整：下载进度条移到右下角**

- 下载进度条改为固定在右下角，与下载弹窗、下载通知位置保持一致；全屏时同样挂载在 fullscreenElement 上正常显示。
- 右下角进度条、下载弹窗和通知整体上移到播放器底部控制栏上方（距底部 64px），不遮挡清屏、倍速、音量、全屏等底部组件。
- 下载完成或失败后进度条立即收起，由右下角通知条接管，避免两者重叠；用户脚本版本更新为 `2026.12.27.1`。

## [2.3.1] - 2026-12-26

**优化：下载弹窗与下载通知改为深色右下角样式**

- 下载分辨率弹窗改为深色主题，固定显示在右下角（不再全屏遮罩），高度随分辨率数量自适应，选项按钮同步深色样式。
- 下载成功/失败/解析失败等下载相关通知统一改为深色通知条，固定在右下角；成功通知保留「打开下载目录」按钮。
- 通知弹窗右上角新增关闭按钮，可提前关闭；默认 6 秒后自动关闭，鼠标悬停时暂停倒计时。
- 修复通知自定义类名包含空格导致成功通知无法显示的问题；用户脚本版本更新为 `2026.12.26.3`。

## [2.3.0] - 2026-12-26

**新增：权限不足自动提权 + 一键获取抖音位置**

- 「抖音位置」旁新增「一键获取位置」按钮：自动扫描进程、常见安装路径、注册表与各磁盘，找到可用安装目录后自动填入并记住。
- 修改抖音目录文件遇到权限不足时自动通过 UAC 提权重启自身，并携带 `--elevated-action` / `--root` 继续刚才的操作，无需手动右键以管理员身份运行。

**新增：自动进入真全屏（视频 / 直播）**

- 启动后等待视频真正开始播放并稳定，再模拟点击页面原生全屏按钮，进入真全屏（任务栏自动隐藏）；直播和视频均适用。
- 使用 userGesture 桥接 + 播放器实例注册表（`__DY_PLAYER_REGISTRY__`）提高原生全屏点击成功率；支持全屏内切换视频/直播后保持真全屏。
- 主动退出（Esc / 点击退出全屏按钮）有冷却保护，不会自动重进；页面切换或短暂 DOM 变化中断时会自动重试。

**修复：首个视频底部「清晰度」按钮空白 / 选项消失**

- 根因：抖音 8.8.1 首个快速起播播放器的 `curDefinition` 仍为 `null`，当 `MANUAL_SWITCH.gearClarity` 不是 `'0'`（智能）时，抖音清晰度组件 `syncSelectText` 读取 `curDefinition.definition` 抛出 `TypeError`，导致清晰度按钮 React 子树被卸载成空白。
- 修复：活动播放器未就绪时保持 `gearType` 为最高档（4K 默认 `-2`，HDR `-3`，2K 降级 `-1`），`gearClarity` 暂写安全值 `'0'`；播放器获得 `curDefinition` 后自动恢复真实档位并触发 `UpdateSyncText` 刷新按钮文字。250ms 巡检会在切回首个视频时及时降回安全值，避免再次空白。
- 视频实际清晰度仍按该视频可用最高档播放（首视频显示「智能」但流为最高可用档）；用户脚本 `@version` 更新为 `2026.12.26.2`，payload 更新为 `v0.5.0`。

**新增：下载图标深色适配、下载成功一键打开目录**

- 视频下载/解析按钮的图标随主题适配深色背景；下载成功提示框新增「打开文件所在目录」按钮，直接定位到下载目录。

**新增：视频下载流程重构（分辨率直选 + 默认下载路径 + 画面进度条 + 全屏弹窗修复）**

- 解析弹窗简化：点击视频「解析/下载」不再展示完整的作者、文案、长链接信息页，直接弹出可用分辨率列表
  （按清晰度从高到低排序，显示分辨率/帧率、H.265、格式、大小；图文作品的图片与音乐也保留一键下载入口）。
- 默认下载路径：设置 → 解析下载 新增「默认下载路径」（`dy-video-parseVideo-downloadDir`），留空时保存到系统下载目录；
  目录不存在会自动创建，重名文件自动追加 ` (1)`、` (2)`。
- 下载交互：点击任意分辨率后立即关闭下载弹窗并开始下载；主地址失败时自动尝试备用地址。
- 画面进度条：下载期间在视频画面下方居中显示小型进度条（文件名、百分比/已下载大小、进度条），完成或失败后自动消失。
- 全屏修复：HTML5 原生全屏下弹窗/提示改为挂载到 `document.fullscreenElement`（`pops.umd.js`、`qmsg.umd.js`），
  解决全屏时点击解析无弹窗的问题。
- 底层：`userscript-loader.js` 新增 `window.__DY_NATIVE_DOWNLOAD__` 原生流式下载桥（Node `http/https` + `fs`，
  支持自定义目录、302 跟随、真实进度回调、取消、临时文件原子重命名），`dy-host.js` 的 `GM_download` 优先走该桥，
  找不到时仍回退到 `<a download>` 点击。
- 版本号：本地改动版用户脚本 `@version` 与 `GM_info.script.version` 更新为 `2026.12.24`，软件「脚本」一栏可显示新版本
  （此前仍显示上游 `2026.10.23`，虽然 bundle 时间戳已更新但界面看不出改动）。
- 重新构建：`node tools/build-userscript.js`（bundle 版本 `20261224050604`），
  `node tools/patch-preload.js` 重新生成注入版 `preload.js`。

**修复：自动隐藏控件不彻底，底部「共 xx 人推荐」标签残留**

- 现象：开启「自动隐藏控件」后，视频左下角的「共 206 人推荐 ›」悬浮标签仍然常驻，不随其它控件一起隐藏。
- 原因：该标签是播放器独立浮层 `.xgplayer-recommend-tag`，并不在 `xg-controls.xgplayer-controls`
  或 `.douyin-player-controls` 容器内。上游只在「屏蔽视频信息」里顺带屏蔽了它，
  自动隐藏的选择器列表里漏了这一项。
- 修复：`autoHideBottomControls()` 的「视频信息」与「视频控件」两组选择器各加入
  `.xgplayer-recommend-tag`，任意一种自动隐藏模式下它都会跟随隐藏；鼠标移入时仍会显示。
- 影响：`injector/vendor/douyin-optimize.js` 首次出现本地改动（已记入 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)），
  重新执行 `node tools/build-userscript.js` 生成 bundle（bundle 版本 `20261115084422`）。
- 顺带修正：「视频信息 / 视频控件」两个分支的返回值原来把样式元素嵌在数组里，
  而 `execMenu` 的结果只做一层展开，嵌套的 `<style>` 与销毁函数会被丢掉；现在统一返回扁平数组。

---

## [2.2.0] - 2026-11-08

**新增：禁止抖音自动更新**

抖音每次升级都会换一个版本号目录（8.7.0 → 8.8.0），新版目录里的 `preload.js`
是官方原版，我们打的画质补丁会一起消失。禁止自动更新就能保住补丁。

### 原理

抖音桌面版每次启动会读安装根目录的 `launcher_config.json`，
依据 `need_update` 决定要不要检查/安装新版本；同时
`installer_path` / `mid_path` / `new_mid_path` / `new_path` 记录了已下载或待安装的更新包。

所以「禁止自动更新」要做三件事：

| 步 | 动作 |
|---|---|
| 1 | `need_update` 改成 `false` |
| 2 | 清空那四个包路径字段（否则已下载的包仍可能被装上） |
| 3 | 把文件设为**只读**，防止抖音或 guard 进程改回去 |

只改 `need_update` 不设只读是不够的 —— 抖音下次启动可能直接改回来。

### 界面

「抖音位置」下方新增卡片，实时显示四种状态：

| 状态 | 显示 |
|---|---|
| 已禁止 | 绿色「已禁止自动更新（need_update=false 且文件只读）」+「恢复自动更新」 |
| 半吊子 | 橙色「need_update 已是 false，但文件没设只读，抖音可能改回去」 |
| 允许更新 | 灰色「允许自动更新」+「禁止自动更新」 |
| 有更新包 | 黄色提示条：「抖音已经下载好更新包，下次启动可能会直接装上」 |

「半吊子状态」是专门加的 —— 手工改过配置但忘了设只读的人非常多，
这时抖音随时能改回去，光看 need_update 会以为已经生效。

### 命令行

```
--autoupdate status  [--root DIR]    查看状态
--autoupdate disable [--root DIR]    禁止自动更新
--autoupdate enable  [--root DIR]    恢复自动更新
```

不给 `--root` 时用 GUI 记住的目录。

### 安全措施

- 第一次禁止时把原始配置备份到 `backup/launcher_config.json.orig`
- 写之前自动去掉只读，写完再设回去（否则写不进去）
- 写完立即复核，复核不通过如实报错，不假装成功
- 出错不破坏文件：解析失败时直接返回原因，不动原文件

### 关于「Windows 应用商店」那条路

有些教程提到在 Windows 应用商店关闭「静默安装更新包」。那是**系统级**设置，
会影响所有商店应用，本工具不去改它。桌面安装版（本工具的目标）用不上那条，
改 `launcher_config.json` 才是对应做法。

### 验证（11 项自检全通过）

| 项 | 结果 |
|---|---|
| 读取 need_update | ✅ |
| 识别待安装包 | ✅ |
| disable 成功且复核通过 | ✅ |
| need_update 变 false | ✅ |
| 文件变只读 | ✅ |
| 待安装记录被清空 | ✅ |
| 其它字段（app_name / cur_path）保留 | ✅ |
| enable 恢复成功 | ✅ |
| 只读属性被移除 | ✅ |
| 配置缺失时不崩 | ✅ |
| root 为 null 时不崩 | ✅ |

---

## [2.1.0] - 2026-10-28

**移除礼物栏精简功能**

礼物栏精简在 2.0.0 ~ 2.0.6 之间迭代了 6 个版本仍未在真机生效，
每轮都要靠用户截图 + 日志反馈来定位，成本过高，决定整体移除。

### 为什么放弃

抖音直播页的礼物栏一直在变，且越来越难定位：

| 尝试 | 结果 |
|---|---|
| 按 class `.gitBarOptimizeEnabled` 定位 | 类名哈希化，且在新版已不存在 |
| 按文本特征（含「钻」）定位 | 只命中顶栏的「充钻石」，礼物名一个扫不到 |
| 按兄弟节点结构定位 | 「更多」是兄弟节点，判定条件永远不成立 |
| 遍历 Shadow DOM | `roots=1`，拿不到 shadow root |
| 几何定位（底部一排等宽方块） | 服务端渲染，采样不到 |
| hook `attachShadow` | 仍未解决真机问题 |

根本矛盾：**礼物栏的 DOM 结构没有稳定特征**，每次抖音改版都要重新逆向。
相比之下，「强制最高画质」和「复制链接」都有稳定的判断依据，所以保留。

### 移除范围

| 项 | 处理 |
|---|---|
| `injector/live-gift-hide.js` | 删除 |
| `tools/build-userscript.js` 的 parts | 移除 `live-gift-hide` 项（8 → 7 parts） |
| `tools/pack-scripts.ps1` 的脚本清单 | 移除 `1-gift-hide.js`，其余编号前移 |
| README 的「精简直播间礼物栏」章节 | 删除 |
| Release v2.0.1 ~ v2.0.6 | 删除（均为礼物修复版本） |
| Release v2.0.0 的脚本附件 | 移除 `1-gift-hide.js` |

### 保留

- **强制最高画质**：`injector/payload.js`
- **复制链接优化**：`injector/live-share-clean.js`
- **抖音优化脚本**（第三方）：`injector/vendor/douyin-optimize.js`
- **GM 兼容层**：`injector/dy-host.js`
- **自动更新检测**：`exe-src/UpdateChecker.cs`

### 现在的纯 JS 脚本清单

| 文件 | 作用 |
|---|---|
| `1-share-link-clean.js` | 直播间复制链接去追踪参数 |
| `2-quality-force.js` | 视频页强制最高画质 |
| `3-gm-host.js` | GM 兼容层 |

---

## [2.0.6] - 2026-10-28

**礼物栏精简：hook attachShadow 捕获 closed shadow root**

2.0.5 的日志给出了决定性证据：

```
[dy-live-gift] 诊断：roots=1  含钻节点=16
  最短若干：3:"充钻石" | 11:"充钻石壁纸通知消息投稿" | 13:"搜索充钻石壁纸通知消息投稿" | ...
```

两个事实：

1. `roots=1` —— 只扫到了顶层 document，没有拿到任何 shadow root
2. 含钻节点全是顶栏的「充钻石」，**礼物名（Thuglife / 小心心 / 棒棒糖）一个都没出现**

礼物栏确实不在当前能访问的 DOM 里。

### 根因：closed shadow root

上游脚本用的是这个选择器：

```css
div[data-e2e="living-container"] >div> div:has(>pace-island>.gitBarOptimizeEnabled)
```

`pace-island` 是自定义元素，礼物栏装在它的 shadow root 里。
如果这个 shadow root 是以 `mode: 'closed'` 创建的，那么：

- `el.shadowRoot` 返回 **null**
- `querySelectorAll` 穿不进去

这就是为什么扫不到。

### 改法：hook `Element.prototype.attachShadow`

**唯一可靠的办法**是在 shadow root 被创建的那一刻抢下引用 ——
无论 `open` 还是 `closed`，hook 都能拿到返回值：

```js
var orig = Element.prototype.attachShadow;
Element.prototype.attachShadow = function (init) {
  var sr = orig.apply(this, arguments);
  shadowRoots.push(sr);   // closed 也能拿到
  return sr;
};
```

必须在页面渲染前装上 —— 脚本在 preload 阶段执行，正好赶在前面。
已建好的 open shadow root 由 `seedOpenShadowRoots()` 兜底补收。

### 验证

模拟 `mode: 'closed'` 的 shadow root，对比修复前后：

| | roots | 含钻节点 | 结果 |
|---|---|---|---|
| 修复前 | 1 | 0（只有顶栏误命中） | 隐藏 0 个 |
| 修复后 | **2** | **24** | 隐藏 12 个 ✅ |

open 模式同样通过。其余回归：上游选择器层 3 项全通过。

### 诊断增强

`dump` 现在会打印 `pace-island` 的 shadow 状态：

```
roots=2
pace-island=1
  [0] shadowRoot=null textLen=0 tag=PACE-ISLAND   <- closed，只能靠 hook
gitBarOptimizeEnabled=1
含钻=24 最短: 2:"1钻" | 3:"99钻" | ...
```

`shadowRoot=null` 但 `含钻>0` 就说明 hook 抓成功了。

---

## [2.0.5] - 2026-10-28

**礼物栏精简：改为「文本 + 几何」双层定位**

2.0.4 的日志给出了决定性证据：

```
[dy-live-gift] 已启动（首轮隐藏 0 个）  [roots=1 礼物节点=16 最大父级=1
  样例=搜索充钻石壁纸通知消息投稿|搜索充钻石壁纸通知消息投稿|...]
```

两个关键信息：

1. **`roots=1`** → 根本没有 shadow root，问题不在 Shadow DOM
2. **样例全是「搜索充钻石壁纸通知消息投稿」** → 我匹配到了**顶栏的「充钻石」三个字**，
   那 16 个「礼物节点」全是页面外壳，真礼物一个没命中

### 三处修正

**① 收紧礼物判定**

原先「文本含钻」就匹配，太松。改成必须匹配 `数字+钻`：

```js
var PRICE_RE = /\d+\s*钻/;
```

并且价格出现次数必须只有 1（多个价格说明是大容器，不是单个礼物）。

**② 新增几何层兜底**

礼物栏有个稳定的视觉特征：**固定在视口底部、一排等宽小方块**。
于是沿底部横向采样 `elementsFromPoint`，找「子项 ≥6 且尺寸相近、top 对齐」的容器。
这一层完全不依赖文本或 class，即使价格文案变了也能用。

**③ 支持 iframe**

客户端可能把直播内容放在同源 iframe 里，`document.querySelectorAll` 看不到。
`collectRoots()` 现在会递归遍历 `document` + 同源 iframe + 层层 shadow root。

### 隐藏规则

只动礼物列表自己的子项，兄弟节点一律保留：

| 元素 | 处理 |
|---|---|
| 带 `数字+钻` 的礼物项 | 隐藏 |
| 「更多」 | 保留 |
| 钻石（`.giftRechargeContaner`） | 保留 |
| 「游戏」「商城」等入口 | 保留 |

几何层确认过的容器用「trusted」模式：该排剩下的全藏（因为已确认是礼物栏）。

### 诊断增强

首轮没隐藏到东西时，自动打印含「钻」节点的真实文本（按长度排序，短的更像礼物项）：

```
[dy-live-gift] 诊断：roots=1  含钻节点=1  最短若干：7:"充钻石"
```

日志头部也区分了两层的战果：`[roots=1 文本层=12 几何层=0]`。

### 验证（7 项全通过）

| 场景 | 结果 |
|---|---|
| 有价格文本 → 文本层隐藏 12 个 | ✅ |
| 「更多」/ 钻石 / 「游戏」保留 | ✅ |
| 无价格文本 → 几何层隐藏 12 个 | ✅ |
| 几何层下「更多」/ 钻石仍保留 | ✅ |

---

## [2.0.4] - 2026-10-28

**修复：礼物栏精简仍不生效（礼物栏在 Shadow DOM 里）**

2.0.3 之后日志变成：

```
[dy-live-gift] 已启动（首轮隐藏 0 个）  当前 URL=https://live.douyin.com/?from_nav=1
```

模块在直播页正确启动了，但一个礼物都没扫到。

### 根因：Shadow DOM

抖音直播页大量使用 Web Components（`pace-island` 等自定义元素），礼物栏在 **shadow root** 里。
`document.querySelectorAll` **穿不透 shadow 边界**，所以扫不到任何礼物节点。

这也解释了为什么离线测试全过、真机却 0 —— 测试里是普通 DOM，真实页面是 shadow DOM。

### 改法

1. **递归收集所有根**：`document` + 层层 `shadowRoot`（深度上限 6，预算 6000 节点防卡）
2. 在每个根里扫礼物项，按「父级」聚合计数，取子项最多的父级作为礼物列表
3. 只隐藏该列表自己的子项，兄弟节点（更多 / 钻石 / 游戏）不碰
4. 放宽礼物项文本上限：16 → 30 字（「送你糖果299钻」这类）

### 新增诊断

日志现在会打印扫描统计：

```
[dy-live-gift] 已启动（首轮隐藏 12 个）  [roots=2 礼物节点=24 最大父级=12 样例=...]
```

也可以在控制台执行：

```js
window.__DY_LIVE_GIFT_DUMP__()
// { roots: 2, giftNodes: 24, bestParentCount: 12, samples: [...], hiddenNow: 12 }
```

这几个数字能直接告出卡在哪一步：

| 现象 | 含义 |
|---|---|
| `roots=1` 且 `礼物节点=0` | 还是没穿进 shadow root |
| `礼物节点>0` 但 `最大父级=0` | 判定条件不对 |
| `最大父级≥2` 但隐藏 0 个 | 隐藏动作没执行 |

### 顺带修掉一个隐蔽 bug

父级聚合原先用 `el.__dyGiftKey` 缓存在元素上，但每次扫描都会新建索引表，
导致第二次以后 `key` 还在、索引查不到，计数恒为 0。改为平行数组查找。

### 验证（6 项全通过）

| 项 | 结果 |
|---|---|
| 模块已启动 | ✅ |
| 能穿透 Shadow DOM 找到礼物 | ✅ |
| 实际隐藏 12 个 | ✅ |
| 「更多」可见 | ✅ |
| 钻石可见 | ✅ |
| 诊断函数可用（`bestParentCount=12`） | ✅ |

---

## [2.0.3] - 2026-10-28

**修复：礼物栏精简仍然不生效（定位逻辑用错了层级）**

日志已经暴露了问题：模块跑起来了，但首轮隐藏 0 个。

```
[dy-live-gift] 已启动（首轮隐藏 0 个）  当前 URL=https://live.douyin.com/preload-living
```

### 根因：把兄弟节点当成了子节点

2.0.2 的判定条件是「某个容器的子项里，既有至少 2 个带价礼物，又有『更多』」。
但真实结构里「更多」是礼物列表的**兄弟**，不是子节点：

```
row
 ├─ list        <- 12 个礼物项，直接子项全是带价的
 │    ├─ item(99钻)
 │    ├─ item(1钻)
 │    └─ ... 共 12 个
 ├─ more        <- 「更多 >」，是 list 的兄弟
 ├─ diamond     <- 钻石，也是兄弟
 └─ game        <- 「游戏 >」，也是兄弟
```

于是两个方向都不命中：

| 考察的节点 | 带价子项 | 有「更多」 | 结果 |
|---|---|---|---|
| `list` | 12 | ✗（更多在兄弟上） | 不命中 |
| `row` | 0（list 整块文本超长，不算带价项） | ✓ | 不命中 |

### 改法

不再要求「同一容器内既有礼物又有更多」，改成两步：

1. **找礼物列表容器**：扫所有 `div/ul/li`，取「直接子项里带价个数最多」的那个（至少 2 个）
2. **只隐藏它自己的子项**，兄弟节点一律不碰

因为「更多」「钻石」「游戏」都是 list 的兄弟，天然不会被误伤。

### 验证（15 项全通过）

按截图里的真实结构（12 个礼物 + 更多 + 钻石 + 游戏）测试：

| 项 | 结果 |
|---|---|
| 找到礼物列表 | ✅ |
| 隐藏 12 个礼物 | ✅ |
| 「更多」未被隐藏 | ✅ |
| 钻石未被隐藏 | ✅ |
| 「游戏」未被隐藏 | ✅ |
| `row` 未被隐藏 | ✅ |
| 空页面 / 只有 1 个礼物时不动 | ✅ |

端到端跑真实模块文件，日志正确输出 `已隐藏 12 个礼物图标`。

---

## [2.0.2] - 2026-10-28

**复制链接：改为「保留有效信息、去掉无用参数」的通用规则**

v2.0.1 的实现太粗暴——非直播页会砍掉**全部**查询参数，会误伤一种真实情况：

```
https://www.douyin.com/discover?modal_id=73xxxx
                    ↑ 路径只有 /discover，视频 id 全在 modal_id 上
```

砍掉 `modal_id` 后链接就指不到具体作品了。所以要区分「有效信息」和「无用参数」。

### 三类参数

| 类别 | 处理 | 例子 |
|---|---|---|
| 有效信息 | **保留** | `modal_id` `vid` `aweme_id` `item_ids` `room_id` `sec_uid` `type` |
| 追踪统计 | **删除** | `enter_from` `enter_method` `action_type` `from` `share_token` `author_id` `iid` `timestamp` 等 |
| 未知参数 | 路径已唯一确定内容时删，否则**保守保留** | — |

「保守保留」是为了不误伤以后新出现的功能参数。

### 直播间：一律收敛到最简形式

任意直播间、任意参数组合，都只留 `https://live.douyin.com/<房间号>`：

```
https://live.douyin.com/928003489865?enter_from_merge=link_share&enter_method=copy_link_share&action_type=click&from=web_code_link
  ->  https://live.douyin.com/928003489865
```

房间号按可靠性从三处取：
1. 路径 `/<数字>`
2. 查询参数 `room_id` / `web_rid` / `roomid`
3. 当前页面地址（SPA 内跳转时 `location` 里可能才有）

三处都拿不到就原样返回，不乱猜。房间号长度支持 6~20 位。

### 其它处理

- 短链 `v.douyin.com` / `v.iesdouyin.com` 本身就是最简形式，**原样返回**（改了就失效）
- 非抖音域名不动
- 分享文案里夹着标题时，只替换其中的链接，标题保留

### 验证

| 测试 | 结果 |
|---|---|
| 直播间 9 种变体（6~20 位号、带子页、只有 room_id 参数、已干净、尾部斜杠、一堆参数） | 全通过 |
| 其它页面 4 种（discover 保 modal_id、video、user、未知页面） | 全通过 |
| 不该动的 4 种（短链、非抖音、非链接、空值） | 全通过 |
| 端到端复制模拟（含带标题的分享文案） | 全通过 |

共 **23 项**全通过。

---

## [2.0.1] - 2026-10-28

**修复：直播间「复制链接」与「礼物栏精简」两个功能失效**

两个功能在抖音客户端里都是**静默失效**（无报错、无日志、外观正常），原因各不相同。

### 复制链接：改为剪贴板拦截

**根因**（从 `dy-force.log` 得到实证）：

- 客户端直播页的文档 URL 是 `live.douyin.com/preload-living`，**不是** `live.douyin.com/<房间号>`
- 真实房间是 SPA 内跳转，文档不重新加载，因此 preload 只在那一次执行
- 旧实现靠 `location.pathname` 取房间号，在客户端的 URL 下永远拿不到，
  `fromLocation()` 恒为 null，链路直接断掉
- 同时靠文本找「复制链接」按钮，分享面板层级深且常变，命中率低

**改法**：不再依赖 DOM 结构，改成三层剪贴板拦截：

| 层 | 拦什么 |
|---|---|
| A | `document` / `window` 的 `copy` 事件（Ctrl+C、`execCommand('copy')` 都走这里） |
| B | `navigator.clipboard.writeText`（页面直接写剪贴板的情况） |
| C | 隐藏 textarea 的 `selectionStart/End`（页面常用这种写法，此时 `getSelection()` 是空的） |

清洗只做「去掉 query 与 hash」，房间号用页面自己给的那个，不需要猜：

```
https://live.douyin.com/928003489865?enter_from_merge=link_share&enter_method=copy_link_share&action_type=click&from=web_code_link
  ->  https://live.douyin.com/928003489865
```

### 礼物栏：改为纯文本特征判定

**根因**：旧实现靠 `.gitBarOptimizeEnabled` 定位礼物栏，这个 class 在客户端新版已不存在
（日志里从未打印「已隐藏 N 个」，整块逻辑静默 no-op）。它最后一次工作还是 10-25。

**改法**：彻底与 class 名解耦，改用「文本特征 + 结构」：

1. 找所有文本长度不超过 14 且含「钻」的叶子块（礼物定价，如 `9999钻`、`1钻`）
2. 往上找到「至少 2 个带价子项 + 有『更多』子项」的容器，即礼物栏
3. 栏内除「更多」和 `.giftRechargeContaner` 之外的同级项全部打标记隐藏
4. 保底规则：没有「更多」但有至少 3 个带价项 + 钻石，也算礼物栏

因为抖音的 class 是构建时哈希的（`xAG9cqUC` / `saw7uCUW` 等）每次发版都变，只有文本稳定。

### 验证

| 测试 | 结果 |
|---|---|
| 复制链接清洗（含用户给的真实链接） | 10 项全通过 |
| 礼物栏定位（完整栏 / 无更多 / 空页 / 只渲染 1 个） | 7 项全通过 |

两个模块的日志也加强了：启动时会打印当前 URL 与首轮隐藏数量，
以后再失效可以直接从 `%APPDATA%\douyin\dy-force.log` 看出来。

### 顺带清理：删除 standalone 冗余副本

`injector/live-gift-hide.standalone.js` 和 `live-share-clean.standalone.js` 是手工维护的
副本，发 2.0.1 时踩坑：版本号更新了但脚本内容还是旧的（`pack-scripts.ps1` 取的是副本）。

这两个主文件本身就是独立的 IIFE（不依赖 `dy-host.js`，缺全局都有 `console.log` 降级），
所以副本没有存在价值 —— 已删除，`pack-scripts.ps1` 直接取主文件。

---

## [2.0.0] - 2026-10-26

**界面改为 WinUI 3 / Fluent 2 视觉规范 + GitHub 自动更新检测 + 纯 JS 脚本发布**

### 纯 JS 脚本发布

新增 `tools/pack-scripts.ps1`，把独立脚本整理成可直接使用的发布物：

| 发布名 | 源文件 | 作用 |
|---|---|---|
| `1-gift-hide.js` | `live-gift-hide.js` | 直播间精简礼物栏 |
| `2-share-link-clean.js` | `live-share-clean.js` | 直播间复制链接去参数 |
| `3-quality-force.js` | `payload.js` | 视频页强制最高画质 |
| `4-gm-host.js` | `dy-host.js` | GM 兼容层 |

- 每个脚本前面自动加一段头部注释（用途 / 版本 / 仓库地址 / 用法）
- 附一份 `README.txt` 说明怎么在 DevTools 里用
- 输出 `dist/scripts/` + `dist/douyin-quality-helper-v<版本>-scripts.zip`
- 所有脚本**不依赖项目里的其它文件**：缺 `Qmsg` 退回 `console.log`，缺 `__dyForceLog` 同样退回

已随 v2.0.0 发布到 GitHub Release：脚本包 zip + 4 个单独 `.js` + `README.txt`。

### 界面

采用 Fluent 2 设计语言重做整个界面：

| 项目 | 取值 |
|---|---|
| 背景 | `#F3F3F3`（Mica 基色） |
| 卡片 | `#FFFFFF` + `1px #E5E5E5` 描边 + `8px` 圆角 |
| 强调色 | `#0F6CBD`（Fluent 蓝） |
| 按钮三态 | hover `#115EA3` / pressed `#0C3B5E` / disabled `#E0E0E0` |
| 次级文字 | `#5D5D5D`，三级 `#8A8A8A` |

- 标题区独立白底 + 底部分隔线，状态栏浅灰
- 状态卡用圆形图标底，各功能区用卡片分区
- 图标使用 Segoe MDL2 Assets，并做**运行时字体检测**：Win11 上自动改用 Segoe Fluent Icons

### 新增：GitHub 自动更新检测

`exe-src/UpdateChecker.cs`：

- 读 `releases/latest`（匿名，无需 Token），WebClient + 10 秒超时
- **离线版本比较** `IsNewer()`，支持 `v2.1.0` / `2.1.0-beta` 写法
- 手写轻量 JSON 解析，不引入 JSON 库（.NET 4.8 下更稳）
- 启动后**静默检查一次**；网络失败只写日志，不弹错误框
- 发现新版本时：
  1. 顶部显示蓝色提示条「发现新版本 vX.Y.Z」
  2. 提供「**前往下载**」（默认浏览器打开该 Release 页）与「稍后」
  3. 底部「软件更新」卡片显示当前版本 / 最新版本 / 发布时间
- 「检查更新」按钮可手动触发

实测：发布 v2.1.0 后重启程序，顶部正确弹出提示，卡片显示「有新版本 2.1.0（2026-10-26），当前 2.0.0」。

### 关于 WinUI 3

本次尝试过真正的 WinUI 3（net8.0-windows + WindowsAppSDK 1.6 + GitHub Actions 编译），
但 XamlCompiler.exe 在 CI 上始终静默退出（exit code 1、无任何输出、不生成 output.json），
换了 `windows-2022` / `windows-2025` 两种 runner、简化 XAML 到最小可复现、对齐官方模板
csproj 都未能解决。**最小 XAML 可以编译通过，说明是复杂 XAML 内容触发的编译器缺陷。**

因此改为在现有 WPF 单文件 EXE 上实现 Fluent 2 视觉规范 —— 观感与 WinUI 3 基本一致，
但保留「无需 SDK、csc 直接编译、单文件 3MB」的优点。WinUI 3 的试验代码已移除。

### 修复

| 问题 | 原因 | 处理 |
|---|---|---|
| 程序启动崩溃 | XAML 注释里放 `====` 分隔线，XML 注释不允许 `--` | 去掉装饰性分隔线 |
| 浏览按钮被压扁 | Grid 列宽未定，按钮被 TextBox 挤占 | 按钮改固定宽度 92 |
| 图标显示成方框 | `FontFamily="A, B"` 的逗号回退在 WPF 不生效 | 运行时检测系统字体，统一指定一个 |

---

## [1.7.0] - 2026-10-26

**装载器内置最新脚本**：开箱即用，同时保留外部升级能力。

### 新增

- **内置脚本副本** `injector/userscript.bundle.embedded.js`（构建时生成）
  - 把 `userscript.bundle.js` 以 **gzip + base64** 内嵌：2.19 MB → 409 KB（压缩率 81.5%）
  - 随 preload 一起注入，**不需要任何外部文件就能用**
  - 顶部注明版本：`version` / `builtAt` / 脚本名 / 脚本版本 / 原始与压缩体积

- **外部优先、取新者**：装载器比较内外两份的 `__DY_BUNDLE_VERSION__`
  | 情况 | 用哪份 |
  |---|---|
  | 外部文件不存在 / 损坏 / 太小 | 内置 |
  | 外部版本 **>** 内置 | 外部（这就是外部升级） |
  | 外部版本 **≤** 内置 | 内置 |
  - 版本号是构建时间戳（`yyyyMMddHHmmss`），单调递增，无需人工维护
  - 日志会写明：`using external bundle (v... > embedded v...)` 或 `using embedded v...`

- **界面显示实际生效来源**：脚本一栏标注「内置」/「外部，更新」/「外部，比内置旧 → 实际用内置」

### 说明

- EXE 体积从 2.36 MB → 2.95 MB（+590 KB，即内置脚本）
- 外部升级路径不变：替换 `%APPDATA%\douyin\userscript.bundle.js` 即可，
  重新构建一次（`node tools/build-userscript.js`）就会刷新内置副本

### 单测

装载器取用策略 **10 项全通过**：无外部文件 / 外部更新 / 外部更旧 / 外部损坏 /
外部无版本标记 / 版本比较 / 日志措辞；EXE selftest 新增 6 项同样通过。

---

## [1.6.0] - 2026-10-26

**直播间复制链接优化**：点「分享 → 复制链接」拿到的是干净链接，不再带追踪参数。

### 新增

- **`injector/live-share-clean.js`**：直播间的复制链接优化
  - 拦截分享面板里「复制链接」的点击，自己写入清洗后的链接，并阻止页面原本的复制
  - `https://live.douyin.com/785963955393?enter_from=web_share&share_token=xyz`
    → `https://live.douyin.com/785963955393`
  - 链接来源按可靠性排序：React fiber 的 `shareInfo` / `roomInfo` / `web_rid`，
    退回到地址栏 `pathname`；**两者都拿不到就不干预**，让页面按原样复制
  - 剪贴板优先 `navigator.clipboard.writeText`，失败退回 `execCommand('copy')`
- **`injector/live-share-clean.standalone.js`**：独立注入版，只要这个功能时用

### 说明

上游脚本的「修改复制链接内容」只处理**视频页**
（选择器写死 `div[data-e2e="video-share-container"]`），直播间是另一套 DOM，
所以直播页此前拿到的一直是带参数的原始链接。本模块补上这块。

### 单测（19 项，全部通过）

```
链接清洗 9 项：直播链接去参数 / 带 www / 短链 / 视频链接 / 非抖音域名不动 /
              空值 / null / 非法输入
fiber 提取 5 项：shareInfo.shareUrl / roomInfo.shareUrl / web_rid 拼接 /
                 无信息 / 非抖音域名忽略
按钮识别 5 项：复制链接 / 带图标 / 非目标 / 超大容器 / null
端到端：点击「复制链接」→ 剪贴板得到干净链接，且原逻辑被阻止
```

---

## [1.5.2] - 2026-10-25

**修：「更多」左侧变成直角**，补成和右侧一样的圆角。

### 修复

礼物项原本是"一整条"：第一个带左圆角、最后一个带右圆角、中间都是直角。
把前面的礼物藏掉后，最先露出来的「更多」就只剩右圆角，左边是一刀切的直角。

实测它的计算样式：

```
.NZICWeHy（更多）
  border-radius: 0px 8px 8px 0px     ← 左直角、右 8px
```

修复：隐藏礼物后，在整条礼物栏里找"右侧有圆角、左侧是直角"的最左可见块，
把它的左圆角补成与右圆角相同的值。修完：

```
border-radius: 8px   （四角一致）
```

注意「更多」并不是礼物列表的子节点，而是列表的**兄弟节点**（两者同属一条 row），
所以不能只在 `list.children` 里找，必须在整条栏范围内扫描。

---

## [1.5.1] - 2026-10-25

**礼物栏改成"精简"而不是"全隐"**：按需求只保留「更多」二级菜单入口和钻石。

### 变更

- `injector/live-gift-hide.js` 的行为从"隐藏整条礼物栏"改成"只留两样"：
  - **保留**：「更多 >」按钮（点开仍是完整礼物面板）、钻石数量
  - **隐藏**：每个礼物图标（三生有幸 / 金秋传爱意 / 秋至情圆 / 鲜花 …）
  - 送礼全屏特效与飘屏仍然隐藏
  - 礼物面板 `#GiftMenuLayout` 不再隐藏 —— 否则点「更多」没反应

- **判定改用文本特征，不写死 class 名**：
  抖音的 class 是构建时哈希的（`xAG9cqUC` / `saw7uCUW` / `NMfqnFm5` …），每次发版都会变。
  现在按「带价格的礼物项文本含 `钻`」「更多按钮文本是 `更多`」来判断，
  另加一条结构兜底（除「更多」「钻石」外全部隐藏）。

- 文本读取用 `textContent` 而不是 `innerText`：
  `innerText` 依赖布局，未渲染的节点会返回空串导致判不出来，而且会强制重排。

### 实测

`live.douyin.com/82485729980`，礼物栏真实渲染出 14 个礼物项时：

```
隐藏：1钻小心心 / 99钻Thuglife / 50钻天鹅之梦 / 99钻蝶恋秋韵 /
      1钻人气票 / 1500钻金秋传爱意 / 1钻玫瑰 / 1钻抖音 /
      1888钻秋雨暖阳 / 2钻大啤酒 / 299钻比心兔兔 / 5200钻秋至情圆 /
      520钻热气球 / 9钻棒棒糖
保留：更多（65x72，可见）、8（钻石，可见）
```

---

## [1.5.0] - 2026-10-25

**隐藏直播间礼物**：底部那一排礼物图标（小心心 / 人气票 / 蝶恋秋鹤 / 鲜花 …）不再显示。

### 新增

- **`injector/live-gift-hide.js`**：直播页隐藏礼物相关元素
  - 底部礼物栏（截图红框那一排）、点开的礼物面板、送礼全屏特效与飘屏、礼物充值入口
  - 保留：底部控制条（清晰度 / 全屏 / 音量）、弹幕、聊天区、底部其他按钮
  - 纯 CSS 隐藏，不动 DOM 结构，不会破坏 React 的事件绑定
  - MutationObserver 兜底：SPA 切房间重建 DOM 后自动补回样式
  - 想临时恢复：控制台执行 `window.__DY_LIVE_GIFT_HIDE__ = false;` 后刷新
- **`injector/live-gift-hide.standalone.js`**：独立注入版，只要这个功能时直接注入它
- 该模块已并入 `injector/userscript.bundle.js`，随「① 一键启用最高画质」一起装好

### 修复

**上游「屏蔽底部礼物栏」开关点了没反应**

| 问题 | 原因 | 处理 |
|---|---|---|
| `live-shieldGiftColumn` 里的选择器在当前版本已失效 | 实测两条规则命中数都是 0：`xg-controls > div:has(div[data-e2e="gifts-container"])`、`>div> div:has(>pace-island>.gitBarOptimizeEnabled)` | 新模块改用实测有效的 `.gitBarOptimizeEnabled`（命中 1）并补 `#BottomLayout` 定位 |

> 实测环境：`live.douyin.com/82485729980`，确认存在
> `.gitBarOptimizeEnabled`、`#GiftEffectLayout`、`#GiftTrayLayout`、`#GiftMenuLayout`、`.giftRechargeContaner`。
> 隐藏后 `#BottomLayout` 高度归 0，视频区域仍为 1332x856，未出现留白或压缩。

---

## [1.4.1] - 2026-10-25

**开源发布**：补全第三方引用声明，准备上传 GitHub。

### 新增

- **`THIRD-PARTY-NOTICES.md`**：逐项说明引用了哪些原项目
  - 原项目 GUAPIXIA/Douyin_Mandatory_maximum_graphics_quality（MIT，派生开发）
  - 「抖音优化」用户脚本 WhiteSevs/TamperMonkeyScript（GPL-3.0-only，原样内嵌，版本 2026.10.23）
  - 4 个 UMD 依赖库（MIT，版本与 `@require` 一致）
  - 运行环境依赖、免责声明、引用一览简表
- README 顶部加引用横幅，末尾加「许可与引用」小节
- LICENSE 的第三方说明从一句话扩成完整清单

### 说明

- `injector/userscript.bundle.js` 与打包了它的 EXE 属于 **GPL-3.0 组合作品**，
  再分发需同时提供源码；只要 MIT 部分可在界面选「② 只装最高画质」

---

## [1.4.0] - 2026-10-25

**注入方式可选 + 上传脚本更新**：不再只有一个"全都要"的开关，脚本也能自己换。

### 新增

- **「注入内容」三选一**（界面上的单选，选择会记住）
  - **① 最高画质 + 抖音优化脚本**（默认，和以前一样）
  - **② 只装最高画质** —— 原项目的自动高画质，完全不碰用户脚本
  - **③ 只装抖音优化脚本** —— 不强制画质，只装脚本
  - 实现：`PayloadComposer` 按选择拼 preload；同时往
    `%APPDATA%\douyin\inject-mode.json` 写 `{"scripts":…,"quality":…}`，
    装载器与画质强制器各自读它，双保险
- **上传脚本更新**：选一个 `.user.js`，只替换 bundle 里的脚本段，
  **GM 兼容层和 UMD 依赖原样保留**
  - 校验：必须有 `==UserScript==` 头部和 `@name`，否则拒绝并说明原因
  - 上传前弹窗确认名称 / 版本 / 作者 / 描述，写入后回读校验
  - 界面上实时显示当前装的是哪个脚本（名称 + 版本 + 路径），
    与内置版本不同时标注「（已上传）」
  - **恢复内置脚本**按钮：丢弃上传内容
  - 「① 一键启用最高画质」不会覆盖掉已上传的脚本
- **bundle 结构可替换**：脚本本体用 `SCRIPT-BEGIN` / `SCRIPT-END` 包起来
  （`tools/build-userscript.js` 与 `exe-src/UserscriptBundler.cs` 两侧标记一致），
  所以换脚本不需要重新打包依赖
- **自检**新增 8 项：三种注入模式的组合与互斥校验、脚本段替换后依赖是否保留、
  元信息回读、非用户脚本拒绝

### 修复

**注入的脚本在客户端里没生效**（显式报错：`Cannot read properties of null (reading 'childNodes')`）

| 问题 | 原因 | 处理 |
|---|---|---|
| 脚本一跑到 `DOMUtils.addStyle` 就抛异常 | Electron preload 比油猴的 `document-start` 更早执行，那时 `document.documentElement` 还是 `null`；domutils 在 `document.head` 不存在时会读 `documentElement.childNodes` | 宿主提供 `__DY_DEFER_SCRIPT__`，脚本体等 `<html>` 出现再执行；装载器也做同样等待，两处都兜住 |
| 脚本段没有可替换的边界 | bundle 只有整个文件 | 加 `SCRIPT-BEGIN` / `SCRIPT-END` 标记，上传时只换中间那段 |

- 同时把脚本执行失败的原因写进 `dy-force.log`（带完整调用栈），以后再出问题不用猜

---

## [1.3.0] - 2026-10-25

**把「抖音优化」用户脚本搬进客户端**：打开抖音就能用，设置入口直接长在左侧导航里。

### 新增

- **GM 兼容层**（`injector/dy-host.js`）：实现 `GM_getValue/setValue/deleteValue/listValues/setValues`、
  `GM_registerMenuCommand`、`GM_xmlhttpRequest`、`GM_download`、`GM_info` 等
  - 存储落在页面 `localStorage`（`dy-userscript::` 前缀），跨重启保留
  - 原版用户脚本**一行不改**直接跑
- **左侧栏设置入口**：油猴菜单在这类客户端里没有入口，所以把 `GM_registerMenuCommand`
  注册的菜单项渲染成左侧导航里的按钮（「抖音优化」分组）
  - 用 `a[href*="from_nav"]` 的公共祖先定位侧栏，**不依赖构建时哈希的 class 名**
  - MutationObserver 自动补回：切路由 / 重新渲染后被冲掉会自己长回来
  - 浅色 / 深色主题自适应
- **轻量装载器**（`injector/userscript-loader.js`）：preload 侧从
  `%APPDATA%\douyin\userscript.bundle.js` 读取脚本包再交给页面执行
  - **脚本包放在用户目录**：以后换脚本版本不用再往 `C:\Program Files` 提权写入
  - 文件不存在时静默跳过，老安装行为完全不变
- **打包工具** `tools/build-userscript.js`（GM 层 + 依赖 + 原版脚本 → 单个 bundle）
  与 `tools/fetch-vendor.ps1`（按 `@require` 的版本下载 UMD 依赖）
- **画质强制器与优化脚本共存**：用户在优化脚本里选了别的清晰度后，
  画质强制器**让位**、不再拉回 4K；选「无」时仍由强制器兜底

### 说明

- 客户端启动器不认 `--remote-debugging-port`，所以调试走 preload 注入这条现成通道
- 原版脚本依赖 CDN 上的 4 个 UMD 库，已按 `@require` 中标注的版本
  （utils 2.15.2 / domutils 2.0.12 / pops 4.2.10 / qmsg 1.7.3）落到 `injector/vendor/`

---

## [1.2.0] - 2026-10-25

**新增「结束抖音进程」**：启用/还原补丁前不必再自己去任务管理器里找进程，一个按钮搞定。

### 新增

- **结束抖音进程（图形界面）**：新增红色的「结束抖音进程」横幅与按钮
  - 实时显示到底有几个进程在跑、分别是谁，例如
    `douyin.exe(1234，主程序)、douyin_guard.exe(5678，守护进程)`
  - 点「① 一键启用最高画质」/「② 还原官方原版」时，如果抖音还在运行，
    会弹窗问「现在结束它们吗？」，确认后自动结束并继续，不再直接把你挡回去
  - 每 2.5 秒自动刷新运行状态，在托盘里退出抖音后界面会自己跟上，不用点刷新
- **结束进程的两段式处理**：先请求正常关闭（抖音有机会自己退出、保住登录态），
  等 2.5 秒还在就强制结束；最后**重新枚举复核**，只以"进程确实没了"为结论
- **覆盖抖音的全部附属进程**：主程序 `douyin.exe`、托盘 `douyin_tray.exe`、
  桌面组件 `douyin_widget.exe`、守护 `douyin_guard.exe`，
  以及会占着安装目录的崩溃上报/推送检测等组件
- **命令行**：`抖音画质助手.exe --kill [--root <抖音安装目录>]`
  （退出码 0 = 全部结束，3 = 仍有进程没结束）；脚本侧新增
  `pwsh douyin-quality.ps1 -Action kill`、`-Force`（安装/还原时自动结束而非报错）
- **权限提示**：如果抖音是以管理员身份启动的，本工具结束不了，会明确提示
  「以管理员身份运行」后再试

### 安全边界

- 只处理名单内的进程名；名字专属抖音的（`douyin` / `douyin_guard` /
  `douyin_tray` / `douyin_widget`）按名字识别
- 字节系通用组件名（`parfait_crash_handler` / `tt_crash_reporter` /
  `push_detect` / `douyin_doctor` / `dump_reporter`）**必须确认 exe 就在
  你选定的抖音安装目录下**才动手，不会误杀同名的其它程序
- 进程名单登记在 `versions.json → processes`

### 修复

| 问题 | 原因 | 处理 |
|---|---|---|
| 抖音在运行时只能干瞪眼 | 启用/还原前只做「进程检查 + 报错退出」 | 改为提示后一键结束，返回码来自重新枚举而不是"Kill() 没报错" |
| 只按 `douyin` 判断是否在运行 | 守护/托盘进程同样占着文件 | 运行状态改为统一枚举全部相关进程 |
| `build.ps1` 在没有 .NET 目标包的机器上直接失败 | 硬编码 `Reference Assemblies\...\v4.8` | 找不到时回退到 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\WPF` |

---

## [1.1.0] - 2026-09-28

**面向小白的单文件 EXE 发布包**（`dist\抖音画质助手.exe`）。

### 新增

- **C# WPF 单文件 EXE**（`.NET Framework 4.8`，`csc` 直接编译，约 60KB）
  - 双击即用：不需要 Node.js，不需要 PowerShell，无执行策略问题
  - 界面与功能对齐 `gui.xaml`：选路径 / 一键启用 / 还原 / 检查 / 版本状态
  - 注入实现内嵌于 EXE，与 `tools/patch-preload.js` **字节级一致**（已用原始 preload 对拍）
  - 配置、备份、`versions.json` 都放在 **EXE 同目录**（便携绿色包）
- **无头自检**：`抖音画质助手.exe --selftest`
- **兼容 CLI 的补丁入口**：`--patch --src --payload --out`（便于与 Node 对拍）
- 构建脚本：`exe-src/build.ps1`、`exe-src/pack.ps1`

### 说明

- 旧入口（`启动画质助手.bat` + PowerShell）仍保留，便于开发调试
- 发布包内容：`抖音画质助手.exe` + `使用说明.txt` + `versions.json`

---

## [1.0.0] - 2026-09-23

首个可用版本。核心能力：**让抖音 PC 版每个视频都按该视频可用的最高清晰度播放（4K → 2K → 1080P）**。

### 逆向结论（方案的基础，全部实测）

| 结论 | 依据 |
|---|---|
| 抖音 PC 版 = Electron 外壳 + 内嵌 `www.douyin.com` 网页播放器 | 内嵌网页 + 本地预载包 |
| 清晰度偏好存在网页 **sessionStorage 的 `MANUAL_SWITCH`**，不在 localStorage/cookie/IndexedDB | 实测落盘值 + 网页 bundle 里的读写函数 |
| 该偏好**重启即丢**，所以必须每次开页强制 | 用户实测：重启后回到智能 |
| 真正挂到 `www.douyin.com` 的 preload 是 **asar 之外**的 `resources\app.asar.unpacked\preload.js`，且 `isolated=false` | 注入磁盘日志：`[boot] loose-preload loaded url=https://www.douyin.com/ isolated=false` |
| 档位表 | `gearClarity` `'30'`/`'20'`/`'10'`/`'5'`/`'4'`/`'3'`/`'2'`/`'0'`，对应 `gearType` `-3`/`-2`/`-1`/`1`/`2`/`3`/`4`/`0` |
| "智能"卡在 1080P 的原因 | AB 配置 `bitrate_selector.white_list` 最高档即 `normal_1080_0` / `adapt_lowest_1080_1` |
| 页面自身会按视频实际档位优雅降级 | 请求 4K 但视频无 4K 时，页面把 `gearType` 20 →（有 1440 则 10，否则 1） |

### 新增

- **图形界面** `douyin-quality-gui.ps1` + `gui.xaml`，双击 `启动画质助手.bat` 即可用
  - 三步流程：选抖音程序 → 一键启用 → 启动抖音看视频 → 检查生效
  - **必须由用户亲自选择 `douyin.exe`**：未选择时路径框显示「尚未选择」、三个功能按钮全部禁用
  - 选择器容错：选 `douyin.exe`、版本子目录、安装根目录都能识别；无关文件会被拒绝
  - 实时状态：抖音版本/补丁状态/程序主体哈希/原始备份/抖音是否在运行
- **命令行工具** `douyin-quality.ps1`，菜单 + 参数双模式
  - `-Action status | install | restore | check | test | version`
- **版本兼容性管理** `versions.json` + `tools/douyin-version.ps1`
  - 用官方文件哈希做版本指纹；`app.asar` 从不修改，可随时与安装目录 `md5.json` 对账
  - 三种判定：`verified`（实测通过）/ `compatible`（结构兼容）/ `unknown`（未验证的新版，警告但允许）/ `unsupported`（拒绝）
  - `-Action version` 查看结论；`tools/record-version.ps1` 实测通过后一键登记新版本
- **一键还原** `tools/restore.ps1`、GUI 的「② 还原官方原版」
  - 以固化备份 `backup/loose-preload/preload.js.orig` 为准（md5 与安装目录 `md5.json` 一致，可自证是原版）
  - 附带清理早期版本可能在 `app.asar` 留下的改动
- **诊断日志** 写到 `%APPDATA%\douyin\dy-force.log`，`-Action check` 与 GUI「③」可解读

### 修复（开发过程中踩到并解决的真实问题）

| 问题 | 原因 | 处理 |
|---|---|---|
| 注入到 `app.asar` 里的 preload 完全无效 | 那个 preload 不挂到 `www.douyin.com` | 改注入 asar 之外的 loose preload |
| `NODE_OPTIONS=--require` 主进程注入失败 | 该 Electron fuse 虽标注开启，但实机无任何反应 | 放弃该路线，相关代码已移除 |
| `NODE_OPTIONS` 方案会触发 md5 校验风险 | `md5.json` 收录 1093 项且 guard 会做 md5 比对 | 改走"只动 1 个文件、且可一键还原"的低暴露方案 |
| `.bat` 报 `'NoProfile' 不是内部或外部命令` | ① 换行是 LF（cmd 会解析错乱）② `"%~dp0x.ps1"` 中 `%~dp0` 以反斜杠结尾，cmd 里 `\"` 不是转义 | 改 CRLF + `cd /d "%~dp0"` + 相对文件名 |
| 双击 bat 崩溃：`Get-FileHash` 找不到 | `cmd → powershell` 起的是 **Windows PowerShell 5.1**，它没有 `Get-FileHash`（PowerShell 7 有） | 全部哈希计算改为纯 .NET，5.1/7 都能跑且结果一致 |
| `.ps1` 里中文导致解析错误 | 5.1 在编码被重新解释时会把字符串引号搞乱 | `.ps1` 内字面量保持纯 ASCII，中文只放 `gui.xaml` |
| GUI 与 CLI 装出的文件字节不同 | 两个入口各有一份注入实现 | 统一为 `tools/patch-preload.js` 唯一权威；GUI 用 base64 内嵌副本并由 `tools/sync-gui-patcher.js` 同步，实测两边 sha256 一致 |
| 注入器对自己的钩子读值，判断失效 | `forceManualSwitch` 走 `sessionStorage.getItem` 读到自己伪造的"假 4K" | 强制逻辑改用保存的原始 `getItem/setItem` |
| 对 1080P-only 视频硬写 4K | 无脑覆盖档位 | 改为读 `clarityReal`（该视频真实可用档位）后决定，并信任页面自身的降级 |
| 沙箱帧刷屏 `SecurityError` | `about:blank` 等文档不允许访问 `sessionStorage`，每秒重试 | 一次性永久跳过该类文档 |
| 日志爆炸（155 行/分钟） | 正常状态也写日志 | 只在"创建/拉高/降级"时记录 |
| 二次部署把已打补丁的文件当成原始备份 | 备份逻辑未校验内容 | 增加指纹校验 + 固化 `backup/app.asar.orig`，并在还原时自动清理 |

### 已知限制

- 只影响**点播（短视频）**清晰度；直播是另一套机制（`webcast_local_quality`，localStorage）
- 4K 档通常**需要登录**抖音账号
- `resources\app.asar.unpacked\preload.js` 在安装目录 `md5.json` 的清单内，属于唯一暴露面：
  多次启动未被拦截，但若风控升级可能被检测；随时可用「② 还原」消除
- 抖音整体更新会覆盖该文件，更新后需重新运行一次「① 一键启用最高画质」

### 实测环境

- Windows 11
- 抖音 PC 版 **8.7.0**（buildId 495279540，Electron 36.4.0-rs.33.release.pgo.0，md5.json 1093 项）→ 状态 `verified`
- 工具同时兼容 Windows PowerShell 5.1 与 PowerShell 7.6

---

## 后续版本规划

- [ ] 直播清晰度（`webcast_local_quality`）
- [ ] 可选策略：只锁 1080P 高码率（`normal_1080_0`）而不吃 4K 带宽
- [ ] 界面内直接显示/切换"当前实际生效档位"
- [ ] 抖音更新后自动提示并引导重新启用
