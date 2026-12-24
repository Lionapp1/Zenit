// YouTube Reklam Engelleyici - Zenit eklentisi
// Reklam ogelerini yalnizca yeni eklenen dugumlerde arar; sayfanin tamami her
// degisimde taranmaz. Video reklamini atlama denetimi hafif bir zamanlayicidir.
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
    'ytd-promoted-video-renderer',
    'ytd-ad-slot-renderer',
    'ytd-in-feed-ad-layout-renderer',
    'ytd-banner-promo-renderer',
    '#masthead-ad',
    '#player-ads',
    '.ytp-ad-overlay-slot',
    '.ytp-ad-image-overlay'
  ];
  var AD_SELECTOR = AD_SELECTORS.join(',');
  var SKIP_BUTTON_SELECTOR = '.ytp-ad-skip-button, .ytp-ad-skip-button-modern, .ytp-skip-ad-button';
  var CLOSE_BUTTON_SELECTOR = '.ytp-ad-overlay-close-button';

  function removeIn(root) {
    var found;
    try {
      found = root.querySelectorAll(AD_SELECTOR);
    } catch (e) {
      return;
    }
    for (var i = 0; i < found.length; i++) {
      if (found[i].isConnected) {
        found[i].remove();
      }
    }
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
          node.remove();
          continue;
        }
        if (node.querySelectorAll) {
          removeIn(node);
        }
      } catch (e) {}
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

  function skipVideoAd() {
    if (document.hidden) {
      return;
    }
    var player = document.querySelector('.html5-video-player.ad-showing');
    if (!player) {
      return;
    }

    var video = player.querySelector('video');
    if (video) {
      try {
        var duration = video.duration;
        if (isFinite(duration) && duration > 0) {
          if (video.currentTime < duration - 0.35) {
            video.currentTime = duration;
          }
          if (video.paused) {
            var play = video.play();
            if (play && play.catch) {
              play.catch(function () {});
            }
          }
        }
      } catch (e) {}
    }

    var skipButton = player.querySelector(SKIP_BUTTON_SELECTOR);
    if (skipButton) {
      try {
        skipButton.click();
      } catch (e) {}
    }

    var closeButton = player.querySelector(CLOSE_BUTTON_SELECTOR);
    if (closeButton) {
      try {
        closeButton.click();
      } catch (e) {}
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
    });
  }

  function start() {
    if (disabled) {
      return;
    }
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
