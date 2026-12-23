// Gorsel Buyutucu - Zenit Eklenti Magazasi
(function () {
  'use strict';
  if (window.top !== window) {
    return;
  }

  var overlay = null;

  function close() {
    if (overlay) {
      overlay.remove();
      overlay = null;
      document.removeEventListener('keydown', onKey, true);
    }
  }

  function onKey(e) {
    if (e.key === 'Escape') {
      e.preventDefault();
      close();
    }
  }

  function open(src, alt) {
    close();
    overlay = document.createElement('div');
    overlay.setAttribute('role', 'dialog');
    overlay.style.cssText = [
      'position:fixed', 'inset:0', 'z-index:2147483647',
      'background:rgba(15,18,25,.92)', 'display:flex',
      'align-items:center', 'justify-content:center',
      'padding:28px', 'cursor:zoom-out', 'box-sizing:border-box'
    ].join(';');

    var img = document.createElement('img');
    img.src = src;
    img.alt = alt || '';
    img.style.cssText = [
      'max-width:100%', 'max-height:100%', 'object-fit:contain',
      'border-radius:10px', 'box-shadow:0 20px 60px rgba(0,0,0,.5)',
      'background:#fff', 'cursor:default'
    ].join(';');

    overlay.appendChild(img);
    overlay.addEventListener('click', function (e) {
      e.preventDefault();
      e.stopPropagation();
      close();
    });
    document.documentElement.appendChild(overlay);
    document.addEventListener('keydown', onKey, true);
  }

  function onClick(e) {
    if (e.button !== 0 || e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) {
      return;
    }

    var target = e.target;
    if (!(target instanceof HTMLImageElement)) {
      return;
    }

    var src = target.currentSrc || target.src;
    if (!src || target.naturalWidth < 120 || target.naturalHeight < 120) {
      return;
    }

    e.preventDefault();
    e.stopImmediatePropagation();
    open(src, target.alt);
  }

  document.addEventListener('click', onClick, true);

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      document.removeEventListener('click', onClick, true);
      close();
    });
  }
})();
