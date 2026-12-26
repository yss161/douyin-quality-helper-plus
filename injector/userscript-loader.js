/* ============================================================================
 * 抖音优化 · preload 装载器
 *
 * 由 patch-preload.js 追加进抖音的 loose preload（isolated=false）。
 *
 * 脚本来源（两者取新，外部优先）：
 *   1. 外部：%APPDATA%\douyin\userscript.bundle.js —— 可随时替换，无需提权
 *   2. 内置：本文件前面的 __DY_EMBEDDED_BUNDLE__（gzip+base64，由构建脚本生成）
 *
 *   装载器比较两者的 __DY_BUNDLE_VERSION__：
 *     - 外部不存在 / 读不出 / 版本更旧  -> 用内置
 *     - 外部版本较新                    -> 用外部（这就是"外部升级"能力）
 *   所以开箱即用，同时保留以后换脚本的可能。
 *
 * 为什么外部放 %APPDATA% 而不是安装目录：
 *   安装目录在 C:\Program Files，写它需要管理员权限；放在用户目录换版本不用再提权。
 *   页面里没有 require，所以先在 preload 侧把代码读成字符串，再交给页面 eval。
 *
 * 开关（%APPDATA%\douyin\inject-mode.json）：
 *   {"scripts":true,"quality":true}   —— 两个都要
 *   {"scripts":false,"quality":true}  —— 只装原项目的自动最高画质
 *   {"scripts":true,"quality":false}  —— 只装抖音优化脚本
 * 文件不存在时按"两个都开"处理，老安装不受影响。
 * ==========================================================================*/
