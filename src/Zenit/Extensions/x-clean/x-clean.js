// X Sade Mod - Zenit eklentisi
// X (Twitter) akisini sadelestirir: sponsorlu gonderiler, sag kenar cubugu
// (trendler/oneriler) ve X Premium / dogrulama / Grok tanitimlari gizlenir.
// Eklenti kapatilinca gizlenen ogeler geri acilir.
(function () {
  'use strict';

  if (!/(^|\.)(x|twitter)\.com$/.test(location.hostname)) {
    return;
  }

  var observer = null;
  var scheduled = false;
  var hidden = [];

  function hide(el) {
    if (!el || el.style.display === 'none') {
      return;
    }
    el.style.display = 'none';
    hidden.push(el);
  }

  function clean() {
    try {
      // Sponsorlu gonderiler: kapsayiciyi (article) kaldir
      document.querySelectorAll('div[data-testid="placementTracking"]').forEach(function (el) {
        var article = el.closest('article');
        (article || el).remove();
      });

      // Sag kenar cubugu: trendler, oneriler, reklam kartlari
      document.querySelectorAll('[data-testid="sidebarColumn"]').forEach(hide);

      // X Premium / dogrulama / Grok tanitimlari
      document.querySelectorAll('a[href^="/i/premium"], a[href^="/i/verified"], a[href="/i/grok"]').forEach(function (link) {
        var card = link.closest('aside, [data-testid="cellInnerDiv"]');
        if (card && !card.querySelector('article')) {
          hide(card);
        } else {
          hide(link);
        }
      });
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
    }, 500);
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
        hidden.forEach(function (el) {
          try {
            el.style.display = '';
          } catch (e) {}
        });
        hidden = [];
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
