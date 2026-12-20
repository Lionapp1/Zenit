// Cerez Bildirimi Gizleyici - Zenit eklentisi
// Yaygin cerez/onay katmanlarini kaldirir; yalnizca kaldirdiginda kilitli
// kaydirmayi acar (sitenin kendi kilitlerine dokunmaz).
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

  function start() {
    clean();
    new MutationObserver(clean).observe(document.documentElement, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
