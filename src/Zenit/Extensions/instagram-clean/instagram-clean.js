// Instagram Temiz Mod - Zenit eklentisi
// Sponsorlu gönderi/reklam kartlarını gizler. Yalnızca yeni eklenen düğümler taranır.
(function () {
  'use strict';

  var host = (location.hostname || '').toLowerCase();
  if (host !== 'instagram.com' && !host.endsWith('.instagram.com')) return;
  if (window.top !== window) return;
  if (window.__zenitIgClean) return;
  window.__zenitIgClean = true;

  var pending = [];
  var MAX_PENDING = 120;
  var flushTimer = 0;
  var observer = null;

  function isSponsoredText(text) {
    if (!text) return false;
    var t = String(text).trim().toLowerCase();
    if (!t) return false;
    // Tam/çok yakın etiketler
    return t === 'sponsored' || t === 'sponsorlu' || t === 'reklam' ||
           t === 'paid partnership' || t === 'ücretli ortaklık' ||
           t === 'paid partnership with' || t === 'iş birliği';
  }

  function hasSponsoredLabel(root) {
    if (!root || !root.querySelectorAll) return false;
    // Instagram etiketleri genelde span/a içinde kısa metin olur
    var nodes = root.querySelectorAll('span,a');
    for (var i = 0; i < nodes.length; i++) {
      var el = nodes[i];
      var txt = (el.innerText || el.textContent || '').trim();
      if (!txt || txt.length > 40) continue;
      if (isSponsoredText(txt)) return true;
      // "Paid partnership with X" gibi
      var low = txt.toLowerCase();
      if (low.indexOf('paid partnership') === 0 || low.indexOf('ücretli ortaklık') === 0) return true;
    }
    // aria-label/link title bazen sponsorlu içerir
    try {
      var labeled = root.querySelectorAll('[aria-label],[title]');
      for (var j = 0; j < labeled.length; j++) {
        var v = ((labeled[j].getAttribute('aria-label') || '') + ' ' + (labeled[j].getAttribute('title') || '')).toLowerCase();
        if (v.indexOf('sponsored') !== -1 || v.indexOf('sponsorlu') !== -1) return true;
      }
    } catch (e) {}
    return false;
  }

  function hideAd(root) {
    if (!root || root.nodeType !== 1 || !root.isConnected) return;
    try {
      // Feed gönderisi
      var article = root.closest ? root.closest('article') : null;
      if (article && hasSponsoredLabel(article)) {
        article.style.display = 'none';
        return;
      }
      // Reels/öneri kartları
      var card = root.closest ? root.closest('div._ab6k, div._aatk, div[role="presentation"]') : null;
      if (card && hasSponsoredLabel(card)) {
        card.style.display = 'none';
        return;
      }
      // Genel kapsayıcı (sadece sponsor etiketi varsa ve makul boyutta)
      if (hasSponsoredLabel(root)) {
        var block = root.closest ? (root.closest('article') || root.closest('li') || root.closest('div[role="presentation"]') || root) : root;
        // Çok büyük kapsayıcıları gizleme (body/main gibi)
        if (block && block !== document.body && block !== document.documentElement) {
          var r = block.getBoundingClientRect ? block.getBoundingClientRect() : { width: 1, height: 1 };
          if (r.width < window.innerWidth * 0.98 || r.height < window.innerHeight * 0.98) {
            block.style.display = 'none';
          }
        }
      }
    } catch (e) {}
  }

  function scan(root) {
    if (!root || root.nodeType !== 1) return;
    try {
      if (hasSponsoredLabel(root)) hideAd(root);
      var candidates = root.querySelectorAll ? root.querySelectorAll('article, div[role="presentation"], li, a[href*="/ads/"]') : [];
      for (var i = 0; i < candidates.length; i++) {
        var el = candidates[i];
        if (el && el.isConnected && hasSponsoredLabel(el)) hideAd(el);
      }
    } catch (e) {}
  }

  function flush() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];
    for (var i = 0; i < nodes.length; i++) {
      if (nodes[i] && nodes[i].isConnected) scan(nodes[i]);
    }
  }

  function enqueue(node) {
    pending.push(node);
    if (pending.length >= MAX_PENDING) { flush(); return; }
    if (!flushTimer) flushTimer = setTimeout(flush, 120);
  }

  function start() {
    scan(document);
    observer = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) enqueue(added[j]);
        }
      }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });

    // İlk yüklemede geç gelen içerik için kısa tarama
    setTimeout(function () { scan(document); }, 1200);
    setTimeout(function () { scan(document); }, 3000);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }

  if (window.__zenit && window.__zenit.onDisable) {
    window.__zenit.onDisable(function () {
      if (observer) { observer.disconnect(); observer = null; }
      clearTimeout(flushTimer);
      flushTimer = 0;
      pending = [];
    });
  }
})();
