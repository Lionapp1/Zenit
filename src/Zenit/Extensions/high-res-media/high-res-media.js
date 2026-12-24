// En Iyi Kalite Gorsel Indir - Zenit eklentisi
// X, Instagram, Threads ve Pinterest'te sag tik aninda gorselin mumkun olan
// en yuksek cozunurluklu adresini kullanir. Normal sol tiklamalara dokunmaz;
// yalnizca sag tus (veya Alt + sol tik) ile calisir.
(function () {
  'use strict';

  function upgrade(img) {
    if (!img || !img.src) {
      return;
    }

    var src = img.src;

    // X / Threads: pbs.twimg.com ...?name=small|medium -> orig
    if (/twimg\.com/.test(src) && /[?&]name=/.test(src)) {
      var big = src.replace(/([?&]name=)[^&]+/, '$1orig');
      if (big !== src) {
        img.src = big;
      }
      return;
    }

    // Instagram / Threads: srcset'teki en buyuk aday
    if (/(^|\.)(cdninstagram\.com|instagram\.com|threads\.(net|com))$/.test(location.hostname) && img.srcset) {
      var best = '';
      var bestW = 0;
      img.srcset.split(',').forEach(function (part) {
        var bits = part.trim().split(/\s+/);
        var url = bits[0];
        var w = parseFloat((bits[1] || '').replace(/w$/, '')) || 0;
        if (url && w >= bestW) {
          bestW = w;
          best = url;
        }
      });
      if (best && best !== src) {
        img.src = best;
      }
      return;
    }

    // Pinterest: /236x/, /474x/, /564x/ -> /originals/
    if (/pinimg\.com/.test(src)) {
      var original = src.replace(/\/(?:\d+x\d*|\d+x)\//, '/originals/');
      if (original !== src) {
        img.src = original;
      }
    }
  }

  function handler(e) {
    // Yalnizca sag tus (pointerdown/contextmenu) veya Alt + sol tik
    if (e.type === 'pointerdown' && e.button !== 2 && !(e.button === 0 && e.altKey)) {
      return;
    }

    var el = e.target;
    while (el && el.tagName !== 'IMG') {
      el = el.parentElement;
    }
    if (el) {
      upgrade(el);
    }
  }

  document.addEventListener('pointerdown', handler, true);
  document.addEventListener('contextmenu', handler, true);

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      document.removeEventListener('pointerdown', handler, true);
      document.removeEventListener('contextmenu', handler, true);
    });
  }
})();
