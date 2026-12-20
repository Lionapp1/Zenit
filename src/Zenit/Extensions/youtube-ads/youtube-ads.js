// YouTube Reklam Engelleyici - Zenit eklentisi
(function () {
  'use strict';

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

  function removeAds(root) {
    if (!root.querySelectorAll) {
      return;
    }
    AD_SELECTORS.forEach(function (selector) {
      root.querySelectorAll(selector).forEach(function (el) {
        el.remove();
      });
    });
  }

  function skipVideoAd() {
    var player = document.querySelector('.html5-video-player.ad-showing');
    if (!player) {
      return;
    }

    var video = player.querySelector('video');
    if (video && isFinite(video.duration) && video.duration > 0) {
      video.currentTime = video.duration; // reklamı sona sar
      video.play();
    }

    var skipButton = player.querySelector(
      '.ytp-ad-skip-button, .ytp-skip-ad-button, .ytp-ad-skip-button-modern');
    if (skipButton) {
      skipButton.click();
    }

    var closeButton = player.querySelector('.ytp-ad-overlay-close-button');
    if (closeButton) {
      closeButton.click();
    }
  }

  function start() {
    removeAds(document);
    var observer = new MutationObserver(function () {
      removeAds(document);
      skipVideoAd();
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });
    var timer = setInterval(skipVideoAd, 500);

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        observer.disconnect();
        clearInterval(timer);
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
