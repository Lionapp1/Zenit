// Yukari Cik Butonu - Zenit eklentisi
(function () {
  'use strict';

  var button = null;
  var timer = null;

  function ensureButton() {
    if (button && button.isConnected) {
      return button;
    }

    button = document.createElement('button');
    button.type = 'button';
    button.textContent = '\u2191';
    button.setAttribute('aria-label', 'Yukari cik');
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
      'display:none',
      'align-items:center',
      'justify-content:center',
      'padding:0'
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
      var b = ensureButton();
      var y = window.scrollY || document.documentElement.scrollTop || 0;
      b.style.display = y > 600 ? 'flex' : 'none';
    } catch (e) {
      // Yoksay
    }
  }

  function start() {
    update();
    window.addEventListener('scroll', update, { passive: true });
    timer = setInterval(update, 1500);

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        window.removeEventListener('scroll', update);
        if (timer) {
          clearInterval(timer);
          timer = null;
        }
        if (button) {
          button.remove();
          button = null;
        }
      });
    }
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
