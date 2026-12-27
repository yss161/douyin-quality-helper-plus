/* ============================================================================
 * 抖音画质助手 · 视频：强制最高画质
 * 版本 2.3.2 ｜ https://github.com/yss161/douyin-quality-helper-plus
 *
 * 写入 sessionStorage 的 MANUAL_SWITCH
 *
 * 用法：抖音客户端里打开对应页面（直播页 / 视频页），在 DevTools 控制台
 *       粘贴本文件全部内容后回车即可。刷新页面后需要重新执行。
 * ==========================================================================*/
/* ============================================================================
 * 抖音 PC 版 —— 视频画质强制器（由 loose preload 注入 www.douyin.com 页面）
 *
 * 实测前提（已用日志验证）：
 *   - 该 preload 在 https://www.douyin.com/ 上以 isolated=false 运行，
 *     与页面同一个 JS 上下文，可直接读写页面 sessionStorage。
 *
 * 原理（来自对网页 bundle 的逆向）：
 *   播放器每次构建播放配置时读 sessionStorage 的 MANUAL_SWITCH，
 *   取其中的 gearType 作为 config.shared.definition.userSelectDefinition。
 *   键值格式（与清晰度菜单点选后写入的完全一致）：
 *     { gearType:-2, gearClarity:'20', gearName:'超清 4K', qualityType:20, done:1 }
 *   档位表（gearClarity / gearType / 显示名）：
 *     '30' / -3 / 超清4K HDR   ← 最高（仅当前 HDR 版常量表有；需视频提供 HDR 档）
 *     '20' / -2 / 超清 4K
 *     '10' / -1 / 超清 2K
 *     '5'  /  1 / 高清 1080P
 *     '4'  /  2 / 高清 720P
 *     '3'  /  3 / 标清 540P
 *     '2'  /  4 / 极速
 *     '0'  /  0 / 智能
 *
 *   页面自身会优雅降级：请求 4K 但该视频没有 4K 时，
 *   会把 gearType 20 重写成（有 1440 则 10，否则 1）。
 *   因此对不支持 4K 的视频写 4K 是安全的，不会导致播放失败。
 *
 * 策略：优先 4K（若该视频确有 HDR 4K 档则用 HDR 4K），由页面自动降到 2K / 1080P。
 * ==========================================================================*/
