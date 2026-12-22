// Cerez Bildirimi Gizleyici - Zenit eklentisi
// Yaygin cerez/onay katmanlarini kaldirir. Yalnizca yeni eklenen ogeler
// incelenir; tum sayfa her degisimde taranmaz.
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

  // Bir düğümdeki onay katmanlarını kaldırır; kaç öğe kaldırıldığını döner.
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

      root.querySelectorAll(SELECTORS).forEach(function (el) {
        el.remove();
        removed++;
      });
    } catch (e) {
      // Yoksay
    }

    return removed;
  }

  var domObserver = null;

  function start() {
    var initial = cleanNode(document.documentElement);
    if (initial > 0) {
      unlockScroll();
    }

    domObserver = new MutationObserver(function (mutations) {
      var removed = 0;
      mutations.forEach(function (m) {
        m.addedNodes.forEach(function (n) {
          if (n.nodeType === 1) {
            removed += cleanNode(n);
          }
        });
      });

      if (removed > 0) {
        unlockScroll();
      }
    });
    domObserver.observe(document.documentElement, { childList: true, subtree: true });

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        if (domObserver) {
          domObserver.disconnect();
          domObserver = null;
        }
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
