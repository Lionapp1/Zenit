// Cerez Bildirimi Gizleyici - Zenit eklentisi
// Yaygin cerez/onay katmanlarini kaldirir. Gozlemci 400 ms'de bir calisir
// (her DOM degisiminde degil) ve eklenti kapatilinca durur.
(function () {
  'use strict';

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

  var observer = null;
  var scheduled = false;

  function clean() {
    try {
      var removed = 0;
      document.querySelectorAll(SELECTORS).forEach(function (el) {
        el.remove();
        removed++;
      });

      if (removed > 0) {
        if (document.body && getComputedStyle(document.body).overflow === 'hidden') {
          document.body.style.overflow = '';
        }
        if (document.documentElement && getComputedStyle(document.documentElement).overflow === 'hidden') {
          document.documentElement.style.overflow = '';
        }
      }
    } catch (e) {
      // Yoksay
    }
  }

  function scheduleClean() {
    if (scheduled) {
      return;
    }
    scheduled = true;
    setTimeout(function () {
      scheduled = false;
      clean();
    }, 400);
  }

  function start() {
    clean();
    observer = new MutationObserver(scheduleClean);
    observer.observe(document.documentElement, { childList: true, subtree: true });

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        if (observer) {
          observer.disconnect();
          observer = null;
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
