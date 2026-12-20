// Gorunmeyen Videolari Duraklat - Zenit eklentisi
// Ekrandan cikan videolari 1.2 sn sonra duraklatir; geri gelince yalnizca
// bizim duraklattigimiz video devam eder. Kisa kaydirmalarda devreye girmez.
(function () {
  'use strict';

  if (!('IntersectionObserver' in window)) {
    return;
  }

  var PAUSE_DELAY = 1200;
  var RESUME_DELAY = 300;

  var observer = new IntersectionObserver(function (entries) {
    entries.forEach(function (entry) {
      var video = entry.target;

      if (!entry.isIntersecting) {
        if (video.paused) {
          return;
        }

        video.__zenitResume = true;
        clearTimeout(video.__zenitTimer);
        video.__zenitTimer = setTimeout(function () {
          try {
            if (!video.paused && video.__zenitResume) {
              video.pause();
              video.__zenitPaused = true;
            }
          } catch (e) {}
        }, PAUSE_DELAY);
      } else {
        clearTimeout(video.__zenitTimer);
        if (video.__zenitPaused) {
          video.__zenitPaused = false;
          if (video.__zenitResume) {
            video.__zenitResume = false;
            setTimeout(function () {
              try {
                var p = video.play();
                if (p && p.catch) {
                  p.catch(function () {});
                }
              } catch (e) {}
            }, RESUME_DELAY);
          }
        }
        video.__zenitResume = false;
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
