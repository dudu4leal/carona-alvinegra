const VERSAO_CACHE = 'carona-v1';
const PRECACHE = ['/', '/index.html', '/manifest.webmanifest', '/icone.svg'];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches
      .open(VERSAO_CACHE)
      .then((cache) => cache.addAll(PRECACHE))
      .then(() => self.skipWaiting()),
  );
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches
      .keys()
      .then((chaves) =>
        Promise.all(
          chaves
            .filter((chave) => chave.startsWith('carona-') && chave !== VERSAO_CACHE)
            .map((chave) => caches.delete(chave)),
        ),
      )
      .then(() => self.clients.claim()),
  );
});

self.addEventListener('fetch', (event) => {
  const { request } = event;

  if (request.method !== 'GET') {
    return;
  }

  const url = new URL(request.url);

  if (url.origin !== self.location.origin) {
    return;
  }

  if (request.mode === 'navigate') {
    event.respondWith(
      fetch(request)
        .then((resposta) => {
          const copia = resposta.clone();
          caches.open(VERSAO_CACHE).then((cache) => cache.put('/index.html', copia));
          return resposta;
        })
        .catch(() =>
          caches.match('/index.html').then((cacheada) => cacheada ?? Response.error()),
        ),
    );
    return;
  }

  if (url.pathname.startsWith('/api/')) {
    event.respondWith(
      fetch(request)
        .then((resposta) => {
          if (resposta.ok) {
            const copia = resposta.clone();
            caches.open(VERSAO_CACHE).then((cache) => cache.put(request, copia));
          }

          return resposta;
        })
        .catch(() => caches.match(request).then((cacheada) => cacheada ?? Response.error())),
    );
    return;
  }

  event.respondWith(
    caches.match(request).then((cacheada) => {
      const daRede = fetch(request)
        .then((resposta) => {
          if (resposta.ok) {
            const copia = resposta.clone();
            caches.open(VERSAO_CACHE).then((cache) => cache.put(request, copia));
          }

          return resposta;
        })
        .catch(() => cacheada ?? Response.error());

      return cacheada ?? daRede;
    }),
  );
});
