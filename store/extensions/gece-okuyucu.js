// Gece Okuyucu - Zenit Eklenti Magazasi
(function () {
  'use strict';
  if (window.top !== window) {
    return;
  }

  try {
    if (document.getElementById('zenit-store-dark')) {
      return;
    }

    var style = document.createElement('style');
    style.id = 'zenit-store-dark';
    style.textContent =
      'html{filter:invert(1) hue-rotate(180deg) !important;background:#111 !important;}' +
      'img,video,picture,canvas,svg,iframe,[style*="background-image"]{filter:invert(1) hue-rotate(180deg) !important;}';
    (document.head || document.documentElement).appendChild(style);

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        var el = document.getElementById('zenit-store-dark');
        if (el) {
          el.remove();
        }
      });
    }
  } catch (e) {
    // Yoksay
  }
})();
