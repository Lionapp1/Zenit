// Gorunmeyen Videolari Duraklat - Zenit eklentisi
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

  var domObserver = null;
  var scheduled = false;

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

  function scheduleWatch() {
    if (scheduled) {
      return;
    }
    scheduled = true;
    setTimeout(function () {
      scheduled = false;
      watch(document);
    }, 500);
  }

  function start() {
    watch(document);
    domObserver = new MutationObserver(scheduleWatch);
    domObserver.observe(document.documentElement, { childList: true, subtree: true });

    if (window.__zenit) {
      window.__zenit.onDisable(function () {
        observer.disconnect();
        if (domObserver) {
          domObserver.disconnect();
          domObserver = null;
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
