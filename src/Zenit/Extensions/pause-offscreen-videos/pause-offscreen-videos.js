// Gorunmeyen Videolari Duraklat - Zenit eklentisi
// Ekrandan tamamen cikan videolari duraklatir; geri gelince yalnizca bizim
// duraklattigimiz video devam eder. Canli yayinlara, bilinmeyen sureli
// videolara ve tam ekran oynatima dokunmaz. Yalnizca yeni eklenen ogeler taranir.
(function () {
  'use strict';

  if (!('IntersectionObserver' in window)) {
    return;
  }

  if (window.top !== window) {
    return;
  }

  var PAUSE_DELAY = 2200;
  var RESUME_DELAY = 160;
  var RESUME_RATIO = 0.35;
  var pausedVideos = new Set();
  var observedVideos = new Set();

  function cancelTimer(video) {
    if (video.__zenitTimer) {
      clearTimeout(video.__zenitTimer);
      video.__zenitTimer = 0;
    }
  }

  function onPlay() {
    var video = this;
    if (video.__zenitPaused) {
      video.__zenitPaused = false;
      pausedVideos.delete(video);
    }
    cancelTimer(video);
  }

  function scheduleResume(video) {
    cancelTimer(video);
    video.__zenitTimer = setTimeout(function () {
      video.__zenitTimer = 0;
      if (!video.__zenitPaused || !video.isConnected || !video.paused) {
        video.__zenitPaused = false;
        pausedVideos.delete(video);
        return;
      }
      if (video.__zenitOffscreen) {
        return; // hala ekran disinda: bizim duraklattigimiz bilgisini koru
      }
      // Site bu arada videoyu kendisi duraklattiysa (tam ekran, reels gecisi vb.)
      // zorla oynatmayiz.
      if (document.fullscreenElement && document.fullscreenElement.contains(video)) {
        return;
      }
      var r = video.getBoundingClientRect();
      if (r.width < 40 || r.height < 40 || r.bottom <= 0 || r.top >= window.innerHeight ||
          r.right <= 0 || r.left >= window.innerWidth) {
        return;
      }
      if (!isFinite(video.duration) || video.duration <= 0) {
        return;
      }
      video.__zenitPaused = false;
      pausedVideos.delete(video);
      try {
        var play = video.play();
        if (play && play.catch) {
          play.catch(function () {});
        }
      } catch (e) {}
    }, RESUME_DELAY);
  }

  function schedulePause(video) {
    cancelTimer(video);
    video.__zenitTimer = setTimeout(function () {
      video.__zenitTimer = 0;
      if (!video.__zenitOffscreen || video.paused || !video.isConnected || video.__zenitPaused) {
        return;
      }
      // Canli yayin (sonsuz sure) veya hazir olmayan video duraklatilmaz
      if (!isFinite(video.duration) || video.duration <= 0) {
        return;
      }
      // Henuz gercekten baslamamis video (YouTube ilk yuklemede takilmasin)
      if (video.currentTime < 0.5 && video.readyState < 3) {
        return;
      }
      // Tam ekranda oynatilan videoya dokunma
      if (document.fullscreenElement && document.fullscreenElement.contains(video)) {
        return;
      }
      // YouTube ana oynaticisini yonetme (kendi oynatim/ reklam akisi bozulmasin)
      try {
        if (location.hostname.indexOf('youtube.com') !== -1) {
          if (video.closest && (video.closest('#movie_player') || video.closest('.html5-video-player'))) {
            return;
          }
        }
      } catch (e) {}
      try {
        video.pause();
        if (video.paused) {
          video.__zenitPaused = true;
          pausedVideos.add(video);
        }
      } catch (e) {}
    }, PAUSE_DELAY);
  }

  var observer = new IntersectionObserver(function (entries) {
    for (var i = 0; i < entries.length; i++) {
      var entry = entries[i];
      var video = entry.target;

      if (entry.isIntersecting) {
        cancelTimer(video);
        video.__zenitOffscreen = false;
        video.__zenitWasVisible = true;
        if (video.__zenitPaused) {
          // Kismen gorunen videoyu hemen oynatma; tam gorunur olunca devam et
          if (entry.intersectionRatio >= RESUME_RATIO) {
            scheduleResume(video);
          }
        }
        continue;
      }

      // Sadece daha once gorunur olmus videolari (ekrandan cikmis) duraklat.
      // Bu, ilk yuklemede/yerlesim oncesi yanlis "offscreen" raporlarini onler.
      if (!video.__zenitWasVisible) {
        continue;
      }

      // Sekme/host arka plandaysa duraklatma yapma; arka plan sesin devam etmesi
      // icin host tarafindaki sekme yonetimi karar verir.
      if (document.hidden || window.innerWidth === 0 || window.innerHeight === 0) {
        continue;
      }

      // Henuz yerlesmemis (0x0) veya cok kucuk videolari duraklatma
      var rect = video.getBoundingClientRect();
      if (rect.width < 40 || rect.height < 40) {
        continue;
      }

      video.__zenitOffscreen = true;
      cancelTimer(video);
      if (video.paused || video.__zenitPaused) {
        continue;
      }
      if (!isFinite(video.duration) || video.duration <= 0) {
        continue;
      }
      schedulePause(video);
    }
  }, { root: null, threshold: [0, RESUME_RATIO] });

  function observeVideo(video) {
    if (!video.__zenitObserved) {
      video.__zenitObserved = true;
      observedVideos.add(video);
      video.addEventListener('play', onPlay);
      observer.observe(video);
    }
  }

  function scan(root) {
    if (!root || root.nodeType !== 1) {
      return;
    }
    try {
      if (root.tagName === 'VIDEO') {
        observeVideo(root);
      }
      if (root.querySelectorAll) {
        var list = root.querySelectorAll('video');
        for (var i = 0; i < list.length; i++) {
          observeVideo(list[i]);
        }
      }
    } catch (e) {}
  }

  var pending = [];
  var MAX_PENDING = 100;
  var flushTimer = 0;

  function flushPending() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];

    for (var i = 0; i < nodes.length; i++) {
      if (nodes[i] && nodes[i].isConnected) {
        scan(nodes[i]);
      }
    }
  }

  function enqueue(node) {
    pending.push(node);
    if (pending.length >= MAX_PENDING) {
      flushPending();
      return;
    }
    if (!flushTimer) {
      flushTimer = setTimeout(flushPending, 300);
    }
  }

  var domObserver = null;
  var disabled = false;

  function cleanup() {
    disabled = true;
    if (domObserver) {
      domObserver.disconnect();
      domObserver = null;
    }
    observer.disconnect();
    clearTimeout(flushTimer);
    flushTimer = 0;
    pending = [];

    observedVideos.forEach(function (video) {
      try {
        cancelTimer(video);
        video.removeEventListener('play', onPlay);
        if (video.__zenitPaused && video.isConnected && video.paused) {
          var play = video.play();
          if (play && play.catch) {
            play.catch(function () {});
          }
        }
      } catch (e) {}
      video.__zenitPaused = false;
      video.__zenitObserved = false;
      video.__zenitOffscreen = false;
    });
    observedVideos.clear();
    pausedVideos.clear();
  }

  if (window.__zenit) {
    window.__zenit.onDisable(cleanup);
  }

  function start() {
    if (disabled) {
      return;
    }
    scan(document.documentElement);
    domObserver = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) {
            enqueue(added[j]);
          }
        }
      }
    });
    domObserver.observe(document.documentElement, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }
})();
