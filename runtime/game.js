/**
 * 《奶油捏捏消》(code_5 / wxea7d98de649f5f58) 微信 / 抖音小游戏统一入口
 * 加载顺序：Intl 兜底 → runtime → share-bootstrap → pixi-adapter → game-bundle
 */
var _runtime = require('./runtime.js');

var _diagMsgs = [];
var _diagStart = Date.now();

function _flushDiag() {
  try {
    var api = _runtime.getNativePlatformApi();
    if (api && typeof api.setStorageSync === 'function') {
      api.setStorageSync('code5_boot_diag', _diagMsgs.slice(-30).join('\n'));
    }
  } catch (_) {}
}

function _diag(msg) {
  _diagMsgs.push('[' + (Date.now() - _diagStart) + 'ms] ' + msg);
  _flushDiag();
}

function _showDiag() {
  try {
    var api = _runtime.getNativePlatformApi();
    if (api && api.showModal) {
      var tail = _diagMsgs.length > 24 ? _diagMsgs.slice(-24) : _diagMsgs.slice();
      api.showModal({ title: '启动诊断', content: tail.join('\n'), showCancel: false });
    }
  } catch (_) {}
}

// 桥接宿主 API（tt/ks/wx）到 globalThis 与 GameGlobal，确保真机 IIFE 沙箱中 @gp/publish-sdk 与业务层 100% 稳定识别宿主
try {
  var _rtHost = typeof globalThis !== 'undefined' ? globalThis : (typeof GameGlobal !== 'undefined' ? GameGlobal : null);
  if (_rtHost) {
    if (typeof tt !== 'undefined' && tt && !_rtHost.tt) _rtHost.tt = tt;
    if (typeof ks !== 'undefined' && ks && !_rtHost.ks) _rtHost.ks = ks;
    if (typeof wx !== 'undefined' && wx && !_rtHost.wx) _rtHost.wx = wx;
  }
  if (typeof GameGlobal !== 'undefined') {
    if (typeof tt !== 'undefined' && tt && !GameGlobal.tt) GameGlobal.tt = tt;
    if (typeof ks !== 'undefined' && ks && !GameGlobal.ks) GameGlobal.ks = ks;
    if (typeof wx !== 'undefined' && wx && !GameGlobal.wx) GameGlobal.wx = wx;
  }
} catch (_) {}

// 鸿蒙无 ICU，必须在 adapter 之前挂空 Intl
if (typeof Intl === 'undefined') {
  var _g0 =
    typeof globalThis !== 'undefined'
      ? globalThis
      : typeof GameGlobal !== 'undefined'
        ? GameGlobal
        : {};
  try { _g0.Intl = {}; } catch (_) {}
  try { if (typeof GameGlobal !== 'undefined') GameGlobal.Intl = {}; } catch (_) {}
}

try {
  if (typeof GameGlobal !== 'undefined') {
    GameGlobal.__code5Diag = _diag;
    GameGlobal.onError = function (msg) {
      _diag('onError:' + msg);
      _showDiag();
    };
    GameGlobal.onUnhandledRejection = function (ev) {
      _diag('unhandledRej:' + ((ev && ev.reason) || ev));
    };
  }
} catch (_) {}

_diag('platform=' + _runtime.detectMinigamePlatform());

try {
  require('./share-bootstrap.js');
  _diag('share-bootstrap-ok');
} catch (e) {
  _diag('share-bootstrap-warn:' + e);
}

try {
  require('./pixi-adapter/index');
  _diag('pixi-adapter-ok');
} catch (e) {
  _diag('pixi-adapter-fail:' + e);
  _showDiag();
}

try {
  require('./game-bundle.js');
  _diag('bundle-loaded');
} catch (e) {
  _diag('bundle-fail:' + e);
  _showDiag();
}

// 静默预加载本地音频分包（不阻塞首屏渲染，0画质损失）
try {
  var _apiSub = _runtime.getNativePlatformApi();
  if (_apiSub && typeof _apiSub.loadSubpackage === 'function') {
    _apiSub.loadSubpackage({
      name: 'audio',
      success: function () { _diag('subpkg-audio-ok'); },
      fail: function (err) { _diag('subpkg-audio-warn:' + JSON.stringify(err || {})); },
    });
  }
} catch (_) {}

// 多路补踢兜底（防止部分华为/鸿蒙机型首帧 rAF 未触发）
setTimeout(function () {
  if (typeof GameGlobal !== 'undefined' && typeof GameGlobal.__code5KickBoot === 'function') {
    try { GameGlobal.__code5KickBoot(); } catch (_) {}
  }
}, 400);

setTimeout(function () {
  if (typeof GameGlobal !== 'undefined' && !GameGlobal.__gameRendered) {
    _diag('6s-timeout-not-rendered');
    _showDiag();
  }
}, 6000);
