// Okunakli Metin - Zenit Eklenti Magazasi
(function () {
  'use strict';
  if (window.top !== window) {
    return;
  }

  try {
    if (document.getElementById('zenit-store-readable')) {
      return;
    }

    var style = document.createElement('style');
    style.id = 'zenit-store-readable';
    style.textContent =
      'p,li,article,blockquote{line-height:1.75 !important;letter-spacing:0.01em !important;}' +
      'p{margin-bottom:1.05em !important;}';
    (document.head || document.documentElement).appendChild(style);

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        var el = document.getElementById('zenit-store-readable');
        if (el) {
          el.remove();
        }
      });
    }
  } catch (e) {
    // Yoksay
  }
})();
