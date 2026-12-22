// X Sade Mod - Zenit eklentisi
// X (Twitter) akisini sadelestirir: sponsorlu gonderiler, sag kenar cubugu
// (trendler, "kimi takip etmeli" onerileri) gizlenir.
(function () {
  'use strict';

  if (!/(^|\.)(x|twitter)\.com$/.test(location.hostname)) {
    return;
  }

  var observer = null;
  var scheduled = false;

  function clean() {
    try {
      // Sponsorlu gonderiler: kapsayiciyi (article) kaldir
      document.querySelectorAll('div[data-testid="placementTracking"]').forEach(function (el) {
        var article = el.closest('article');
        if (article) {
          article.remove();
        } else {
          el.remove();
        }
      });

      // Sag kenar cubugu: trendler, oneriler (yer kaplamasin diye gizle)
      document.querySelectorAll('[data-testid="sidebarColumn"]').forEach(function (el) {
        el.style.display = 'none';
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
        document.querySelectorAll('[data-testid="sidebarColumn"]').forEach(function (el) {
          el.style.display = '';
        });
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
