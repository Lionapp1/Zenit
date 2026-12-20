// Metin Kopyalama Kilidini Ac - Zenit eklentisi
// Bazi siteler metin secmeyi/kopyalamayi engeller; bu eklenti secimi tekrar acar.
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
    } catch (e) {
      // Yoksay
    }
  }

  inject();
  document.addEventListener('DOMContentLoaded', inject);
})();
