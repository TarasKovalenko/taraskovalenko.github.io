---
layout: null
permalink: /sw.js
---
const CACHE_VERSION = "tk-notes-v9";
const CORE_ASSETS = [
  "/",
  "/offline.html",
  "/paths/",
  "/llms.txt",
  "/en/",
  "/en/paths/",
  "/en/llms.txt",
  "/assets/css/site.css?v={{ site.time | date: '%s' }}",
  "/assets/js/site.js?v={{ site.time | date: '%s' }}",
  "/assets/js/mermaid.js?v={{ site.time | date: '%s' }}",
  "/assets/img/avatar.jpg",
  "/assets/img/favicons/favicon.ico",
  "/assets/img/favicons/apple-touch-icon.png",
  "/assets/img/favicons/android-chrome-192x192.png"
];

self.addEventListener("install", (event) => {
  event.waitUntil(
    caches.open(CACHE_VERSION)
      .then((cache) => cache.addAll(CORE_ASSETS))
      .then(() => self.skipWaiting())
  );
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((key) => key !== CACHE_VERSION).map((key) => caches.delete(key))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener("fetch", (event) => {
  const request = event.request;
  if (request.method !== "GET") return;

  const url = new URL(request.url);
  if (url.origin !== self.location.origin) return;

  if (request.mode === "navigate") {
    event.respondWith(
      fetch(request)
        .then((response) => {
          const copy = response.clone();
          caches.open(CACHE_VERSION).then((cache) => cache.put(request, copy));
          return response;
        })
        .catch(async () => (await caches.match(request, { ignoreSearch: true })) || caches.match("/offline.html"))
    );
    return;
  }

  event.respondWith(
    caches.match(request).then((cached) => {
      const network = fetch(request).then((response) => {
        if (response.ok) {
          const copy = response.clone();
          caches.open(CACHE_VERSION).then((cache) => cache.put(request, copy));
        }
        return response;
      });
      return cached || network;
    })
  );
});
