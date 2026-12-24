// YouTube Shorts Gizle - Zenit eklentisi
// Shorts raflarini ve kisa video kartlarini gizler. Sayfanin tamami her
// degisimde taranmaz; yalnizca yeni eklenen dugumler toplu halde islenir.
(function () {
  'use strict';

  if (window.top !== window) {
    return;
  }

  if (!/(^|\.)youtube\.com$/.test(location.hostname)) {
    return;
  }

  var SHELF_SELECTOR = [
    'ytd-reel-shelf-renderer',
    'ytd-rich-shelf-renderer[is-shorts]',
    'ytm-reel-shelf-renderer'
  ].join(',');

  var SHORTS_LINK_SELECTOR = 'a[href^="/shorts/"]';

  var CARD_SELECTOR = [
    'ytd-rich-item-renderer',
    'ytd-video-renderer',
    'ytd-grid-video-renderer',
    'ytd-compact-video-renderer',
    'ytm-shorts-lockup-view-model',
    'ytm-shorts-lockup-view-model-v2'
  ].join(',');

  function removeShelves(root) {
    try {
      var shelves = root.querySelectorAll(SHELF_SELECTOR);
      for (var i = 0; i < shelves.length; i++) {
        if (shelves[i].isConnected) {
          shelves[i].remove();
        }
      }
    } catch (e) {}
  }

  function removeShortsCard(link) {
    try {
      var card = link.closest(CARD_SELECTOR);
      if (card) {
        card.remove();
      }
    } catch (e) {}
  }

  function removeShortsCards(root) {
    var links;
    try {
      links = root.querySelectorAll(SHORTS_LINK_SELECTOR);
    } catch (e) {
      return;
    }
    for (var i = 0; i < links.length; i++) {
      removeShortsCard(links[i]);
    }
  }

  var pending = [];
  var MAX_PENDING = 120;
  var flushTimer = 0;

  function flushPending() {
    clearTimeout(flushTimer);
    flushTimer = 0;
    var nodes = pending;
    pending = [];

    for (var i = 0; i < nodes.length; i++) {
      var node = nodes[i];
      if (!node || !node.isConnected || node.nodeType !== 1) {
        continue;
      }
      try {
        if (node.matches && node.matches(SHELF_SELECTOR)) {
          node.remove();
          continue;
        }
        if (node.matches && node.matches(SHORTS_LINK_SELECTOR)) {
          removeShortsCard(node);
          continue;
        }
        if (!node.querySelectorAll) {
          continue;
        }
        removeShelves(node);
        removeShortsCards(node);
      } catch (e) {}
    }
  }

  function enqueue(node) {
    pending.push(node);
    if (pending.length >= MAX_PENDING) {
      flushPending();
      return;
    }
    if (!flushTimer) {
      flushTimer = setTimeout(flushPending, 180);
    }
  }

  var observer = null;
  var disabled = false;

  if (window.__zenit) {
    window.__zenit.onDisable(function () {
      disabled = true;
      if (observer) {
        observer.disconnect();
        observer = null;
      }
      clearTimeout(flushTimer);
      flushTimer = 0;
      pending = [];
    });
  }

  function start() {
    if (disabled) {
      return;
    }
    try {
      if (document.documentElement) {
        removeShelves(document);
        removeShortsCards(document);
      }
    } catch (e) {}

    observer = new MutationObserver(function (mutations) {
      for (var i = 0; i < mutations.length; i++) {
        var added = mutations[i].addedNodes;
        for (var j = 0; j < added.length; j++) {
          if (added[j].nodeType === 1) {
            enqueue(added[j]);
          }
        }
      }
    });
    observer.observe(document.documentElement, { childList: true, subtree: true });
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', start, { once: true });
  } else {
    start();
  }
})();
