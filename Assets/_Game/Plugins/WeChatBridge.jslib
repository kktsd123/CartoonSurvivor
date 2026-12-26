mergeInto(LibraryManager.library, {
  CSWX_IsWeChat: function () {
    return (typeof wx !== 'undefined' && typeof wx.getSystemInfoSync === 'function') ? 1 : 0;
  },

  CSWX_InitShareMenu: function (titlePtr) {
    if (typeof wx === 'undefined') return;
    var title = UTF8ToString(titlePtr) || '都市割草大作战';
    try {
      if (typeof wx.showShareMenu === 'function') {
        wx.showShareMenu({ withShareTicket: true, menus: ['shareAppMessage', 'shareTimeline'] });
      }
      if (typeof wx.onShareAppMessage === 'function') {
        wx.onShareAppMessage(function () { return { title: title }; });
      }
      if (typeof wx.onShareTimeline === 'function') {
        wx.onShareTimeline(function () { return { title: title }; });
      }
    } catch (e) {}
  },

  CSWX_ShareMessage: function (titlePtr) {
    if (typeof wx === 'undefined' || typeof wx.shareAppMessage !== 'function') return;
    try { wx.shareAppMessage({ title: UTF8ToString(titlePtr) || '都市割草大作战' }); } catch (e) {}
  },

  CSWX_Login: function (goPtr, methodPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var send = function (v) { if (typeof SendMessage === 'function') SendMessage(go, method, v || ''); };
    if (typeof wx === 'undefined' || typeof wx.login !== 'function') { send(''); return; }
    try {
      wx.login({
        timeout: 4000,
        success: function (res) { send((res && res.code) ? res.code : ''); },
        fail: function () { send(''); }
      });
    } catch (e) { send(''); }
  },

  CSWX_StorageGet: function (keyPtr) {
    var val = '';
    if (typeof wx !== 'undefined' && typeof wx.getStorageSync === 'function') {
      try { var raw = wx.getStorageSync(UTF8ToString(keyPtr)); if (typeof raw === 'string') val = raw; } catch (e) {}
    }
    return stringToNewUTF8(val);
  },

  CSWX_StorageSet: function (keyPtr, valPtr) {
    if (typeof wx === 'undefined' || typeof wx.setStorageSync !== 'function') return;
    try { wx.setStorageSync(UTF8ToString(keyPtr), UTF8ToString(valPtr)); } catch (e) {}
  },

  CSWX_ShowRewardedAd: function (unitPtr, goPtr, methodPtr) {
    var unitId = UTF8ToString(unitPtr), go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var done = function (ok) { if (typeof SendMessage === 'function') SendMessage(go, method, ok ? '1' : '0'); };
    if (typeof wx === 'undefined' || typeof wx.createRewardedVideoAd !== 'function' ||
        !unitId || unitId.indexOf('mock') >= 0 || unitId.indexOf('xxxx') >= 0) {
      if (typeof wx !== 'undefined' && typeof wx.showToast === 'function') {
        try { wx.showToast({ title: '体验期免广告直接领奖', icon: 'none', duration: 1300 }); } catch (e) {}
      }
      setTimeout(function () { done(true); }, 180);
      return;
    }
    try {
      GameGlobal.__csAds = GameGlobal.__csAds || {};
      var ad = GameGlobal.__csAds[unitId];
      if (!ad) { ad = wx.createRewardedVideoAd({ adUnitId: unitId }); GameGlobal.__csAds[unitId] = ad; }
      var settled = false;
      var finish = function (ok) {
        if (settled) return;
        settled = true;
        try { ad.offClose(onClose); ad.offError(onErr); } catch (e) {}
        done(ok);
      };
      var onClose = function (res) { finish(!res || !!res.isEnded); };
      var onErr = function () {
        if (typeof wx.showToast === 'function') wx.showToast({ title: '广告暂未就绪，稍后再试', icon: 'none' });
        finish(false);
      };
      ad.onClose(onClose);
      ad.onError(onErr);
      ad.show().catch(function () {
        ad.load().then(function () { return ad.show(); }).catch(function () { onErr(); });
      });
    } catch (e) { done(false); }
  },

  CSWX_VibrateShort: function (stylePtr) {
    if (typeof wx === 'undefined' || typeof wx.vibrateShort !== 'function') return;
    try { wx.vibrateShort({ type: UTF8ToString(stylePtr) || 'medium' }); } catch (e) {}
  },

  CSWX_GetCapsuleRightInset: function () {
    if (typeof wx === 'undefined' || typeof wx.getMenuButtonBoundingClientRect !== 'function' || typeof wx.getSystemInfoSync !== 'function') return 0;
    try {
      var sys = wx.getSystemInfoSync();
      var rect = wx.getMenuButtonBoundingClientRect();
      if (!sys || !rect || !sys.windowWidth || rect.left <= 0) return 0;
      var inset = (sys.windowWidth - rect.left + 8) / sys.windowWidth;
      return Math.max(0, Math.min(0.22, inset));
    } catch (e) { return 0; }
  }
});
