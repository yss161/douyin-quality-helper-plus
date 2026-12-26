'use strict';
/**
 * payload.js 单测（v0.5）：验证 MANUAL_SWITCH 的创建/拉高/降级逻辑，
 * 以及首个视频活动播放器 curDefinition=null 时的 gearClarity 安全占位逻辑。
 * 用法: node test-payload.js
 */
const fs = require('fs');
const path = require('path');
const vm = require('vm');

const src = fs.readFileSync(path.join(__dirname, '..', 'injector', 'payload.js'), 'utf8');
const logs = [];
const data = new Map();
const listeners = {};

function Storage() { }
Storage.prototype.getItem = function (k) { return this.__d.has(k) ? this.__d.get(k) : null; };
Storage.prototype.setItem = function (k, v) { this.__d.set(k, String(v)); };
Storage.prototype.removeItem = function (k) { this.__d.delete(k); };

function makePlayer(overrides) {
  const player = Object.assign({
    isUserActive: true,
    curDefinition: { definition: '1', bitrate: 1000 },
    video: { paused: false, ended: false, readyState: 4 },
    root: {
      isConnected: true,
      getBoundingClientRect: () => ({ top: 0, bottom: 800, left: 0, right: 1000, width: 1000, height: 800 }),
    },
    emitCalls: [],
    emit(name) { this.emitCalls.push(name); },
  }, overrides || {});
  return player;
}

let activePlayer = null;
const sandbox = {
  console: { log: (...a) => logs.push(a.join(' ')) },
  document: {
    readyState: 'loading',
    documentElement: { clientHeight: 1000, clientWidth: 1000 },
    addEventListener: (t, f) => { listeners[t] = f; },
  },
  innerHeight: 1000,
  innerWidth: 1000,
  setInterval: (f) => { sandbox.__tick = f; return 0; },
  clearInterval: () => { },
  setTimeout, clearTimeout, JSON, Date, Array, Object, String, Number, parseInt, isNaN, RegExp, Error,
};
sandbox.window = sandbox;
sandbox.self = sandbox;
sandbox.location = { href: 'https://www.douyin.com/' };
sandbox.sessionStorage = Object.create(Storage.prototype);
sandbox.sessionStorage.__d = data;

// the userscript stores its panel values under this localStorage key
const localData = new Map();
sandbox.localStorage = Object.create(Storage.prototype);
sandbox.localStorage.__d = localData;

const ctx = vm.createContext(sandbox);
vm.runInContext(src, ctx, { filename: 'payload.js' });

let pass = true;
function check(name, cond, extra) {
  console.log((cond ? 'PASS  ' : 'FAIL  ') + name + (cond || extra === undefined ? '' : '  <' + extra + '>'));
  if (!cond) pass = false;
}
const j = (o) => JSON.stringify(o);
const get = () => JSON.parse(data.get('MANUAL_SWITCH'));
const tick = () => sandbox.__tick && sandbox.__tick();
const now = () => sandbox.__dyForceNow && sandbox.__dyForceNow();

// --- 用例 1：键不存在且还没有活动播放器 -> 创建最高 gearType，但 gearClarity 先写安全值 '0' ---
let v = get();
check('键不存在时主动创建', !!v);
check('创建为 4K gearType=-2', v.gearType === -2, String(v.gearType));
check('无活动播放器时 gearClarity 安全占位=0', v.gearClarity === '0', v.gearClarity);
check('创建为 gearName=超清 4K', v.gearName === '超清 4K', v.gearName);
check('done=1', v.done === 1, String(v.done));

// --- 首个视频保护：活动播放器 curDefinition=null -> 保持 gearType=-2，gearClarity='0' ---
activePlayer = makePlayer({ curDefinition: null });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['adapt_lowest_4_1'] }));
now();
v = get();
check('首个视频拉高 gearType=-2', v.gearType === -2, String(v.gearType));
check('首个视频 gearClarity 保持安全值 0', v.gearClarity === '0', v.gearClarity);
check('首个视频不触发 UpdateSyncText', activePlayer.emitCalls.length === 0, String(activePlayer.emitCalls.length));

// 已有 gearClarity='20' 的旧状态遇到首个视频 -> 降回 '0' 防组件抛错，gearType 不变
data.set('MANUAL_SWITCH', j({ gearType: -2, gearClarity: '20', gearName: '超清 4K', qualityType: 20, done: 1 }));
now();
v = get();
check('首个视频把旧的 gearClarity=20 降为 0', v.gearClarity === '0', v.gearClarity);
check('降级时 gearType 仍为 -2', v.gearType === -2, String(v.gearType));

// 活动播放器就绪（curDefinition 存在）-> gearClarity 升级为 20 并通知刷新文字
activePlayer = makePlayer({ curDefinition: { definition: '1', bitrate: 1000 } });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
now();
v = get();
check('播放器就绪后 gearClarity 升级为 20', v.gearClarity === '20', v.gearClarity);
check('升级后 gearType 仍为 -2', v.gearType === -2, String(v.gearType));
check('升级后通知更新按钮文字', activePlayer.emitCalls.includes('UpdateSyncText'), activePlayer.emitCalls.join(','));

// --- 用例 2：被重置为智能 -> 应拉回 4K ---
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1 }));
now();
v = get();
check('智能被拉回 4K', v.gearType === -2, String(v.gearType));
check('播放器就绪时 gearClarity=20', v.gearClarity === '20', v.gearClarity);

