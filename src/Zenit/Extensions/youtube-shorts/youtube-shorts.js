// YouTube Shorts Gizle - Zenit eklentisi
// YouTube ana sayfa/aboneliklerdeki Shorts raflarini ve kisa video kartlarini gizler.
(function () {
  'use strict';

  if (!/(^|\.)youtube\.com$/.test(location.hostname)) {
    return;
  }

  var SHELF_SELECTORS = [
    'ytd-reel-shelf-renderer',
    'ytd-rich-shelf-renderer[is-shorts]',
    'ytm-reel-shelf-renderer'
  ];

  function clean(root) {
    if (!root.querySelectorAll) {
      return;
    }

    SHELF_SELECTORS.forEach(function (selector) {
      root.querySelectorAll(selector).forEach(function (el) {
        el.remove();
      });
    });

    root.querySelectorAll('a[href^="/shorts/"]').forEach(function (link) {
      var card = link.closest(
        'ytd-rich-item-renderer, ytd-video-renderer, ytd-grid-video-renderer, ytd-compact-video-renderer');
      if (card) {
        card.remove();
      }
    });
  }

  function start() {
    clean(document);
    var observer = new MutationObserver(function () {
      clean(document);
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        observer.disconnect();
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
