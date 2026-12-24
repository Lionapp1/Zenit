// X Sade Mod - Zenit eklentisi
// X (Twitter) akisini sadelestirir: sponsorlu gonderiler, sag kenar cubugu
// (trendler/oneriler) ve X Premium / dogrulama / Grok tanitimlari gizlenir.
// Yalnizca yeni eklenen ogeler toplu halde taranir (tum sayfa tekrar tekrar taranmaz).
(function () {
  'use strict';

  if (!/(^|\.)(x|twitter)\.com$/.test(location.hostname)) {
    return;
  }

  if (window.top !== window) {
    return;
  }

  var observer = null;
  var pending = [];
  var MAX_PENDING = 150;
  var flushTimer = 0;
  var hidden = [];

  function hide(el) {
    if (!el || el.style.display === 'none') {
      return;
    }
    el.style.display = 'none';
    hidden.push(el);
  }

  function cleanScope(root) {
    if (!root || root.nodeType !== 1 || !root.isConnected) {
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

  function flushPending() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];
    for (var i = 0; i < nodes.length; i++) {
      cleanScope(nodes[i]);
    }
  }

  function schedule(root) {
    pending.push(root);
    if (pending.length >= MAX_PENDING) {
      flushPending();
      return;
    }
    if (!flushTimer) {
      flushTimer = setTimeout(flushPending, 250);
    }
  }

  var disabled = false;

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      disabled = true;
      if (observer) {
        observer.disconnect();
        observer = null;
      }
      clearTimeout(flushTimer);
      flushTimer = 0;
      pending = [];
      hidden.forEach(function (el) {
        try {
          el.style.display = '';
        } catch (e) {}
      });
      hidden = [];
    });
  }

  function start() {
    if (disabled) {
      return;
    }
    cleanScope(document.documentElement);
    observer = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) {
            schedule(added[j]);
          }
        }
      }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
