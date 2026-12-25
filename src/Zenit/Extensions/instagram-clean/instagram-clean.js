// Instagram Temiz Mod - Zenit eklentisi (v2)
// Sponsorlu gönderileri gizler (ana sayfa, keşfet, reels). Normal gönderilere dokunmaz.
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
  var seen = new WeakSet();

  function normText(el) {
    if (!el) return '';
    var t = (el.innerText || el.textContent || '').replace(/\s+/g, ' ').trim();
    return t;
  }

  function isSponsoredLabel(text) {
    if (!text) return false;
    var t = String(text).trim().toLowerCase();
    if (!t || t.length > 60) return false;
    if (t === 'sponsored' || t === 'sponsorlu' || t === 'reklam' || t === 'ad' || t === 'ads') return true;
    if (t === 'paid partnership' || t === 'ücretli ortaklık' || t === 'iş birliği') return true;
    if (t.indexOf('paid partnership with ') === 0) return true;
    if (t.indexOf('paid partnership with') === 0) return true;
    if (t.indexOf('ücretli ortaklık:') === 0) return true;
    if (t.indexOf('sponsorlu içerik') === 0) return true;
    return false;
  }

  function isCaptionOrComment(el) {
    try {
      // Yorum/gönderi metni alanlarından gelen eşleşmeleri yoksay
      var p = el;
      for (var i = 0; i < 6 && p; i++) {
        if (p.getAttribute) {
          var role = p.getAttribute('role');
          var testid = (p.getAttribute('data-testid') || '').toLowerCase();
          if (testid.indexOf('comment') !== -1) return true;
          // yorum/gövde metin kutuları
          if (role === 'textbox') return true;
        }
        p = p.parentElement;
      }
    } catch (e) {}
    return false;
  }

  function hasAdMarker(root) {
    if (!root || !root.querySelectorAll) return false;
    try {
      // 1) Sponsorlu linkleri / reklam bilgisi (en güvenli)
      var links = root.querySelectorAll('a[href]');
      for (var j = 0; j < links.length; j++) {
        var a = links[j];
        var href = (a.getAttribute('href') || '').toLowerCase();
        var at = (a.getAttribute('aria-label') || '').trim().toLowerCase();
        if (href.indexOf('/ads/about') !== -1 || href.indexOf('/about/ads') !== -1) return true;
        if (at === 'sponsored' || at === 'sponsorlu' || at === 'reklam') return true;
        // bazı sürümlerde link metni tam "Sponsored"
        var lt = normText(a).toLowerCase();
        if (lt === 'sponsored' || lt === 'sponsorlu') return true;
      }

      // 2) Kısa metin etiketleri (yalnızca başlık/meta benzeri küçük düğümler)
      var nodes = root.querySelectorAll('span,div[dir="auto"],time');
      for (var i = 0; i < nodes.length; i++) {
        var el = nodes[i];
        var txt = normText(el);
        if (!txt || txt.length > 40) continue;
        var low = txt.toLowerCase();
        var exact = (low === 'sponsored' || low === 'sponsorlu' || low === 'reklam');
        var paid = (low.indexOf('paid partnership') === 0 || low.indexOf('ücretli ortaklık') === 0);
        if (!exact && !paid) continue;
        if (isCaptionOrComment(el)) continue;
        // "reklam" kelimesi yorum/metin içinde yanlış pozitif olmasın:
        // sadece küçük, yaprak benzeri etiketlerde kabul et
        if (exact) {
          var childEls = el.querySelectorAll ? el.querySelectorAll('*').length : 0;
          if (childEls > 2) continue;
          // çok uzun bir metin bloğunun içindeyse atla
          var parentText = el.parentElement ? normText(el.parentElement) : txt;
          if (parentText.length > 80 && low !== parentText.toLowerCase()) {
            // üstte daha fazla metin var; yorum olabilir
            // ama header satırında "username ... Sponsored" olabilir, bu yüzden izin ver
            // sadece gerçekten uzun gövdeyse reddet
            if (parentText.length > 180) continue;
          }
        }
        return true;
      }

      // 3) aria-label ipuçları (kesin)
      var labeled = root.querySelectorAll('[aria-label="Sponsored"],[aria-label="sponsored"],[aria-label="Sponsorlu"],[aria-label="sponsorlu"],[aria-label="Reklam"],[aria-label="reklam"]');
      if (labeled && labeled.length > 0) return true;
    } catch (e) {}
    return false;
  }

  function isSafeContainer(el) {
    if (!el || el === document.body || el === document.documentElement) return false;
    var tag = (el.tagName || '').toLowerCase();
    if (tag === 'html' || tag === 'body' || tag === 'main') return false;
    // article/li/presentation kartları güvenli
    if (tag === 'article' || tag === 'li') return true;
    try {
      var role = (el.getAttribute && el.getAttribute('role')) || '';
      if (role === 'presentation') return true;
      var r = el.getBoundingClientRect();
      if (!r) return true;
      // Çok büyük sayfa sarmalayıcısını gizleme
      if (r.height > window.innerHeight * 2.2 && r.width > window.innerWidth * 0.95) return false;
      if (r.width > window.innerWidth * 0.98 && r.height > window.innerHeight * 0.98 && !el.closest('article')) return false;
    } catch (e) {}
    return true;
  }

  function hideEl(el) {
    if (!el || !el.style) return;
    if (el.dataset && el.dataset.zenitAdHidden === '1') return;
    if (!isSafeContainer(el)) return;
    el.style.setProperty('display', 'none', 'important');
    if (el.dataset) el.dataset.zenitAdHidden = '1';
  }

  function findHideTarget(node) {
    // Ana akış gönderisi
    var article = node.closest ? node.closest('article') : null;
    if (article) return article;

    // Reels / keşfet / öneri kartı benzeri
    var cell = node.closest ? node.closest('div[role="presentation"]') : null;
    if (cell && isSafeContainer(cell)) return cell;

    // Liste öğesi
    var li = node.closest ? node.closest('li') : null;
    if (li && isSafeContainer(li)) return li;

    // Video/reel sarmalayıcı
    var vidWrap = node.closest ? node.closest('div.x1lliihq, div.x5yr21d, div.xh8yej3') : null;
    if (vidWrap && isSafeContainer(vidWrap)) return vidWrap;

    return null;
  }

  function checkAndHide(node) {
    if (!node || node.nodeType !== 1 || !node.isConnected) return;
    if (seen.has(node)) return;
    try {
      if (!hasAdMarker(node)) return;
      seen.add(node);
      var target = findHideTarget(node);
      if (target) {
        hideEl(target);
      } else {
        hideEl(node);
      }
    } catch (e) {}
  }

  function scan(root) {
    if (!root || root.nodeType !== 1) return;
    try {
      if (root.matches && (root.matches('article') || root.matches('div[role="presentation"]') || root.matches('li'))) {
        checkAndHide(root);
      }
      // Sponsor etiketi taşıyabilecek küçük düğümleri bul
      var candidates = root.querySelectorAll
        ? root.querySelectorAll('article, div[role="presentation"], li, a[href*="/ads/about"], a[href*="/about/ads"]')
        : [];
      for (var i = 0; i < candidates.length; i++) {
        var el = candidates[i];
        if (el && el.isConnected) checkAndHide(el);
      }
      // Bazı sayfalarda sponsor metni article dışında küçük kartta olur
      if (candidates.length === 0) {
        checkAndHide(root);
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
    if (!flushTimer) flushTimer = setTimeout(flush, 140);
  }

  function start() {
    scan(document);
    observer = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var m = mutations[i];
        if (m.type !== 'childList') continue;
        var added = m.addedNodes;
        for (var j = 0; j < added.length; j++) {
          var n = added[j];
          if (n && n.nodeType === 1) enqueue(n);
        }
      }
    });
    observer.observe(document.documentElement || document.body, { childList: true, subtree: true });

    // İlk yükleme/geç gelen feed
    setTimeout(function () { scan(document); }, 1000);
    setTimeout(function () { scan(document); }, 3000);
    setTimeout(function () { scan(document); }, 6000);
  }

  function cleanup() {
    if (observer) { observer.disconnect(); observer = null; }
    clearTimeout(flushTimer);
    flushTimer = 0;
    pending = [];
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }

  window.addEventListener('pagehide', cleanup, { once: true });
  if (window.__zenit && window.__zenit.onDisable) {
    window.__zenit.onDisable(cleanup);
  }
})();
