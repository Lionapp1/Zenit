// Cerez Bildirimi Gizleyici - Zenit eklentisi
// Yaygin cerez/onay katmanlarini kaldirir. Yeni eklenen ogeler kucuk partiler
// halinde ve gecikmeli islenir; boylece video oynatimi sirasinda ana is parcacigi mesgul edilmez.
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  var SELECTORS = [
    '#onetrust-banner-sdk',
    '#onetrust-consent-sdk',
    '.onetrust-pc-dark-filter',
    '#CybotCookiebotDialog',
    '#CybotCookiebotDialogBodyUnderlay',
    '#qc-cmp2-container',
    '.qc-cmp2-container',
    '#cookie-banner',
    '.cookie-banner',
    '.cookie-consent',
    '#cookie-consent',
    '#cookieConsent',
    '#gdpr-banner',
    '.gdpr-banner',
    '.cc-window',
    '.cc-banner',
    '.fc-consent-root',
    '#didomi-host',
    '.didomi-popup-container',
    '#usercentrics-root',
    '#cmpbox',
    '#cmpbox2',
    '.cmp-container',
    '[id^="sp_message_container_"]'
  ].join(',');

  var SKIP_TAGS = {
    SCRIPT: 1,
    STYLE: 1,
    SVG: 1,
    VIDEO: 1,
    AUDIO: 1,
    CANVAS: 1,
    NOSCRIPT: 1,
    TEMPLATE: 1
  };

  function unlockScroll() {
    try {
      if (document.body && getComputedStyle(document.body).overflow === 'hidden') {
        document.body.style.overflow = '';
      }
      if (document.documentElement && getComputedStyle(document.documentElement).overflow === 'hidden') {
        document.documentElement.style.overflow = '';
      }
    } catch (e) {}
  }

  // Bir dugumdeki onay katmanlarini kaldirir; kac oge kaldirildigini doner.
  function cleanNode(root) {
    if (!root || root.nodeType !== 1) {
      return 0;
    }

    var removed = 0;
    try {
      if (root.matches && root.matches(SELECTORS)) {
        root.remove();
        return 1;
      }

      if (!root.childElementCount || !root.querySelectorAll || SKIP_TAGS[root.tagName]) {
        return 0;
      }

      root.querySelectorAll(SELECTORS).forEach(function (el) {
        if (el.isConnected) {
          el.remove();
          removed++;
        }
      });
    } catch (e) {
      // Yoksay
    }

    return removed;
  }

  var pending = [];
  var MAX_PENDING = 150;
  var flushTimer = 0;

  function flushPending() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];

    var removed = 0;
    for (var i = 0; i < nodes.length; i++) {
      var node = nodes[i];
      if (!node || !node.isConnected) {
        continue;
      }
      removed += cleanNode(node);
    }

    if (removed > 0) {
      unlockScroll();
    }
  }

  function enqueue(node) {
    pending.push(node);
    if (pending.length >= MAX_PENDING) {
      flushPending();
      return;
    }
    if (!flushTimer) {
      flushTimer = setTimeout(flushPending, 160);
    }
  }

  var domObserver = null;

  var disabled = false;

  // Temizlik kaydini betik yuklenirken (senkron) yap: sayfa hazir olmadan
  // kapatilsa bile dinleyiciler ve zamanlayicilar temizlenir.
  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      disabled = true;
      if (domObserver) {
        domObserver.disconnect();
        domObserver = null;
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
    var initial = cleanNode(document.documentElement);
    if (initial > 0) {
      unlockScroll();
    }

    domObserver = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) {
            enqueue(added[j]);
          }
        }
      }
    });
    domObserver.observe(document.documentElement || document, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }
})();