// --- 用例 3：已是 4K -> 不动 ---
data.set('MANUAL_SWITCH', j({ gearType: -2, gearClarity: '20', gearName: '超清 4K', qualityType: 20, done: 1, clarityReal: ['adapt_lowest_4_1'] }));
const before = data.get('MANUAL_SWITCH');
now();
check('已是 4K 不重复写入', data.get('MANUAL_SWITCH') === before);

// --- 用例 4：clarityReal 表明只有 1080P -> 不干预 ---
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['normal_1080_0', 'normal_720_0', 'low_540_0'] }));
now();
v = get();
check('1080P-only 不硬塞 4K', v.gearType === 0, String(v.gearType));

// --- 用例 5：clarityReal 只有 1440 -> 拉到 2K ---
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['normal_1080_0', 'adapt_lowest_1440_1'] }));
now();
v = get();
check('2K-only 拉到 2K', v.gearType === -1, String(v.gearType));
check('2K-only gearClarity=10', v.gearClarity === '10', v.gearClarity);

// --- 用例 6：clarityReal 有 4K -> 拉 4K ---
data.set('MANUAL_SWITCH', j({ gearType: 5, gearClarity: '5', gearName: '高清 1080P', qualityType: 1, done: 1, clarityReal: ['normal_1080_0', 'adapt_lowest_4_1'] }));
now();
v = get();
check('有 4K 时拉 4K', v.gearType === -2, String(v.gearType));

// --- 用例 8：clarityReal 含 HDR 4K 档 -> 应使用 HDR 档 ---
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['normal_1080_0', 'adapt_lowest_hdr_4_1'] }));
now();
v = get();
check('有 HDR 档时用 gearType=-3', v.gearType === -3, String(v.gearType));
check('有 HDR 档时用 gearClarity=30', v.gearClarity === '30', v.gearClarity);

// --- 用例 9：普通 4K 档（无 HDR）-> 用非 HDR 4K，避免旧版常量表不认识 -3 ---
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['normal_1080_0', 'adapt_lowest_4_1'] }));
now();
v = get();
check('普通 4K 用 gearType=-2', v.gearType === -2, String(v.gearType));

// --- 用例 10：损坏数据不抛 ---
data.set('MANUAL_SWITCH', '{"broken');
let threw = false;
try { now(); } catch (e) { threw = true; }
check('损坏数据不抛异常', !threw);

// --- 用例 11：用户在"抖音优化"里选了 1080P -> 本工具让位，不拉回 4K ---
localData.clear();
localData.set('dy-userscript::GM_Panel', j({ chooseVideoDefinition: 1 }));
data.set('MANUAL_SWITCH', j({ gearType: 1, gearClarity: '5', gearName: '高清 1080P', qualityType: 1, done: 1, clarityReal: ['adapt_lowest_4_1'] }));
now();
v = get();
check('用户选定 1080P 时让位', v.gearType === 1, String(v.gearType));

// --- 用例 12：用户选"无"（-999）-> 仍然强制最高档 ---
localData.set('dy-userscript::GM_Panel', j({ chooseVideoDefinition: -999 }));
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['adapt_lowest_4_1'] }));
now();
v = get();
check('用户选"无"时仍强制 4K', v.gearType === -2, String(v.gearType));

// --- 用例 13：没装优化脚本（localStorage 无该键）-> 照常强制 ---
localData.clear();
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['adapt_lowest_4_1'] }));
now();
v = get();
check('无优化脚本时仍强制 4K', v.gearType === -2, String(v.gearType));

// --- 用例 14：HDR + 首个视频未就绪 -> gearType=-3 但 gearClarity 安全占位 '0' ---
activePlayer = makePlayer({ curDefinition: null });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
data.set('MANUAL_SWITCH', j({ gearType: 0, gearClarity: '0', gearName: '', qualityType: 0, done: 1, clarityReal: ['adapt_lowest_hdr_4_1'] }));
now();
v = get();
check('HDR + 未就绪仍选 gearType=-3', v.gearType === -3, String(v.gearType));
check('HDR + 未就绪 gearClarity 安全占位=0', v.gearClarity === '0', v.gearClarity);

// 切到正常播放器后 -> 恢复 HDR gearClarity='30' 并通知刷新
activePlayer = makePlayer({ curDefinition: { definition: '1', bitrate: 1000 } });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
now();
v = get();
check('HDR 切换就绪播放器后 gearClarity=30', v.gearClarity === '30', v.gearClarity);
check('HDR 切换后通知刷新按钮文字', activePlayer.emitCalls.includes('UpdateSyncText'));

// --- 用例 15：定时巡检也能完成 safe -> 真实档位切换 ---
if (listeners.DOMContentLoaded) {
  const onReady = listeners.DOMContentLoaded;
  listeners.DOMContentLoaded = null;
  onReady();
}
activePlayer = makePlayer({ curDefinition: null });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
data.set('MANUAL_SWITCH', j({ gearType: -2, gearClarity: '20', gearName: '超清 4K', qualityType: 20, done: 1 }));
tick();
check('巡检发现首个视频未就绪时降为 gearClarity=0', get().gearClarity === '0', get().gearClarity);
activePlayer = makePlayer({ curDefinition: { definition: '1', bitrate: 1000 } });
sandbox.__DY_PLAYER_REGISTRY__ = { list: [activePlayer] };
tick();
v = get();
check('巡检发现播放器就绪后恢复 gearClarity=20', v.gearClarity === '20', v.gearClarity);
check('巡检恢复后通知刷新按钮文字', activePlayer.emitCalls.includes('UpdateSyncText'));

console.log('\n--- 日志 ---');
logs.slice(0, 16).forEach(l => console.log('  ' + l));
console.log('\n结果: ' + (pass ? '全部通过' : '存在失败'));
process.exit(pass ? 0 : 1);