(function () {
  'use strict';

  var TAG = '[dy-force]';
  var VERSION = '0.5.0';
  var KEY = 'MANUAL_SWITCH';
  // 抖音清晰度组件在 gearClarity 非 '0'（智能）时会读取 player.curDefinition.definition。
  // 首个视频的“秒开”播放器初始化阶段 curDefinition 还是 null，直接写非 '0' 会让
  // 清晰度按钮的 React 子树抛错并被卸载（表现为按钮区域空白）。
  // 因此活动播放器还没 curDefinition 时，gearType 照常写最高档，但 gearClarity 暂用 '0'。
  var SAFE_AUTO_CLARITY = '0';

  // 4K 档（页面对不可用档位会自动降级）
  var PICK_4K = { gearType: -2, gearClarity: '20', gearName: '超清 4K', qualityType: 20, done: 1 };
  // HDR 4K 档（仅在能确认该视频提供 HDR 档时使用，避免旧版常量表不认识 -3）
  var PICK_4K_HDR = { gearType: -3, gearClarity: '30', gearName: '超清4K HDR', qualityType: 20, done: 1 };
  // 2K 档（仅在明确知道该视频没有 4K 时使用）
  var PICK_2K = { gearType: -1, gearClarity: '10', gearName: '超清 2K', qualityType: 10, done: 1 };

  function emit(line) {
    try {
      if (window.__dyForceLog) window.__dyForceLog(TAG + ' ' + line);
      else console.log(TAG + ' ' + line);
    } catch (e) { }
  }

  function safe(v) {
    try { return typeof v === 'string' ? v.slice(0, 400) : JSON.stringify(v); } catch (e) { return String(v); }
  }

  // ---------------------------------------------------------------------------
  // 档位判定
  // ---------------------------------------------------------------------------
  function gearTypeOf(obj) {
    if (!obj) return null;
    var t = Number(obj.gearType);
    return isNaN(t) ? null : t;
  }

  // 已知的"已达最高档"集合：HDR4K(-3) 与 4K(-2) 都算
  function isTop(gt) { return gt === -2 || gt === -3; }

  // clarityReal 是该视频【实际可用】的档位 id 列表，用来预判该写几档
  function resOfGearId(id) {
    var s = String(id || '');
    if (/adapt_(lowest|lower)_hdr_4_1/.test(s)) return 2160;
    if (/adapt_(lowest|lower)_4_1/.test(s)) return 2160;
    if (/adapt_(lowest|lower)_1440_1/.test(s)) return 1440;
    var m = s.match(/_(\d{3,4})_/);
    if (m) {
      var n = parseInt(m[1], 10);
      if (n >= 240 && n <= 4320) return n;
    }
    return 0;
  }

  // 该视频是否提供 HDR 4K 档（决定能不能用 gearClarity '30'）
  function hasHdr4k(obj) {
    var arr = obj && obj.clarityReal;
    if (Object.prototype.toString.call(arr) !== '[object Array]') return false;
    for (var i = 0; i < arr.length; i++) {
      if (/adapt_(lowest|lower)_hdr_4_1/.test(String(arr[i]))) return true;
    }
    return false;
  }

  // ---------------------------------------------------------------------------
  // 与"抖音优化"脚本共存
  //
  // 用户在优化脚本里选过清晰度后，脚本会自己写 MANUAL_SWITCH；这时我们的看护
  // 不该把它再拉回 4K，否则设置面板看起来"不生效"。
  // 脚本把选择存在 localStorage 的 dy-userscript::GM_Panel -> chooseVideoDefinition，
  // -999 表示"无"（不干预），此时仍然由我们强制最高档。
  // ---------------------------------------------------------------------------
  var USER_PANEL_KEY = 'dy-userscript::GM_Panel';
  var DEFER_VALUE = -999;

  function userChosenQuality() {
    try {
      var raw = window.localStorage.getItem(USER_PANEL_KEY);
      if (!raw) return null;
      var panel = JSON.parse(raw);
      if (!panel || typeof panel !== 'object') return null;
      var v = panel.chooseVideoDefinition;
      if (v === undefined || v === null) return null;
      var n = Number(v);
      return isNaN(n) ? null : n;
    } catch (e) { return null; }
  }

  function shouldDefer() {
    var chosen = userChosenQuality();
    if (chosen === null || chosen === DEFER_VALUE) return false;
    return !isTop(chosen);
  }

  function bestAvailable(obj) {
    var top = 0;
    var arr = obj && obj.clarityReal;
    if (Object.prototype.toString.call(arr) === '[object Array]') {
      for (var i = 0; i < arr.length; i++) {
        var r = resOfGearId(arr[i]);
        if (r > top) top = r;
      }
    }
    return top;
  }

  // ---------------------------------------------------------------------------
  // 首个视频保护：判断当前活动播放器的清晰度组件能否安全同步文字
  // ---------------------------------------------------------------------------
  function getActivePlayerForClarity() {
    try {
      var registry = window.__DY_PLAYER_REGISTRY__;
      var list = registry && Array.isArray(registry.list) ? registry.list.slice() : [];
      if (!list.length) return null;
      var vh = window.innerHeight || (document.documentElement && document.documentElement.clientHeight) || 0;
      var vw = window.innerWidth || (document.documentElement && document.documentElement.clientWidth) || 0;
      var best = null;
      var bestScore = -Infinity;
      for (var i = 0; i < list.length; i++) {
        var player = list[i];
        if (!player) continue;
        var score = 0;
        try {
          if (player.isUserActive === true) score += 100;
          else if (player.isUserActive === false) score -= 20;
          var video = player.video;
          if (video) {
            if (!video.paused && !video.ended) score += 30;
            if (video.readyState >= 2) score += 5;
          }
          var root = player.root || (video && video.closest ? video.closest('.xgplayer, .douyin-player') : null);
          if (root) {
            if (root.isConnected) score += 10;
            var rect = root.getBoundingClientRect();
            var visible = rect.width > 0 && rect.height > 0 && rect.bottom > 0 && rect.top < vh && rect.right > 0 && rect.left < vw;
            if (visible) score += 40;
            else score -= 30;
          }
        } catch (e) { }
        if (score > bestScore) {
          bestScore = score;
          best = player;
        }
      }
      return best;
    } catch (e) { return null; }
  }

  function isClaritySyncSafe(player) {
    try { return !!(player && player.curDefinition != null); } catch (e) { return false; }
  }

  function buildSafePick(pick, syncSafe) {
    if (syncSafe) return pick;
    return {
      gearType: pick.gearType,
      gearClarity: SAFE_AUTO_CLARITY,
      gearName: pick.gearName,
      qualityType: pick.qualityType,
      done: pick.done,
    };
  }

  // ---------------------------------------------------------------------------
  // 核心：确保 MANUAL_SWITCH 处于最高档
  // ---------------------------------------------------------------------------
  var lastLogged = '';
  var deferLogged = '';

  function notifyActiveClarity(player) {
    try {
      if (player && typeof player.emit === 'function') player.emit('UpdateSyncText');
    } catch (e) { }
  }

  function ensureTop(where) {
    try {
      if (storageBlocked) return;
      // 用户在优化脚本里显式选了别的档位 → 尊重它，不再强制
      if (deferLogged !== where && shouldDefer()) {
        deferLogged = where;
        emit('用户已在设置里选定清晰度 ' + userChosenQuality() + '，本工具让位（@' + where + '）');
        return;
      }
      var ss = window.sessionStorage;
      if (!ss) return;

      // 只在活动播放器已有 curDefinition 时写真实 gearClarity（如 '20'/'30'）；
      // 没有可用播放器或首个视频的快速起播播放器尚未建立定义时，先写 '0' 占位，
      // 但 gearType 仍保持最高档，流本身仍按 4K/HDR 选择。
      var activePlayer = getActivePlayerForClarity();
      var syncSafe = isClaritySyncSafe(activePlayer);

      var raw = ss.getItem(KEY);
      var obj = null;
      if (raw) { try { obj = JSON.parse(raw); } catch (e) { obj = null; } }

      // 情况一：键不存在 —— 主动创建（这是首次运行能生效的关键）
      if (!obj || typeof obj !== 'object') {
        var seed = buildSafePick(PICK_4K, syncSafe);
        ss.setItem(KEY, JSON.stringify(seed));
        logOnce('created', '键不存在，已创建为 4K 档（gearClarity=' + seed.gearClarity
          + (syncSafe ? '' : '，活动播放器尚未就绪，暂用安全值防止清晰度按钮空白') + '）@' + where);
        return;
      }

      var gt = gearTypeOf(obj);
      var avail = bestAvailable(obj);
      var pick = hasHdr4k(obj) ? PICK_4K_HDR : PICK_4K;

      if (isTop(gt)) {
        // gearType 已是最高档时，只校正 gearClarity：
        // 活动播放器就绪 → 写真实档位（按钮显示“超清 4K”等）；
        // 活动播放器没有 curDefinition（首个视频）→ 写 '0'，避免抖音同步文字时抛错。
        var topPick = gt === -3 ? PICK_4K_HDR : pick;
        var topWant = syncSafe ? topPick.gearClarity : SAFE_AUTO_CLARITY;
        var curClarity = String(obj.gearClarity == null ? '' : obj.gearClarity);
        if (curClarity !== topWant) {
          obj.gearClarity = topWant;
          if (!obj.gearName) obj.gearName = topPick.gearName;
          if (gt === -3 && obj.gearName === PICK_4K.gearName) obj.gearName = PICK_4K_HDR.gearName;
          if (obj.done == null) obj.done = 1;
          ss.setItem(KEY, JSON.stringify(obj));
          if (topWant !== SAFE_AUTO_CLARITY) notifyActiveClarity(activePlayer);
          logOnce('sync', 'gearClarity 更新为 ' + topWant + '（gearType=' + gt + '）@' + where);
        }
        // 正常状态不刷日志，避免日志爆炸
        return;
      }

      // 情况二：该视频明显没有 4K（clarityReal 有内容且最高只到 1440/1080）
      if (avail && avail < 2160) {
        if (avail >= 1440) pick = PICK_2K;
        else {
          logOnce('skip', '该视频最高仅 ' + avail + 'p，保持页面自身行为（gearType=' + gt + '）@' + where);
          return;
        }
      }

      // 情况三：是"智能"/较低档 —— 拉高
      var target = buildSafePick(pick, syncSafe);
      obj.gearType = target.gearType;
      obj.gearClarity = target.gearClarity;
      obj.gearName = target.gearName;
      obj.qualityType = target.qualityType;
      obj.done = 1;
      ss.setItem(KEY, JSON.stringify(obj));
      if (target.gearClarity !== SAFE_AUTO_CLARITY) notifyActiveClarity(activePlayer);
      logOnce('forced', '拉高到 ' + target.gearName + ' (gearType=' + target.gearType + ', gearClarity=' + target.gearClarity
        + ')，原 gearType=' + gt + ' avail=' + avail + ' @' + where);
    } catch (e) {
      handleError(e, where);
    }
  }

  // 沙箱帧 / about:blank 上访问 sessionStorage 会抛 SecurityError，
  // 这类文档永久跳过，避免每秒刷屏。
  var storageBlocked = false;
  var errLogged = '';

  function handleError(e, where) {
    var msg = String(e);
    if (msg.indexOf('SecurityError') >= 0 || msg.indexOf('Access is denied') >= 0) {
      storageBlocked = true;
      // 每个文档只报一次
      if (errLogged !== 'blocked') {
        errLogged = 'blocked';
        emit('该文档不允许访问 sessionStorage，已跳过（url=' + safe(location.href) + '）');
      }
      return;
    }
    if (errLogged !== msg) {
      errLogged = msg;
      emit('ensureTop 异常 @' + where + ': ' + msg);
    }
  }

  // 同样的状态不重复刷日志，避免日志爆炸
  function logOnce(tag, msg) {
    if (lastLogged === tag + msg) return;
    lastLogged = tag + msg;
    emit('[' + tag + '] ' + msg);
  }

  // ---------------------------------------------------------------------------
  // 启动：preload 执行时尽早写入，之后持续看护（页面可能把智能重置回去）
  // ---------------------------------------------------------------------------
  function boot() {
    emit('injector v' + VERSION + ' 启动 readyState=' + document.readyState
      + ' url=' + location.href);

    // 立刻写一次：首个视频构建播放配置前就位（活动播放器未就绪时 gearClarity 为安全值 '0'）
    ensureTop('boot');

    // 页面后续可能重置成"智能"；活动视频切换时也要在抖音清晰度组件 500ms 防抖读取前
    // 把 gearClarity 切到正确状态（首个视频安全值 '0' ↔ 普通视频真实档位），
    // 因此用 250ms 低开销巡检，只有状态变化才写 sessionStorage。
    var timer = setInterval(function () {
      try { ensureTop('tick'); } catch (e) { }
    }, 250);

    // 页面切换视频/从后台恢复时也复查
    try {
      document.addEventListener('visibilitychange', function () { ensureTop('visibilitychange'); });
      window.addEventListener('focus', function () { ensureTop('focus'); });
    } catch (e) { }
  }

  // "只装抖音优化脚本"模式：这里安静退出。
  //
  // 优先用装载器放在 window 上的开关；没有（老 preload）就直接读
  // %APPDATA%\douyin\inject-mode.json —— payload 这段代码就在 preload 的包装函数里，
  // require 在作用域内，所以即使装载器不参与也能读到开关。
  function readQualityFlagFromDisk() {
    try {
      if (typeof require !== 'function') return null;
      var fs2 = require('fs');
      var path2 = require('path');
      var base = (typeof process !== 'undefined' && process.env && process.env.APPDATA) || '';
      if (!base) return null;
      var file = path2.join(base, 'douyin', 'inject-mode.json');
      if (!fs2.existsSync(file)) return null;
      var obj = JSON.parse(fs2.readFileSync(file, 'utf8'));
      if (obj && typeof obj.quality === 'boolean') return obj.quality;
    } catch (e) { }
    return null;
  }

  function qualityEnabled() {
    try {
      var f = window.__DY_FLAGS__;
      if (f && typeof f.isQualityEnabled === 'function') return f.isQualityEnabled();
    } catch (e) { }
    var fromDisk = readQualityFlagFromDisk();
    if (fromDisk !== null) return fromDisk;
    return true;   // 完全没有配置（老安装/单独使用）时保持原行为
  }

  try {
    if (!qualityEnabled()) {
      emit('quality forcing disabled by inject-mode, skipped');
    } else if (document.readyState === 'loading') {
      // preload 早于 DOMContentLoaded：先立即跑一次，DOM 就绪后再跑
      ensureTop('early');
      document.addEventListener('DOMContentLoaded', boot, { once: true });
    } else {
      boot();
    }
  } catch (e) {
    emit('启动失败: ' + e);
  }

  // 供人工/诊断调用
  try {
    window.__dyForceInfo = { version: VERSION, key: KEY, pick: PICK_4K };
    window.__dyForceNow = function () { ensureTop('manual'); return window.sessionStorage.getItem(KEY); };
  } catch (e) { }
})();
