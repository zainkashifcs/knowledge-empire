// Offline support for the map and field sheet (registered with scope /play, production builds only).
// Handles the student pages and campaign files. Everything else, including /api/* and
// /lecturer, go straight to the network uncached.
const CACHE = "ke-play-v5";
const PLAY = "/play";
const PRINT = "/play/print";
const PAGES = [PLAY, PRINT];
const CAMPAIGN = "/campaign.json";
const FIXTURE = "/fixture-campaign.json";
const FAVICON = "/favicon.ico";
const INSTALL_ASSETS = ["/manifest.webmanifest", "/field-map.svg"];
const STATIC = "/_next/static/";

// Writes a page only after every JS, CSS and font file its HTML names is cached, so an offline
// load never gets HTML without its assets. If any asset fails, the old cached page stays.
async function store(cache, key, response) {
  const html = await response.clone().text();
  const assets = html.match(/\/_next\/static\/[^"'\\\s)<>]+/g) ?? [];
  await Promise.all(assets.map(async (url) => (await cache.match(url)) ?? cache.add(url)));
  await cache.put(key, response);
}

async function precachePage(cache, path) {
  const page = await fetch(path, { cache: "no-store" });
  if (!page.ok) throw new Error(`precache ${path} failed with ${page.status}`);
  await store(cache, path, page);
}

async function precache() {
  const cache = await caches.open(CACHE);
  // Offline play needs only the map, its assets and the fixture, so only they can fail the install.
  await Promise.all([precachePage(cache, PLAY), cache.add(FIXTURE)]);
  await Promise.allSettled([precachePage(cache, PRINT), ...[CAMPAIGN, FAVICON, ...INSTALL_ASSETS].map((url) => cache.add(url))]);
}

self.addEventListener("install", (event) => {
  event.waitUntil(precache().then(() => self.skipWaiting()));
});

self.addEventListener("activate", (event) => {
  event.waitUntil(
    (async () => {
      const keys = await caches.keys();
      const old = keys.filter((key) => key.startsWith("ke-play-") && key !== CACHE);
      await Promise.all(old.map((key) => caches.delete(key)));
      await self.clients.claim();
    })(),
  );
});

// Fresh copy when online; the cached copy when the network fails or stalls.
// Wifi that is connected but dead hangs instead of failing, so the cached copy
// also wins after STALL_MS.
const STALL_MS = 2500;
async function networkFirst(request, key) {
  const cache = await caches.open(CACHE);
  const cached = await cache.match(key, { ignoreVary: true });
  if (cached && !self.navigator.onLine) return cached;
  const fresh = fetch(request).then(async (response) => {
    if (response.ok) await store(cache, key, response.clone()).catch(() => undefined);
    return response;
  });
  if (!cached) return fresh;
  const stalled = new Promise((resolve) => setTimeout(resolve, STALL_MS, cached.clone()));
  return Promise.race([fresh.catch(() => cached), stalled]);
}

// A campaign file that is neither cached nor reachable is simply absent: the page then falls back to
// the fixture or to what it has stored, instead of seeing a failed request.
async function campaignResponse(request, path) {
  const absent = () => new Response(null, { status: 404 });
  if (!self.navigator.onLine) {
    const cache = await caches.open(CACHE);
    return (await cache.match(path, { ignoreVary: true })) ?? absent();
  }
  return networkFirst(request, path).catch(absent);
}

// Build assets have content hashes in their names, so a cached copy never goes stale.
async function cacheFirst(request) {
  const cache = await caches.open(CACHE);
  const cached = await cache.match(request, { ignoreVary: true });
  if (cached) return cached;
  const response = await fetch(request);
  if (response.ok) await cache.put(request, response.clone());
  return response;
}

self.addEventListener("fetch", (event) => {
  const { request } = event;
  const url = new URL(request.url);
  if (request.method !== "GET" || url.origin !== self.location.origin) return;
  if (request.mode === "navigate" && PAGES.includes(url.pathname)) {
    event.respondWith(networkFirst(request, url.pathname));
  } else if (url.pathname === CAMPAIGN || url.pathname === FIXTURE) {
    event.respondWith(campaignResponse(request, url.pathname));
  } else if (url.pathname.startsWith(STATIC)) {
    event.respondWith(cacheFirst(request));
  } else if (url.pathname === FAVICON || INSTALL_ASSETS.includes(url.pathname)) {
    // Next can add a cache-busting query, so match the bare path.
    event.respondWith(caches.match(url.pathname).then((cached) => cached ?? fetch(request)));
  }
});
