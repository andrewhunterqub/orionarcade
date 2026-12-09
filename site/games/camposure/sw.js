// Offline support. App files: network first (so updates arrive straight away), cache as fallback.
// Pinned runtime and model downloads: cache first, since their URLs never change content.
const APP_CACHE = 'camposure-app-v25';
const MODEL_CACHE = 'camposure-models-v1';
const APP_FILES = ['./', './index.html', './styles.css', './app.js', './coaching.js', './analysis.js', './director.js', './overlay.js', './sensors.js',
  './photos.js', './poses.js', './shots.js', './bokeh.js', './horizon.js', './sounds.js', './stack.js', './straighten.js', './enhance.js', './shotlist.js', './review.js', './background.js', './gallery.js', './prompts.js', './lightfinder.js', './vision-worker.js', './stats.js', './guidance.js', './shadow.js', './flattering.js', './blurpreview.js', './vision.js', './resources.js', './scene-detection.js', './manifest.webmanifest', './icons/icon.svg', './icons/icon-192.png'];
const MODEL_HOSTS = ['cdn.jsdelivr.net', 'storage.googleapis.com'];

self.addEventListener('install', (event) => {
  // Bypass the HTTP cache so a new version never mixes with stale modules.
  event.waitUntil(caches.open(APP_CACHE).then((cache) => cache.addAll(APP_FILES.map((url) => new Request(url, { cache: 'reload' })))).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (event) => {
  event.waitUntil(caches.keys().then((keys) => Promise.all(keys.filter((key) => key.startsWith('camposure-') && ![APP_CACHE, MODEL_CACHE].includes(key)).map((key) => caches.delete(key))))
    .then(() => self.clients.claim()));
});

self.addEventListener('fetch', (event) => {
  const request = event.request;
  if (request.method !== 'GET') return;
  const url = new URL(request.url);
  if (url.origin === self.location.origin) {
    event.respondWith(fetch(request, { cache: 'no-cache' }).then((response) => {
      if (response.ok) { const copy = response.clone(); caches.open(APP_CACHE).then((cache) => cache.put(request, copy)); }
      return response;
    }).catch(() => caches.match(request, { ignoreSearch: true }).then((cached) => cached ||
      (request.mode === 'navigate' ? caches.match('./index.html') : Response.error()))));
    return;
  }
  // Only the pinned MediaPipe runtime and models; the optional large photo-type model has its own browser cache.
  if (MODEL_HOSTS.includes(url.hostname) && (url.pathname.includes('@mediapipe/tasks-vision@') || url.pathname.startsWith('/mediapipe-models/'))) {
    event.respondWith(caches.open(MODEL_CACHE).then(async (cache) => {
      const cached = await cache.match(request);
      if (cached) return cached;
      const response = await fetch(request);
      if (response.ok) cache.put(request, response.clone());
      return response;
    }));
  }
});
