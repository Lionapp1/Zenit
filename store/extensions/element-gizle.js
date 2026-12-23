// Element Gizle - Zenit Eklenti Magazasi
// Alt + sol tik ile tiklanan ogeyi gizler; kapatinca gizlenenler geri gelir.
(function () {
  'use strict';
  if (window.top !== window) {
    return;
  }

  var hidden = [];

  function onClick(e) {
    if (!e.altKey || e.button !== 0) {
      return;
    }

    var target = e.target;
    if (!(target instanceof Element) || target === document.documentElement || target === document.body) {
      return;
    }

    e.preventDefault();
    e.stopImmediatePropagation();

    hidden.push({ el: target, display: target.style.getPropertyValue('display'), priority: target.style.getPropertyPriority('display') });
    target.style.setProperty('display', 'none', 'important');
  }

  document.addEventListener('click', onClick, true);

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      document.removeEventListener('click', onClick, true);
      for (var i = 0; i < hidden.length; i++) {
        var item = hidden[i];
        if (item.display) {
          item.el.style.setProperty('display', item.display, item.priority);
        } else {
          item.el.style.removeProperty('display');
        }
      }
      hidden = [];
    });
  }
})();
