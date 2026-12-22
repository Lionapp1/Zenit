// X Sade Mod - Zenit eklentisi
// X (Twitter) akisini sadelestirir: sponsorlu gonderiler, sag kenar cubugu
// (trendler/oneriler) ve X Premium / dogrulama / Grok tanitimlari gizlenir.
// Yalnizca yeni eklenen ogeler taranir (tum sayfa tekrar tekrar taranmaz).
(function () {
  'use strict';

  if (!/(^|\.)(x|twitter)\.com$/.test(location.hostname)) {
    return;
  }

  if (window.top !== window) {
    return;
  }

  var observer = null;
  var scheduled = false;
  var pending = [];
  var hidden = [];

  function hide(el) {
    if (!el || el.style.display === 'none') {
      return;
    }
    el.style.display = 'none';
    hidden.push(el);
  }

  function cleanScope(root) {
    if (!root || root.nodeType !== 1) {
      return;
    }

    try {
      if (root.matches && root.matches('[data-testid="sidebarColumn"]')) {
        hide(root);
      }

      // Sponsorlu gonderiler: kapsayiciyi (article) kaldir
      root.querySelectorAll('div[data-testid="placementTracking"]').forEach(function (el) {
        var article = el.closest('article');
        (article || el).remove();
      });

      // Sag kenar cubugu: trendler, oneriler, reklam kartlari
      root.querySelectorAll('[data-testid="sidebarColumn"]').forEach(hide);

      // X Premium / dogrulama / Grok tanitimlari
      root.querySelectorAll('a[href^="/i/premium"], a[href^="/i/verified"], a[href="/i/grok"]').forEach(function (link) {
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

  function schedule(root) {
    pending.push(root);
    if (scheduled) {
      return;
    }
    scheduled = true;
    setTimeout(function () {
      scheduled = false;
      var nodes = pending;
      pending = [];
      nodes.forEach(cleanScope);
    }, 250);
  }

  function start() {
    cleanScope(document.documentElement);
    observer = new MutationObserver(function (mutations) {
      mutations.forEach(function (m) {
        m.addedNodes.forEach(function (n) {
          if (n.nodeType === 1) {
            schedule(n);
          }
        });
      });
    });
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
