// Yukari Cik Butonu - Zenit eklentisi
// Sayfada asagi kaydirinca sag altta kucuk bir "yukari" butonu gorunur.
// Buton yalnizca gercekten gerektiginde olusturulur; kaydirma olayi
// kare basina en fazla bir kez islenir.
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  var button = null;
  var ticking = false;

  function ensureButton() {
    if (button && button.isConnected) {
      return button;
    }

    button = document.createElement('button');
    button.type = 'button';
    button.textContent = '\u2191';
    button.setAttribute('aria-label', 'Yukarı çık');
    button.style.cssText = [
      'position:fixed',
      'right:18px',
      'bottom:18px',
      'width:40px',
      'height:40px',
      'border-radius:20px',
      'border:1px solid rgba(0,0,0,.12)',
      'background:#ffffff',
      'color:#333333',
      'font-size:20px',
      'line-height:1',
      'cursor:pointer',
      'box-shadow:0 2px 10px rgba(0,0,0,.15)',
      'z-index:2147483647',
      'display:flex',
      'align-items:center',
      'justify-content:center',
      'padding:0',
      'transition:opacity .15s ease'
    ].join(';');

    button.addEventListener('click', function () {
      try {
        window.scrollTo({ top: 0, behavior: 'smooth' });
      } catch (e) {
        window.scrollTo(0, 0);
      }
    });

    (document.body || document.documentElement).appendChild(button);
    return button;
  }

  function update() {
    try {
      var y = window.scrollY || document.documentElement.scrollTop || 0;
      if (y > 600) {
        ensureButton().style.display = 'flex';
      } else if (button) {
        button.style.display = 'none';
      }
    } catch (e) {
      // Yoksay
    }
  }

  function onScroll() {
    if (ticking) {
      return;
    }
    ticking = true;
    requestAnimationFrame(function () {
      ticking = false;
      update();
    });
  }

  var disabled = false;

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      disabled = true;
      window.removeEventListener('scroll', onScroll);
      if (button) {
        button.remove();
        button = null;
      }
    });
  }

  function start() {
    if (disabled) {
      return;
    }
    update();
    window.addEventListener('scroll', onScroll, { passive: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }
})();
