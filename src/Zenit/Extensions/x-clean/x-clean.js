// X Sade Mod - Zenit eklentisi (v2)
// X (Twitter) akisini sadelestirir: sponsorlu gonderiler ve Premium/Grok/Doğrulama
// tanitimlari gizlenir. "Neler Oluyor" ve "Kimi takip etmeli" gibi faydali
// sag panel bolumleri gorunur kalir.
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
    if (!el || !el.style || el.style.display === 'none') {
      return;
    }
    el.style.display = 'none';
    hidden.push(el);
  }

  function isPromoLink(link) {
    if (!link || !link.getAttribute) {
      return false;
    }
    var href = link.getAttribute('href') || '';
    if (!href) return false;
    // Premium / dogrulama / Grok / isletme tanitimlari
    if (href.indexOf('/i/premium_sign_up') === 0) return true;
    if (href.indexOf('/i/premium') === 0) return true;
    if (href.indexOf('/i/verified-orgs-signup') === 0) return true;
    if (href.indexOf('/i/verified-choose') === 0) return true;
    if (href === '/i/grok' || href.indexOf('/i/grok?') === 0) return true;
    if (href.indexOf('/i/monetization') === 0) return true;
    if (href.indexOf('/i/ads') === 0) return true;
    return false;
  }

  function cleanScope(root) {
    if (!root || root.nodeType !== 1 || !root.isConnected) {
      return;
    }

    try {
      // Sponsorlu gonderiler: kapsayiciyi (article) kaldir
      var placements = root.querySelectorAll ? root.querySelectorAll('div[data-testid="placementTracking"]') : [];
      placements.forEach(function (el) {
        var article = el.closest('article');
        (article || el).remove();
      });
      // Kimi zaman kendisi placementTracking olur
      if (root.matches && root.matches('div[data-testid="placementTracking"]')) {
        var selfArticle = root.closest('article');
        (selfArticle || root).remove();
        return;
      }

      // Sag kenar cubugu icindeki SADECE tanitim kartlarini gizle
      // (Neler Oluyor / Kimi takip etmeli gibi bolumler kalir)
      var promoLinks = root.querySelectorAll ? root.querySelectorAll(
        'a[href^="/i/premium_sign_up"], a[href^="/i/premium"], a[href^="/i/verified-orgs-signup"], a[href^="/i/verified-choose"], a[href="/i/grok"], a[href^="/i/monetization"]'
      ) : [];
      promoLinks.forEach(function (link) {
        // Sol menudeki nav butonuysa sadece linki gizle
        var nav = link.closest('nav');
        if (nav) {
          hide(link.closest('a') || link);
          return;
        }

        // Sag paneldeyse kart/modulu gizle (article icindeki normal linklere dokunma)
        var card = link.closest('aside') ||
                   link.closest('[data-testid="cellInnerDiv"]') ||
                   link.closest('[data-testid="card.wrapper"]');
        if (card && !card.querySelector('article[data-testid="tweet"]')) {
          hide(card);
        } else {
          // Dogrudan gorunen buton/kutu
          var box = link.closest('div[role="complementary"] > div > div') || link.closest('section');
          if (box && !box.querySelector('article[data-testid="tweet"]')) {
            hide(box);
          } else {
            hide(link);
          }
        }
      });

      // Sag panelde "Subscribe to Premium" / "Premium'a Abone Ol" gibi baslikli kutular
      var asideBoxes = root.querySelectorAll ? root.querySelectorAll('[data-testid="sidebarColumn"] aside, [data-testid="sidebarColumn"] [data-testid="cellInnerDiv"]') : [];
      asideBoxes.forEach(function (box) {
        try {
          if (!box.isConnected || box.style.display === 'none') return;
          // Trends / who-to-follow / search modullerini koru
          if (box.querySelector('[data-testid="trend"]')) return;
          if (box.querySelector('[data-testid="UserCell"]')) return;
          if (box.querySelector('[data-testid="SearchBox_Search_Input"]')) return;
          if (box.querySelector('a[href="/explore/tabs/for-you"]')) return; // "Daha fazla goster" trends
          // Icerisinde promo linki varsa gizle
          var links = box.querySelectorAll('a[href]');
          for (var i = 0; i < links.length; i++) {
            if (isPromoLink(links[i])) {
              hide(box);
              return;
            }
          }
        } catch (e) {}
      });

      // Sol menude Grok/Premium/Isletmeler nav ogeleri (dogrudan menu)
      var navPromo = root.querySelectorAll ? root.querySelectorAll('nav a[href="/i/grok"], nav a[href^="/i/premium_sign_up"], nav a[href^="/i/verified-orgs-signup"]') : [];
      navPromo.forEach(function (a) {
        hide(a);
      });
      // "Grok" butonu bazen nav disinda ozel yerlesir
      var grokBtns = root.querySelectorAll ? root.querySelectorAll('a[aria-label="Grok"][href="/i/grok"]') : [];
      grokBtns.forEach(function (a) {
        var wrapper = a.closest('div[data-testid]') || a;
        hide(wrapper);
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
