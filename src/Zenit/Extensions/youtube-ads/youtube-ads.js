// YouTube Reklam Engelleyici - Zenit eklentisi (v2)
// Reklam ogelerini gizler, video reklamlari hizla atlar (sessize al + 16x + sona sar).
// Hafif: yalnizca yeni eklenen dugumler taranir, video atlama denetimi zamanlayiclidir.
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  if (!/(^|\.)youtube\.com$/.test(location.hostname)) {
    return;
  }

  var AD_SELECTORS = [
    'ytd-display-ad-renderer',
    'ytd-promoted-sparkles-web-renderer',
    'ytd-promoted-sparkles-text-search-renderer',
    'ytd-promoted-video-renderer',
    'ytd-ad-slot-renderer',
    'ytd-in-feed-ad-layout-renderer',
    'ytd-banner-promo-renderer',
    'ytd-statement-banner-renderer',
    'ytd-player-legacy-desktop-watch-ads-renderer',
    'ytd-action-companion-ad-renderer',
    'ytd-companion-slot-renderer',
    'yt-mealbar-promo-renderer',
    '#masthead-ad',
    '#player-ads',
    'ytd-rich-item-renderer:has(> .ytd-rich-item-renderer > ytd-ad-slot-renderer)',
    'ytd-rich-item-renderer:has(ytd-ad-slot-renderer)',
    'ytd-reel-video-renderer:has(ytd-ad-slot-renderer)',
    'ytd-engagement-panel-section-list-renderer[target-id="engagement-panel-ads"]',
    '.ytp-ad-overlay-slot',
    '.ytp-ad-image-overlay',
    '.ytp-ad-message-container'
  ];
  var AD_SELECTOR = AD_SELECTORS.join(',');
  var SKIP_SELECTORS = [
    '.ytp-ad-skip-button',
    '.ytp-ad-skip-button-modern',
    '.ytp-skip-ad-button',
    '.ytp-ad-skip-button-modern .ytp-ad-skip-button-container',
    'button.ytp-ad-skip-button-modern',
    '.ytp-ad-survey-answer-button'
  ];
  var SKIP_SELECTOR = SKIP_SELECTORS.join(',');

  function injectCss() {
    try {
      if (document.getElementById('zenit-yt-ad-style')) return;
      var style = document.createElement('style');
      style.id = 'zenit-yt-ad-style';
      style.textContent =
        '#masthead-ad,#player-ads,.ytp-ad-overlay-slot,.ytp-ad-image-overlay,.ytp-ad-message-container,' +
        'ytd-display-ad-renderer,ytd-promoted-sparkles-web-renderer,ytd-promoted-sparkles-text-search-renderer,' +
        'ytd-promoted-video-renderer,ytd-ad-slot-renderer,ytd-in-feed-ad-layout-renderer,ytd-banner-promo-renderer,' +
        'ytd-statement-banner-renderer,ytd-action-companion-ad-renderer,ytd-companion-slot-renderer,' +
        'ytd-player-legacy-desktop-watch-ads-renderer,yt-mealbar-promo-renderer,' +
        'ytd-engagement-panel-section-list-renderer[target-id="engagement-panel-ads"]' +
        '{display:none!important;}';
      (document.head || document.documentElement).appendChild(style);
    } catch (e) {}
  }

  function removeIn(root) {
    if (!root || !root.querySelectorAll) return;
    var found;
    try {
      found = root.querySelectorAll(AD_SELECTOR);
    } catch (e) {
      // :has() desteklenmeyen secicilerde tek tek dene
      found = null;
    }
    if (found) {
      for (var i = 0; i < found.length; i++) {
        var el = found[i];
        if (!el || !el.isConnected) continue;
        // Oynatici icindeki yapilari silme; yalnizca gizle (oynatmayi bozabilir)
        if (el.closest && el.closest('#movie_player')) continue;
        el.remove();
      }
    }

    // Basit secicilerle garanti temizleme (yalnizca liste/akistaki slotlar)
    var simple = [
      'ytd-ad-slot-renderer',
      'ytd-promoted-video-renderer',
      'ytd-in-feed-ad-layout-renderer',
      'ytd-display-ad-renderer'
    ];
    for (var s = 0; s < simple.length; s++) {
      var els = root.querySelectorAll ? root.querySelectorAll(simple[s]) : [];
      for (var k = 0; k < els.length; k++) {
        var el2 = els[k];
        if (el2.closest && el2.closest('#movie_player')) continue;
        var slot = el2.closest('ytd-rich-item-renderer,ytd-reel-video-renderer') || el2;
        if (slot && slot.isConnected) slot.remove();
      }
    }
  }

  function dismissEnforcement() {
    // "Reklam engelleyicilere izin verilmiyor" tarzı kutuları kapat
    try {
      var dialogs = document.querySelectorAll('tp-yt-paper-dialog, ytd-enforcement-message-view-model');
      for (var i = 0; i < dialogs.length; i++) {
        var d = dialogs[i];
        var text = (d.innerText || '').toLowerCase();
        if (text.indexOf('ad blocker') !== -1 || text.indexOf('reklam engelley') !== -1 || text.indexOf('izin verilmiyor') !== -1 || text.indexOf('allow youtube ads') !== -1) {
          var close = d.querySelector('#dismiss-button, .yt-spec-button-shape-next, button[aria-label="Dismiss"], button[aria-label="Kapat"]');
          if (close) { close.click(); }
          else { d.remove(); }
          var backdrop = document.querySelector('tp-yt-iron-overlay-backdrop.opened, ytd-popup-container tp-yt-iron-overlay-backdrop');
          if (backdrop) { backdrop.style.display = 'none'; }
        }
      }
    } catch (e) {}
  }

  function skipVideoAd() {
    if (document.hidden) {
      return;
    }

    var player = document.querySelector('.html5-video-player.ad-showing, .html5-video-player.ad-interrupting, #movie_player.ad-showing');
    if (!player) {
      dismissEnforcement();
      return;
    }

    var video = player.querySelector('video');
    if (video) {
      try {
        // Reklami sessize al + hizlandir. Sona sarma yalnizca kisa reklamlarda.
        video.muted = true;
        if (video.playbackRate < 16) {
          video.playbackRate = 16;
        }
        var duration = video.duration;
        // Yalnizca makul reklam suresinde sona sar (yanlis tespitte uzun videoyu bozma)
        if (isFinite(duration) && duration > 0 && duration <= 180 && video.currentTime < duration - 0.1) {
          video.currentTime = duration;
        }
        // Bazi reklamlarda duration NaN olur: hizlandirma yeterli
        if (video.paused) {
          var play = video.play();
          if (play && play.catch) {
            play.catch(function () {});
          }
        }
      } catch (e) {}
    }

    try {
      var skips = player.querySelectorAll(SKIP_SELECTOR);
      for (var i = 0; i < skips.length; i++) {
        skips[i].click();
      }
    } catch (e) {}

    try {
      var close = player.querySelector('.ytp-ad-overlay-close-button, .ytp-ad-overlay-close-container');
      if (close) close.click();
    } catch (e) {}
  }

  var pending = [];
  var MAX_PENDING = 120;
  var flushTimer = 0;

  function flushPending() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];

    for (var i = 0; i < nodes.length; i++) {
      var node = nodes[i];
      if (!node || !node.isConnected || node.nodeType !== 1) {
        continue;
      }
      try {
        if (node.matches && node.matches(AD_SELECTOR)) {
          var slot = node.closest('ytd-rich-item-renderer,ytd-reel-video-renderer') || node;
          slot.remove();
          continue;
        }
        removeIn(node);
      } catch (e) {
        try { removeIn(node); } catch (e2) {}
      }
    }

    skipVideoAd();
  }

  function enqueue(node) {
    pending.push(node);
    if (pending.length >= MAX_PENDING) {
      flushPending();
      return;
    }
    if (!flushTimer) {
      flushTimer = setTimeout(flushPending, 140);
    }
  }

  var observer = null;
  var timer = 0;
  var disabled = false;

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      disabled = true;
      if (observer) {
        observer.disconnect();
        observer = null;
      }
      if (timer) {
        clearInterval(timer);
        timer = 0;
      }
      clearTimeout(flushTimer);
      flushTimer = 0;
      pending = [];
      var style = document.getElementById('zenit-yt-ad-style');
      if (style) style.remove();
    });
  }

  function start() {
    if (disabled) {
      return;
    }
    injectCss();
    removeIn(document);
    skipVideoAd();

    observer = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) {
            enqueue(added[j]);
          }
        }
      }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });

    timer = setInterval(skipVideoAd, 700);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }
})();
