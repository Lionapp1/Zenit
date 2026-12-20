// Metin Kopyalama Kilidini Ac - Zenit eklentisi
(function () {
  'use strict';

  function inject() {
    try {
      if (document.getElementById('zenit-copy-unlock')) {
        return;
      }

      var style = document.createElement('style');
      style.id = 'zenit-copy-unlock';
      style.textContent =
        '*{-webkit-user-select:text !important;user-select:text !important;}' +
        'body{-webkit-touch-callout:default !important;}';
      (document.documentElement || document.head).appendChild(style);

      if (window.__zenit) {
        window.__zenit.onDisable(function () {
          var el = document.getElementById('zenit-copy-unlock');
          if (el) {
            el.remove();
          }
        });
      }
    } catch (e) {
      // Yoksay
    }
  }

  inject();
  document.addEventListener('DOMContentLoaded', inject);
})();
