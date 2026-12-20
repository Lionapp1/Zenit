// En Iyi Kalite Gorsel Indir - Zenit eklentisi
// X, Instagram, Threads ve Pinterest'te sag tik / indir aninda gorselin
// mumkun olan en yuksek cozunurluklu adresini kullanir.
// pointerdown'da calisir: WebView2 menuyu olusturmadan once src guncellenmis olur.
(function () {
  'use strict';

  function upgrade(img) {
    if (!img || !img.src) {
      return;
    }

    var src = img.src;

    // X / Threads: pbs.twimg.com ...?name=small|medium -> orig
    if (/twimg\.com/.test(src) && /[?&]name=/.test(src)) {
      img.src = src.replace(/([?&]name=)[^&]+/, '$1orig');
      return;
    }

    // Instagram / Threads: srcset'teki en buyuk aday
    if (img.srcset) {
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
        return;
      }
    }

    // Pinterest: /236x/, /474x/, /564x/ -> /originals/
    if (/pinimg\.com/.test(src)) {
      var big = src.replace(/\/(?:\d+x\d*|\d+x)\//, '/originals/');
      if (big !== src) {
        img.src = big;
      }
    }
  }

  function handler(e) {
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
