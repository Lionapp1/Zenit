// Gorunmeyen Videolari Duraklat - Zenit eklentisi
// Ekrandan cikan videolari duraklatir (Instagram, X, Threads, Pinterest,
// YouTube...); geri gelince bizim duraklattigimiz video devam eder.
(function () {
  'use strict';

  if (!('IntersectionObserver' in window)) {
    return;
  }

  var observer = new IntersectionObserver(function (entries) {
    entries.forEach(function (entry) {
      var video = entry.target;
      if (!entry.isIntersecting) {
        if (!video.paused) {
          video.dataset.zenitPaused = '1';
          video.pause();
        }
      } else if (video.dataset.zenitPaused === '1') {
        delete video.dataset.zenitPaused;
        var p = video.play();
        if (p && p.catch) {
          p.catch(function () {});
        }
      }
    });
  }, { root: null, threshold: 0 });

  function watch(root) {
    if (!root.querySelectorAll) {
      return;
    }
    root.querySelectorAll('video').forEach(function (video) {
      if (!video.dataset.zenitObserved) {
        video.dataset.zenitObserved = '1';
        observer.observe(video);
      }
    });
  }

  function start() {
    watch(document);
    new MutationObserver(function () {
      watch(document);
    }).observe(document.documentElement, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start);
  } else {
    start();
  }
})();