(function () {
  'use strict';

  var TAG = '[dy-userscript]';

  function emit(line) {
    try {
      if (typeof window !== 'undefined' && window.__dyForceLog) window.__dyForceLog(TAG + ' ' + line);
      else if (typeof console !== 'undefined') console.log(TAG + ' ' + line);
    } catch (e) { }
  }

  // 页面里没有 require：这里先把 fs 拿到手
  var nodeRequire = null;
  try { nodeRequire = typeof require === 'function' ? require : null; } catch (e) { nodeRequire = null; }

  function appDataDir() {
    if (!nodeRequire) return null;
    try {
      var path = nodeRequire('path');
      var base = (typeof process !== 'undefined' && process.env && process.env.APPDATA) || '';
      if (!base) return null;
      return path.join(base, 'douyin');
    } catch (e) { return null; }
  }

  // ---------------------------------------------------------------------------
  // 用户手势桥：Electron 的 Element.requestFullscreen 需要用户手势，
  // 页面内脚本自己 setTimeout 后 click() 触发的是非可信事件，requestFullscreen 会被拒绝。
  // webFrame.executeJavaScript(code, true) 会在 Blink 中带 userGesture 执行，
  // 这里暴露给页面脚本，供「自动进入全屏」调用。
  // ---------------------------------------------------------------------------
  function installUserGestureBridge() {
    if (!nodeRequire || window.__DY_RUN_WITH_USER_GESTURE__) return;
    var electron = null;
    var webFrame = null;
    try { electron = nodeRequire('electron'); webFrame = electron && electron.webFrame; } catch (e) { electron = null; }
    if (!webFrame || typeof webFrame.executeJavaScript !== 'function') {
      emit('user-gesture bridge unavailable (webFrame.executeJavaScript missing)');
      return;
    }
    window.__DY_RUN_WITH_USER_GESTURE__ = function (code) {
      try {
        return Promise.resolve(webFrame.executeJavaScript(String(code), true));
      } catch (e) {
        return Promise.reject(e);
      }
    };
    emit('user-gesture bridge installed');
  }

  // ---------------------------------------------------------------------------
  // 播放器实例注册表：抖音的 xgplayer 管理器内置了 devtools hook，只要
  // window.__PLAYER_DEVTOOLS_HOOK__ 为真，就会把 add/remove 事件发到
  // window 的 __player_devtools__ 事件里。收集后页面脚本可以直接拿播放器实例
  // 调 getFullscreen()/requestFullscreen() 作为全屏按钮点击后的兜底。
  // ---------------------------------------------------------------------------
  function installPlayerRegistry() {
    if (!nodeRequire || window.__DY_PLAYER_REGISTRY__) return;
    var registry = { list: [] };
    try { window.__DY_PLAYER_REGISTRY__ = registry; } catch (e) { return; }
    try {
      if (!window.__PLAYER_DEVTOOLS_HOOK__) window.__PLAYER_DEVTOOLS_HOOK__ = {};
      window.addEventListener('__player_devtools__', function (ev) {
        try {
          var detail = ev && ev.detail;
          if (!detail || !detail.player) return;
          var list = registry.list;
          var idx = list.indexOf(detail.player);
          if (detail.action === 'remove') {
            if (idx >= 0) list.splice(idx, 1);
          } else if (idx < 0) {
            list.push(detail.player);
          }
        } catch (e) { }
      });
      emit('player registry installed');
    } catch (e) {
      emit('player registry failed: ' + e);
    }
  }

  // ---------------------------------------------------------------------------
  // 原生下载桥（给页面里的「抖音优化」脚本用）
  //
  // 页面主上下文没有 require，既不能指定保存目录，也拿不到真实下载进度。
  // 这里利用 preload 闭包里的 Node 能力（http/https + fs）实现流式下载，
  // 挂到 window.__DY_NATIVE_DOWNLOAD__ 上，由 dy-host.js 的 GM_download 调用。
  // 支持：自定义目录（留空 = 系统下载目录）、进度回调、取消、自动跟随 302、
  // 先写 .part 临时文件、完成后重命名，遇到重名自动加 (1)(2)…
  // ---------------------------------------------------------------------------
  function installNativeDownloadBridge() {
    if (!nodeRequire || window.__DY_NATIVE_DOWNLOAD__) return;
    var fs, path, os, http, https, URLImpl;
    try {
      fs = nodeRequire('fs');
      path = nodeRequire('path');
      os = nodeRequire('os');
      http = nodeRequire('http');
      https = nodeRequire('https');
      URLImpl = nodeRequire('url').URL;
    } catch (e) {
      emit('native download bridge unavailable: ' + e);
      return;
    }

    function sanitizeFileName(name) {
      var n = String(name == null ? '' : name).trim();
      n = n.replace(/[<>:"/\\|?*\u0000-\u001f]/g, '_');
      n = n.replace(/^\.+/, '_');
      n = n.replace(/[. ]+$/g, '');
      if (!n) n = 'douyin-download';
      if (/^(con|prn|aux|nul|com[1-9]|lpt[1-9])(\.|$)/i.test(n)) n = '_' + n;
      if (n.length > 180) {
        var ext = path.extname(n);
        n = n.slice(0, Math.max(1, 180 - ext.length)) + ext;
      }
      return n;
    }

    function defaultDownloadDir() {
      try { return path.join(os.homedir(), 'Downloads'); }
      catch (e) { return ''; }
    }

    function resolveDownloadDir(dir) {
      var raw = String(dir == null ? '' : dir).trim().replace(/^["']|["']$/g, '').trim();
      if (!raw) raw = defaultDownloadDir();
      if (raw.indexOf('~') === 0) {
        raw = path.join(os.homedir(), raw.slice(1).replace(/^[\\/]+/, ''));
      }
      raw = raw.replace(/%([^%]+)%/g, function (m, key) {
        try { return process.env[key] || m; } catch (e) { return m; }
      });
      if (!path.isAbsolute(raw)) raw = path.resolve(os.homedir(), raw);
      return raw;
    }

    function uniquePath(dir, fileName) {
      var ext = path.extname(fileName);
      var base = fileName.slice(0, fileName.length - ext.length);
      var candidate = path.join(dir, fileName);
      var index = 1;
      while (fs.existsSync(candidate)) {
        candidate = path.join(dir, base + ' (' + index + ')' + ext);
        index++;
      }
      return candidate;
    }

    function buildHeaders(input) {
      var headers = {
        'User-Agent': (typeof navigator !== 'undefined' && navigator.userAgent) || 'Mozilla/5.0',
        'Referer': 'https://www.douyin.com/',
        'Accept': '*/*',
        'Accept-Encoding': 'identity',
      };
      try {
        if (typeof document !== 'undefined' && document.cookie) headers['Cookie'] = document.cookie;
      } catch (e) { }
      if (input && typeof input === 'object') {
        for (var k in input) {
          if (!Object.prototype.hasOwnProperty.call(input, k) || input[k] == null) continue;
          for (var h in headers) {
            if (h.toLowerCase() === String(k).toLowerCase()) delete headers[h];
          }
          headers[k] = String(input[k]);
        }
      }
      return headers;
    }

    function nativeDownload(options) {
      var opts = options || {};
      var url = String(opts.url || '');
      var fileName = sanitizeFileName(opts.fileName || opts.name || 'douyin-download');
      var dir;
      try {
        dir = resolveDownloadDir(opts.dir);
        fs.mkdirSync(dir, { recursive: true });
      } catch (e) {
        var mkErr = '无法创建下载目录：' + (e && e.message ? e.message : e);
        emit('[native-download] ' + mkErr + ' dir=' + dir);
        setTimeout(function () {
          try { if (typeof opts.onError === 'function') opts.onError({ error: mkErr, code: 'mkdir' }); } catch (x) { }
        }, 0);
        return { abort: function () { } };
      }

      var finalPath = uniquePath(dir, fileName);
      var tempPath = path.join(dir, '.' + path.basename(finalPath) + '.' + process.pid + '.' + Date.now() + '.part');
      var aborted = false;
      var finished = false;
      var currentReq = null;
      var currentRes = null;
      var writeStream = null;
      var loaded = 0;
      var total = Number(opts.totalSize) > 0 ? Number(opts.totalSize) : 0;
      var lastEmit = 0;

      function cleanupTemp() {
        try { if (writeStream) { writeStream.destroy(); writeStream = null; } } catch (e) { }
        try { if (tempPath && fs.existsSync(tempPath)) fs.unlinkSync(tempPath); } catch (e) { }
      }

      function finishError(message, code) {
        if (finished || aborted) return;
        finished = true;
        try { if (currentRes) currentRes.destroy(); } catch (e) { }
        try { if (currentReq) currentReq.destroy(); } catch (e) { }
        cleanupTemp();
        emit('[native-download] failed ' + fileName + ': ' + message);
        try { if (typeof opts.onError === 'function') opts.onError({ error: message, code: code || 'error' }); } catch (e) { }
      }

      function reportProgress(force) {
        if (typeof opts.onProgress !== 'function') return;
        var percent = total > 0 ? Math.min(100, (loaded / total) * 100) : -1;
        try {
          opts.onProgress({
            loaded: loaded,
            total: total || 0,
            percent: percent,
            done: !!force,
          });
        } catch (e) { }
      }

      function request(targetUrl, redirectsLeft) {
        if (aborted || finished) return;
        var parsed;
        try { parsed = new URLImpl(targetUrl); }
        catch (e) { return finishError('无效的下载地址', 'url'); }
        if (parsed.protocol !== 'http:' && parsed.protocol !== 'https:') {
          return finishError('不支持的下载协议：' + parsed.protocol, 'protocol');
        }
        var lib = parsed.protocol === 'https:' ? https : http;
        var req;
        try {
          req = lib.request(parsed, { method: 'GET', headers: buildHeaders(opts.headers) }, function (res) {
            if (aborted || finished) { try { res.resume(); } catch (e) { } return; }
            var status = res.statusCode || 0;
            if (status >= 300 && status < 400 && res.headers.location && redirectsLeft > 0) {
              res.resume();
              var next;
              try { next = new URLImpl(res.headers.location, parsed).toString(); }
              catch (e) { return finishError('重定向地址无效', 'url'); }
              return request(next, redirectsLeft - 1);
            }
            if (status !== 200 && status !== 206) {
              res.resume();
              return finishError('HTTP ' + status, 'http');
            }
            currentRes = res;
            var len = Number(res.headers['content-length']);
            if (isFinite(len) && len > 0) total = len;
            loaded = 0;
            writeStream = fs.createWriteStream(tempPath);
            var drainHooked = false;
            writeStream.on('error', function (err) {
              finishError('写入文件失败：' + (err && err.message ? err.message : err), 'write');
            });
            writeStream.on('finish', function () {
              if (finished || aborted) return;
              fs.rename(tempPath, finalPath, function (err) {
                if (aborted) { cleanupTemp(); return; }
                if (err) return finishError('保存文件失败：' + (err && err.message ? err.message : err), 'rename');
                finished = true;
                reportProgress(true);
                emit('[native-download] saved ' + finalPath + ' (' + loaded + ' bytes)');
                try {
                  if (typeof opts.onDone === 'function') {
                    opts.onDone({ path: finalPath, fileName: path.basename(finalPath), size: loaded, url: targetUrl });
                  }
                } catch (e) { }
              });
            });
            res.on('error', function (err) {
              if (aborted) return;
              finishError('下载连接出错：' + (err && err.message ? err.message : err), 'network');
            });
            res.on('close', function () {
              if (!aborted && !finished && !res.complete) finishError('下载连接已中断', 'network');
            });
            res.on('data', function (chunk) {
              if (aborted || finished || !writeStream) return;
              loaded += chunk.length;
              var ok = writeStream.write(chunk);
              if (!ok) res.pause();
              if (!drainHooked) {
                drainHooked = true;
                writeStream.on('drain', function () {
                  try { res.resume(); } catch (e) { }
                });
              }
              var now = Date.now();
              if (now - lastEmit > 80 || (total > 0 && loaded >= total)) {
                lastEmit = now;
                reportProgress(false);
              }
            });
            res.on('end', function () {
              if (aborted || finished) return;
              reportProgress(true);
              try { if (writeStream) writeStream.end(); } catch (e) { }
            });
          });
        } catch (e) {
          return finishError(String(e && e.message ? e.message : e), 'request');
        }
        currentReq = req;
        req.setTimeout(60000, function () {
          try { req.destroy(new Error('请求超时')); } catch (e) { }
        });
        req.on('error', function (err) {
          if (aborted) return;
          finishError((err && err.message) || '请求失败', 'network');
        });
        req.end();
      }

      function abort() {
        if (aborted || finished) return;
        aborted = true;
        try { if (currentRes) currentRes.destroy(); } catch (e) { }
        try { if (currentReq) currentReq.destroy(); } catch (e) { }
        cleanupTemp();
        emit('[native-download] aborted ' + fileName);
      }

      if (!url) {
        setTimeout(function () {
          finishError('缺少下载地址', 'url');
        }, 0);
      } else {
        reportProgress(false);
        request(url, 6);
      }
      return { abort: abort };
    }

    function openDownloadFolder(target) {
        try {
          var cp = nodeRequire('child_process');
          var raw = String(target == null ? '' : target).trim().replace(/^["']|["']$/g, '').trim();
          var filePath = '';
          var dirPath = '';
          if (raw) {
            if (fs.existsSync(raw)) {
              try {
                if (fs.statSync(raw).isDirectory()) dirPath = raw;
                else { filePath = raw; dirPath = path.dirname(raw); }
              } catch (e) { dirPath = raw; }
            } else if (path.extname(raw)) {
              // 文件已不在原位时退回到它的父目录
              dirPath = path.dirname(raw);
            } else {
              dirPath = raw;
            }
          }
          if (!dirPath) dirPath = defaultDownloadDir();
          if (!dirPath) return false;
          try { if (!fs.existsSync(dirPath)) fs.mkdirSync(dirPath, { recursive: true }); } catch (e) { }
          var spawnOpts = { detached: true, stdio: 'ignore' };
          if (process.platform === 'win32') {
            if (filePath && fs.existsSync(filePath)) {
              cp.spawn('explorer.exe', ['/select,', filePath], spawnOpts).unref();
            } else {
              cp.spawn('explorer.exe', [dirPath], spawnOpts).unref();
            }
          } else if (process.platform === 'darwin') {
            cp.spawn('open', filePath ? ['-R', filePath] : [dirPath], spawnOpts).unref();
          } else {
            cp.spawn('xdg-open', [dirPath], spawnOpts).unref();
          }
          emit('[native-download] open folder ' + (filePath || dirPath));
          return true;
        } catch (e) {
          emit('[native-download] open folder failed: ' + e);
          return false;
        }
      }

      try {
      window.__DY_NATIVE_DOWNLOAD__ = {
        available: true,
        version: 3,
        download: nativeDownload,
        openFolder: openDownloadFolder,
        getDefaultDir: defaultDownloadDir,
        resolveDir: function (dir) {
          try {
            var d = resolveDownloadDir(dir);
            fs.mkdirSync(d, { recursive: true });
            return d;
          } catch (e) { return ''; }
        },
      };
      emit('native download bridge installed (node ' + (typeof process !== 'undefined' && process.versions ? process.versions.node : '?') + ')');
    } catch (e) {
      emit('install native download bridge failed: ' + e);
    }
  }

  // 默认两个都开：老安装没有这个文件，行为必须和以前一样
  var flags = { scripts: true, quality: true };

  function readFlags() {
    if (!nodeRequire) return flags;
    try {
      var fs = nodeRequire('fs');
      var path = nodeRequire('path');
      var dir = appDataDir();
      if (!dir) return flags;
      var file = path.join(dir, 'inject-mode.json');
      if (!fs.existsSync(file)) return flags;
      var raw = fs.readFileSync(file, 'utf8');
      var obj = JSON.parse(raw);
      if (obj && typeof obj === 'object') {
        if (typeof obj.scripts === 'boolean') flags.scripts = obj.scripts;
        if (typeof obj.quality === 'boolean') flags.quality = obj.quality;
      }
    } catch (e) {
      emit('read inject-mode.json failed, assuming both on: ' + e);
    }
    return flags;
  }

  // ---------------------------------------------------------------------------
  // 内置脚本：userscript.bundle.embedded.js 把它挂到 window 上
  // （gzip + base64，构建时生成，约 0.5MB）
  // ---------------------------------------------------------------------------
  function embeddedRaw() {
    try {
      var e = window.__DY_EMBEDDED_BUNDLE__;
      if (e && typeof e.b64 === 'string' && e.b64.length > 1000) return e;
    } catch (e) { }
    return null;
  }

  function embeddedVersion() {
    var e = embeddedRaw();
    return e && typeof e.version === 'number' ? e.version : 0;
  }

  function gunzipBase64(b64) {
    try {
      var zlib = nodeRequire('zlib');
      var buf = Buffer.from(b64, 'base64');
      return zlib.gunzipSync(buf).toString('utf8');
    } catch (e) {
      emit('gunzip embedded bundle failed: ' + e);
      return null;
    }
  }

  // 从外部文件里读版本号（bundle 第一行附近有 __DY_BUNDLE_VERSION__）
  function versionOf(src) {
    if (typeof src !== 'string') return 0;
    var m = src.match(/__DY_BUNDLE_VERSION__\s*=\s*(\d+)/);
    return m ? parseInt(m[1], 10) : 0;
  }

  function readExternalBundle() {
    if (!nodeRequire) return null;
    try {
      var fs = nodeRequire('fs');
      var path = nodeRequire('path');
      var dir = appDataDir();
      if (!dir) return null;
      var file = path.join(dir, 'userscript.bundle.js');
      if (!fs.existsSync(file)) return null;
      if (fs.statSync(file).size < 1000) return null;
      return fs.readFileSync(file, 'utf8');
    } catch (e) {
      emit('read external bundle failed: ' + e);
      return null;
    }
  }

  // 取新者：外部版本 > 内置版本 才用外部，否则用内置。
  // 两者都没有才返回 null（此时跳过，不影响页面）。
  function pickBundle() {
    var ext = readExternalBundle();
    var extVer = ext ? versionOf(ext) : 0;
    var embVer = embeddedVersion();

    if (ext && extVer > embVer) {
      emit('using external bundle (v' + extVer + ' > embedded v' + embVer + ')');
      return { src: ext, source: 'external', version: extVer };
    }

    var emb = embeddedRaw();
    if (emb) {
      var src = gunzipBase64(emb.b64);
      if (src) {
        var note = ext
          ? ('external v' + extVer + ' not newer than embedded v' + embVer + ', using embedded')
          : ('no external bundle, using embedded v' + embVer);
        emit(note + (emb.scriptName ? ' [' + emb.scriptName + ' ' + emb.scriptVersion + ']' : ''));
        return { src: src, source: 'embedded', version: embVer };
      }
    }

    if (ext) {
      emit('embedded unavailable, falling back to external v' + extVer);
      return { src: ext, source: 'external', version: extVer };
    }

    return null;
  }

  function isTargetPage() {
    try {
      if (typeof location === 'undefined') return false;
      if (location.protocol !== 'https:' && location.protocol !== 'http:') return false;
      if (location.hostname.indexOf('douyin.com') < 0 && location.hostname.indexOf('iesdouyin.com') < 0) return false;
      // 编辑器 / 创作者后台不注入（与用户脚本的 @exclude 一致）
      if (location.hostname.indexOf('creator.douyin.com') >= 0) return false;
      return true;
    } catch (e) { return false; }
  }

  var state = readFlags();

  // 暴露给页面：画质强制器用 isQualityEnabled() 决定自己要不要干活。
  // 这样"只装脚本"模式下，画质强制器即使混在 preload 里也会安静退出。
  function installFlagsApi() {
    try {
      window.__DY_FLAGS__ = {
        scripts: !!state.scripts,
        quality: !!state.quality,
        isScriptsEnabled: function () { return !!state.scripts; },
        isQualityEnabled: function () { return !!state.quality; },
      };
    } catch (e) { }
  }

  // preload 比油猴的 document-start 更早：这时 document.documentElement 还是 null，
  // 而 domutils 的 addStyle 在 document.head 不存在时会读 documentElement.childNodes，
  // 于是脚本刚跑就抛 "Cannot read properties of null (reading 'childNodes')"。
  // 所以必须等到 <html> 出现，但又要尽量早（页面自己的脚本还没跑）。
  function domUsable() {
    try { return !!(document && document.documentElement); } catch (e) { return false; }
  }

  var MAX_WAIT_ROUNDS = 1000;   // 1000 × 4ms ≈ 4s，够 HTML 解析开头
  var WAIT_STEP_MS = 4;

  function runScripts() {
    if (!state.scripts) {
      emit('scripts disabled by inject-mode.json, skipped');
      return;
    }
    if (!isTargetPage()) return;
    if (window.__DY_US_BOOTED__ || window.__DY_US_PENDING__) return;
    window.__DY_US_PENDING__ = true;

    var picked = pickBundle();
    if (!picked || !picked.src) {
      emit('no bundle available (embedded + external both missing), skipped');
      return;
    }
    var src = picked.src;
    var sourceTag = picked.source + ' v' + picked.version;

    var rounds = 0;
    var startedAt = 0;

    function attempt() {
      if (window.__DY_US_BOOTED__) return;

      if (!domUsable()) {
        rounds++;
        if (rounds > MAX_WAIT_ROUNDS) {
          emit('gave up waiting for <html>, skipped (url=' + location.href + ')');
          return;
        }
        setTimeout(attempt, WAIT_STEP_MS);
        return;
      }

      window.__DY_US_BOOTED__ = true;
      startedAt = Date.now();
      try {
        // 直接 eval：preload 与页面同上下文，脚本会挂在页面的 window 上
        (0, eval)(src);
        emit('bundle executed [' + sourceTag + '] after ' + (rounds * WAIT_STEP_MS) + 'ms wait, ' +
          (Date.now() - startedAt) + 'ms exec, url=' + location.href);
      } catch (e) {
        emit('bundle failed [' + sourceTag + ']: ' + (e && e.stack ? e.stack : e));
      }
    }

    attempt();
  }

  try { installNativeDownloadBridge(); } catch (e) { emit('native bridge boot error: ' + e); }
  try { installUserGestureBridge(); } catch (e) { emit('user-gesture bridge boot error: ' + e); }
  try { installPlayerRegistry(); } catch (e) { emit('player registry boot error: ' + e); }
  installFlagsApi();
  try { runScripts(); } catch (e) { emit('boot error: ' + e); }
})();
/* ====== LOADER-END ====== */
