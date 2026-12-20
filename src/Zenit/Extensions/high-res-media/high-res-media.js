// En Iyi Kalite Gorsel Indir - Zenit eklentisi
// X, Instagram, Threads ve Pinterest'te sag tik / indir aninda gorselin
// mumkun olan en yuksek cozunurluklu adresini kullanir.
(function () {
  'use strict';

  function upgrade(img) {
    if (!img || !img.src) {
      return;
    }

    var src = img.src;

    // X / Threads: pbs.twimg.com / scontent ...?name=small|medium -> orig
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

  // Yalnizca sag tik aninda yukselt: her gorseli yuklemekten kacinir.
  document.addEventListener('contextmenu', function (e) {
    var el = e.target;
    while (el && el.tagName !== 'IMG') {
      el = el.parentElement;
    }
    if (el) {
      upgrade(el);
    }
  }, true);
})();
