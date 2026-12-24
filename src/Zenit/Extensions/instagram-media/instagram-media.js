// Instagram Medya Indirici - Zenit eklentisi
// Instagram'da gorsel/video uzerine gelince yuzen "Gorseli indir" / "Videoyu indir"
// dugmesi gosterir. Video adresleri blob (MSE) oldugunda ag uzerinden gecen mp4
// istekleri yakalanir; indirme isini WebView2 cerezleriyle ana uygulama yapar.
// Hover ve kaydirma isleri seyrek/birlesik calisir; sayfa akiciligi bozulmaz.
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  var host = location.hostname.toLowerCase();
  if (host !== 'instagram.com' && !host.endsWith('.instagram.com')) {
    return;
  }

  if (window.__zenitIgMedia) {
    return;
  }
  window.__zenitIgMedia = true;

  var BTN_ID = 'zenit-ig-media-btn';
  var MP4_RE = /\.mp4(?:[?#&]|$)/i;
  var VIDEO_CDN_RE = /(?:fbcdn\.net|cdninstagram\.com).*(?:\/v\/|video|mp4|bytestart=)/i;
  var btn = null;
  var btnW = 0;
  var btnH = 0;
  var current = null;      // { el, kind, url }
  var showTimer = 0;
  var hideTimer = 0;
  var resolveTimer = 0;
  var scrollRaf = 0;
  var pendingTarget = null;
  var pendingX = 0;
  var pendingY = 0;
  var mp4s = [];           // en yeni mp4 adresi basta
  var origOpen = null;
  var origFetch = null;
  var perfObserver = null;
  var MAX_MP4 = 40;

  function post(obj) {
    try {
      window.chrome.webview.postMessage(obj);
    } catch (e) {
      // WebView2 mesaj kanali yok
    }
  }

  function toast(message) {
    post({ zenitToast: true, message: String(message || '') });
  }

  function isReelContext() {
    // Reels sayfasi veya reel yolu
    var p = location.pathname || '';
    return /\/(reels?|reel)\//.test(p) || p === '/reels/' || p === '/reels';
  }

  // ----- Video adresi yakalama (blob/MSE) -----

  function recordMp4(raw) {
    try {
      if (!raw || typeof raw !== 'string') {
        return;
      }
      if (!MP4_RE.test(raw) && !VIDEO_CDN_RE.test(raw)) {
        return;
      }
      var u = new URL(raw, location.href).href;
      if (!/^https?:/i.test(u)) {
        return;
      }
      var i = mp4s.indexOf(u);
      if (i !== -1) {
        mp4s.splice(i, 1);
      }
      mp4s.unshift(u);
      if (mp4s.length > MAX_MP4) {
        mp4s.length = MAX_MP4;
      }
    } catch (e) {
      // Gecersiz adres
    }
  }

  function scanPerformance() {
    try {
      var entries = performance.getEntriesByType('resource') || [];
      for (var i = 0; i < entries.length; i++) {
        var n = entries[i].name || '';
        if (MP4_RE.test(n) || VIDEO_CDN_RE.test(n)) {
          recordMp4(n);
        }
      }
    } catch (e) {
      // performance erisilemedi
    }
  }

  try {
    origOpen = XMLHttpRequest.prototype.open;
    XMLHttpRequest.prototype.open = function (method, url) {
      try {
        recordMp4(String(url));
      } catch (e) {}
      return origOpen.apply(this, arguments);
    };
  } catch (e) {}

  try {
    if (typeof window.fetch === 'function') {
      origFetch = window.fetch;
      window.fetch = function (input, init) {
        try {
          var u = '';
          if (typeof input === 'string') {
            u = input;
          } else if (input && typeof input.url === 'string') {
            u = input.url;
          } else if (input && typeof input.href === 'string') {
            u = input.href;
          }
          recordMp4(u);
        } catch (e) {}
        return origFetch.apply(this, arguments);
      };
    }
  } catch (e) {}

  try {
    if (typeof PerformanceObserver !== 'undefined') {
      perfObserver = new PerformanceObserver(function (list) {
        try {
          var entries = list.getEntries();
          for (var i = 0; i < entries.length; i++) {
            var n = entries[i].name || '';
            if (MP4_RE.test(n) || VIDEO_CDN_RE.test(n)) {
              recordMp4(n);
            }
          }
        } catch (e) {}
      });
      perfObserver.observe({ entryTypes: ['resource'] });
    }
  } catch (e) {}

  // ----- Medya secimi -----

  function bestImageUrl(img) {
    var source = img.src || '';
    var currentSrc = img.currentSrc || '';

    // srcset'teki en buyuk genislikli aday (Instagram yuksek cozunurluk verir)
    if (img.srcset) {
      var best = '';
      var bestWeight = -1;
      String(img.srcset).split(',').forEach(function (part) {
        var bits = part.trim().split(/\s+/);
        var url = bits[0];
        if (!url) {
          return;
        }
        var desc = (bits[1] || '').toLowerCase();
        var weight = 0;
        if (desc.indexOf('w') !== -1) {
          weight = parseFloat(desc) || 0;
        } else if (desc.indexOf('x') !== -1) {
          weight = (parseFloat(desc) || 1) * 1000;
        }
        if (weight >= bestWeight) {
          bestWeight = weight;
          best = url;
        }
      });
      if (best) {
        source = best;
      }
    }

    if (!source) {
      source = currentSrc;
    }
    if (!source) {
      return '';
    }
    try {
      return new URL(source, location.href).href;
    } catch (e) {
      return '';
    }
  }

  function bestVideoUrl(video) {
    var src = (video && (video.currentSrc || video.src)) || '';
    if (/^https?:/i.test(src)) {
      return src;
    }

    var sources = video && video.querySelectorAll ? video.querySelectorAll('source') : [];
    for (var i = 0; i < sources.length; i++) {
      var s = sources[i].src || '';
      if (/^https?:/i.test(s)) {
        return s;
      }
    }

    // blob: adresi dogrudan indirilemez: agdan gecen mp4 adresini kullan
    scanPerformance();
    if (mp4s.length) {
      // Byte-range istekleri yerine tam dosya benzeri adrese oncelik ver
      for (var i = 0; i < mp4s.length; i++) {
        if (mp4s[i].indexOf('bytestart') === -1 && mp4s[i].indexOf('byteend') === -1) {
          return mp4s[i];
        }
      }
      return mp4s[0];
    }

    // Son care: sayfadaki meta og:image/video etiketlerini dene (reel sayfalari)
    try {
      var meta = document.querySelector('meta[property="og:video"], meta[property="og:video:secure_url"], meta[property="og:video:url"]');
      var content = meta && meta.getAttribute('content');
      if (content && /^https?:/i.test(content)) {
        return content;
      }
    } catch (e) {}

    return '';
  }

  function isVideoAllowedHere(video) {
    // Video indir butonu yalnizca Reels baglaminda gosterilir
    if (isReelContext()) {
      return true;
    }
    // Ana sayfa/akista reels gecisinde URL bazen /reels/ olur; yoksa gosterme
    try {
      // Reels oynaticisi icinde mi?
      if (video && video.closest && video.closest('[role="dialog"]')) {
        // reels overlay olabilir
        var p = location.pathname || '';
        if (/\/(reels?|reel)\//.test(p)) return true;
      }
    } catch (e) {}
    return false;
  }

  function validateElement(el) {
    if (!el || !el.tagName) {
      return null;
    }

    if (el.tagName === 'IMG') {
      var r = el.getBoundingClientRect();
      if (r.width < 100 || r.height < 100) {
        return null;
      }
      if (el.naturalWidth && el.naturalWidth < 120) {
        return null;
      }
      var url = bestImageUrl(el);
      if (!url || !/^https?:/i.test(url)) {
        return null;
      }
      // Story profil resimleri/kucuk ikonlar haric tutulur; normal gorseller kabul
      return { el: el, kind: 'image', url: url };
    }

    if (el.tagName === 'VIDEO') {
      // Videolarda buton yalnizca Reels'te
      if (!isVideoAllowedHere(el)) {
        return null;
      }
      var vr = el.getBoundingClientRect();
      if (vr.width < 120 || vr.height < 120) {
        return null;
      }
      return { el: el, kind: 'video', url: '' };
    }

    return null;
  }

  function mediaFromEvent(e) {
    var target = e.target;
    if (!(target instanceof Element)) {
      return null;
    }
    if (target.id === BTN_ID || (target.closest && target.closest('#' + BTN_ID))) {
      return null;
    }

    // 1) Dogrudan medya veya alt ogesi
    var near = target.closest ? target.closest('img,video') : null;
    var media = validateElement(near);
    if (media) {
      return media;
    }

    // 2) Uzerini orten katmanlari asarak gorsel/video ara (Instagram sik kullanir)
    try {
      var stack = document.elementsFromPoint(e.clientX, e.clientY) || [];
      for (var i = 0; i < stack.length; i++) {
        var t = stack[i];
        if (!t || !t.tagName) {
          continue;
        }
        if (t.id === BTN_ID) {
          return null; // dugmenin uzerindeyiz
        }
        if (t.tagName === 'IMG' || t.tagName === 'VIDEO') {
          var found = validateElement(t);
          if (found) {
            return found;
          }
        }
      }
    } catch (err) {}

    return null;
  }

  // ----- Yuzen dugme -----

  function ensureButton() {
    if (btn) {
      return btn;
    }

    btn = document.createElement('button');
    btn.id = BTN_ID;
    btn.type = 'button';
    btn.setAttribute('aria-label', 'Medyayı indir');
    btn.style.cssText = [
      'position:fixed',
      'display:none',
      'align-items:center',
      'justify-content:center',
      'gap:6px',
      'height:34px',
      'padding:0 12px',
      'border:1px solid rgba(255,255,255,.28)',
      'border-radius:999px',
      'background:rgba(15,18,25,.84)',
      'color:#fff',
      'font:600 12px/1 -apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,Arial,sans-serif',
      'letter-spacing:.01em',
      'white-space:nowrap',
      'cursor:pointer',
      'box-shadow:0 6px 18px rgba(0,0,0,.35)',
      'backdrop-filter:blur(10px)',
      '-webkit-backdrop-filter:blur(10px)',
      'z-index:2147483000',
      'user-select:none',
      '-webkit-user-select:none',
      'touch-action:manipulation',
      'transition:background .15s ease'
    ].join(';') + ';';

    btn.innerHTML =
      '<svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" ' +
      'stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
      '<path d="M12 3v12"></path><path d="M7 11l5 5 5-5"></path><path d="M4 20h16"></path></svg>' +
      '<span></span>';

    // Dogrudan dinleyici: window yakalamasi kacarsa bile calissin
    btn.addEventListener('click', function (e) {
      e.preventDefault();
      e.stopImmediatePropagation();
      onButtonClick(e);
    }, true);
    btn.addEventListener('pointerup', function (e) {
      e.preventDefault();
      e.stopImmediatePropagation();
      onButtonClick(e);
    }, true);

    btn.addEventListener('pointerenter', function () {
      clearTimeout(hideTimer);
      hideTimer = 0;
      if (btn) {
        btn.style.background = 'rgba(15,18,25,.95)';
      }
    }, true);
    btn.addEventListener('pointerleave', function () {
      if (btn) {
        btn.style.background = 'rgba(15,18,25,.84)';
      }
      scheduleHide(240);
    }, true);

    (document.documentElement || document.body).appendChild(btn);
    return btn;
  }

  function positionButton(el) {
    if (!btn || !el) {
      return;
    }
    var r = el.getBoundingClientRect();
    if (r.width < 40 || r.height < 40 || r.bottom < 0 || r.top > window.innerHeight ||
        r.right < 0 || r.left > window.innerWidth) {
      btn.style.display = 'none';
      return;
    }

    if (!btnW) {
      btnW = btn.offsetWidth || 124;
      btnH = btn.offsetHeight || 34;
    }

    var left = Math.min(Math.max(8, r.right - btnW - 10), Math.max(8, window.innerWidth - btnW - 8));
    var top = Math.max(8, r.top + 10);
    if (top + btnH > window.innerHeight - 8) {
      top = Math.max(8, r.bottom - btnH - 10);
    }
    btn.style.left = Math.round(left) + 'px';
    btn.style.top = Math.round(top) + 'px';
  }

  function updateButtonLabel(media) {
    if (!btn) {
      return;
    }
    var label = media.kind === 'video' ? 'Videoyu indir' : 'Görseli indir';
    var span = btn.querySelector('span');
    if (span && span.textContent !== label) {
      span.textContent = label;
      btnW = 0;
      btnH = 0;
    }
    btn.setAttribute('aria-label', label);
  }

  function showButton(media) {
    var b = ensureButton();
    updateButtonLabel(media);
    b.style.display = 'inline-flex';
    if (!btnW) {
      btnW = b.offsetWidth || 124;
      btnH = b.offsetHeight || 34;
    }
    positionButton(media.el);
  }

  function hide() {
    clearTimeout(showTimer);
    clearTimeout(hideTimer);
    showTimer = 0;
    hideTimer = 0;
    current = null;
    if (btn) {
      btn.style.display = 'none';
    }
  }

  function scheduleShow(media) {
    clearTimeout(showTimer);
    clearTimeout(hideTimer);
    hideTimer = 0;
    current = media;
    showTimer = setTimeout(function () {
      showTimer = 0;
      if (!current) {
        return;
      }
      var el = current.el;
      if (!el || !el.isConnected) {
        hide();
        return;
      }
      var r = el.getBoundingClientRect();
      if (r.width < 80 || r.height < 60 || r.bottom < 0 || r.top > window.innerHeight ||
          r.right < 0 || r.left > window.innerWidth) {
        hide();
        return;
      }
      showButton(current);
    }, 240);
  }

  function scheduleHide(delay) {
    clearTimeout(showTimer);
    showTimer = 0;
    clearTimeout(hideTimer);
    hideTimer = setTimeout(function () {
      hideTimer = 0;
      hide();
    }, delay == null ? 260 : delay);
  }

  function buildName(kind, url) {
    var code = '';
    try {
      var m = location.pathname.match(/\/(?:p|reel|reels|tv)\/([A-Za-z0-9_-]+)/);
      if (m) {
        code = m[1];
      }
    } catch (e) {}

    function pad(n) {
      return (n < 10 ? '0' : '') + n;
    }

    var d = new Date();
    var stamp = d.getFullYear() + pad(d.getMonth() + 1) + pad(d.getDate()) + '-' +
      pad(d.getHours()) + pad(d.getMinutes()) + pad(d.getSeconds());
    var base = kind === 'video' ? 'instagram-video' : 'instagram-gorsel';
    base += code ? '-' + code : '-' + stamp;

    var ext = kind === 'video' ? '.mp4' : '.jpg';
    if (kind !== 'video') {
      try {
        var path = new URL(url).pathname.toLowerCase();
        if (path.indexOf('.png') !== -1) {
          ext = '.png';
        } else if (path.indexOf('.webp') !== -1) {
          ext = '.webp';
        }
      } catch (e) {}
    }
    return base + ext;
  }

  function isButtonEvent(e) {
    if (!btn || btn.style.display === 'none') {
      return false;
    }
    var t = e.target;
    return t === btn || (t instanceof Node && btn.contains(t));
  }

  // Instagram'in belge/kok duzeyindeki yakalama dinleyicileri dugme tiklamasini
  // gormeden once olayi window yakalama asamasinda durdururuz.
  var lastDownloadAt = 0;

  function swallowButtonEvent(e) {
    if (!isButtonEvent(e)) {
      return;
    }
    e.preventDefault();
    e.stopImmediatePropagation();
    // Bazi durumlarda click uretilmeyebilir; pointerup/mouseup'ta da tetikle
    if (e.type === 'pointerup' || e.type === 'mouseup' || e.type === 'touchend') {
      onButtonClick(e);
    }
  }

  function onWindowClick(e) {
    if (!isButtonEvent(e)) {
      return;
    }
    e.preventDefault();
    e.stopImmediatePropagation();
    onButtonClick(e);
  }

  var SWALLOWED_EVENTS = [
    'pointerdown', 'pointerup', 'mousedown', 'mouseup', 'dblclick',
    'contextmenu', 'touchstart', 'touchend', 'wheel'
  ];

  function onButtonClick(e) {
    try { e.preventDefault(); } catch (err) {}
    try { e.stopImmediatePropagation(); } catch (err) {}

    var now = Date.now();
    if (now - lastDownloadAt < 900) {
      return;
    }

    var media = current;
    if (!media || !media.el || !media.el.isConnected) {
      hide();
      return;
    }

    var url = media.kind === 'video' ? bestVideoUrl(media.el) : bestImageUrl(media.el);
    if (!url || !/^https?:/i.test(url)) {
      toast(media.kind === 'video'
        ? 'Video bağlantısı bulunamadı. Videoyu kısa süre oynatıp tekrar deneyin.'
        : 'Görsel bağlantısı bulunamadı.');
      return;
    }

    lastDownloadAt = now;
    post({
      zenitMediaDownload: true,
      url: url,
      filename: buildName(media.kind, url),
      kind: media.kind
    });
    toast(media.kind === 'video' ? 'Video indiriliyor…' : 'Görsel indiriliyor…');
    hide();
  }

  // ----- Olaylar (hover ve kaydirma seyrek islenir) -----

  function resolveHover() {
    resolveTimer = 0;
    var target = pendingTarget;
    pendingTarget = null;
    if (!target || !(target instanceof Element) || !target.isConnected) {
      if (current || (btn && btn.style.display !== 'none')) {
        scheduleHide(260);
      }
      return;
    }

    // Dugmenin uzerinde bekliyorsak gizleme
    if (btn && btn.style.display !== 'none') {
      var br = btn.getBoundingClientRect();
      if (pendingX >= br.left && pendingX <= br.right && pendingY >= br.top && pendingY <= br.bottom) {
        clearTimeout(hideTimer);
        hideTimer = 0;
        return;
      }
    }

    var media = mediaFromEvent({ target: target, clientX: pendingX, clientY: pendingY });
    if (!media) {
      if (current || (btn && btn.style.display !== 'none')) {
        scheduleHide(260);
      }
      return;
    }

    clearTimeout(hideTimer);
    hideTimer = 0;

    if (current && current.el === media.el) {
      current = media;
      if (btn && btn.style.display !== 'none') {
        updateButtonLabel(media);
        positionButton(media.el);
      } else if (!showTimer) {
        scheduleShow(media);
      }
    } else {
      scheduleShow(media);
    }
  }

  function onPointerOver(e) {
    var target = e.target;
    if (btn && target instanceof Element && (target.id === BTN_ID || (target.closest && target.closest('#' + BTN_ID)))) {
      clearTimeout(hideTimer);
      hideTimer = 0;
      clearTimeout(resolveTimer);
      resolveTimer = 0;
      pendingTarget = null;
      return;
    }

    pendingTarget = target;
    pendingX = e.clientX;
    pendingY = e.clientY;
    // Gercek debounce: imlec hareket ederken hicbir DOM/geometri isi yapilmaz;
    // yalnizca imlec durunca (70 ms) medya bir kez cozulur.
    clearTimeout(resolveTimer);
    resolveTimer = setTimeout(resolveHover, 70);
  }

  function onPointerLeave() {
    if (current || (btn && btn.style.display !== 'none')) {
      scheduleHide(220);
    }
  }

  function updateScrollPosition() {
    if (!btn || btn.style.display === 'none' || !current || !current.el) {
      return;
    }
    if (!current.el.isConnected) {
      hide();
      return;
    }
    var r = current.el.getBoundingClientRect();
    if (r.bottom < 10 || r.top > window.innerHeight - 10 || r.right < 10 || r.left > window.innerWidth - 10) {
      hide();
    } else {
      positionButton(current.el);
    }
  }

  function onScroll() {
    if (scrollRaf || !btn || btn.style.display === 'none' || !current || !current.el) {
      return;
    }
    scrollRaf = requestAnimationFrame(function () {
      scrollRaf = 0;
      updateScrollPosition();
    });
  }

  function onResize() {
    if (btn && btn.style.display !== 'none' && current && current.el) {
      positionButton(current.el);
    }
  }

  function cleanup() {
    clearTimeout(showTimer);
    clearTimeout(hideTimer);
    clearTimeout(resolveTimer);
    if (scrollRaf) {
      cancelAnimationFrame(scrollRaf);
      scrollRaf = 0;
    }
    showTimer = 0;
    hideTimer = 0;
    resolveTimer = 0;
    pendingTarget = null;
    current = null;

    document.removeEventListener('pointerover', onPointerOver, true);
    document.removeEventListener('scroll', onScroll, true);
    document.documentElement.removeEventListener('pointerleave', onPointerLeave);
    window.removeEventListener('resize', onResize, true);
    window.removeEventListener('click', onWindowClick, true);
    SWALLOWED_EVENTS.forEach(function (name) {
      window.removeEventListener(name, swallowButtonEvent, true);
    });

    if (btn && btn.parentNode) {
      btn.parentNode.removeChild(btn);
    }
    btn = null;
    btnW = 0;
    btnH = 0;

    try {
      if (origOpen) {
        XMLHttpRequest.prototype.open = origOpen;
      }
    } catch (e) {}
    try {
      if (origFetch) {
        window.fetch = origFetch;
      }
    } catch (e) {}
    try {
      if (perfObserver) {
        perfObserver.disconnect();
        perfObserver = null;
      }
    } catch (e) {}

    mp4s = [];
    window.__zenitIgMedia = false;
  }

  document.addEventListener('pointerover', onPointerOver, true);
  document.addEventListener('scroll', onScroll, true);
  document.documentElement.addEventListener('pointerleave', onPointerLeave);
  window.addEventListener('resize', onResize, true);
  window.addEventListener('click', onWindowClick, true);
  SWALLOWED_EVENTS.forEach(function (name) {
    window.addEventListener(name, swallowButtonEvent, true);
  });

  if (window.__zenit && window.__zenit.onDisable) {
    window.__zenit.onDisable(cleanup);
  }
})();
