// Offline support for the map and field sheet (registered with scope /play, production builds only).
// Handles the student pages and campaign files. Everything else, including /api/* and
// /lecturer, go straight to the network uncached.
const CACHE = "ke-play-v4";
const PAGES = ["/play", "/play/print"];
const CAMPAIGN = "/campaign.json";
const FIXTURE = "/fixture-campaign.json";
const FAVICON = "/favicon.ico";
const INSTALL_ASSETS = ["/manifest.webmanifest", "/field-map.svg"];
const STATIC = "/_next/static/";

// Discover each page's JS, CSS and fonts from its HTML before taking control.
async function precachePage(cache, path) {
  const page = await fetch(path, { cache: "no-store" });
  if (!page.ok) throw new Error(`precache ${path} failed with ${page.status}`);
  const html = await page.clone().text();
  await cache.put(path, page);
  return html.match(/\/_next\/static\/[^"'\\\s)<>]+/g) ?? [];
}

async function precache() {
  const cache = await caches.open(CACHE);
  const assets = new Set((await Promise.all(PAGES.map((path) => precachePage(cache, path)))).flat());
  await cache.add(FIXTURE);
  await cache.add(FAVICON);
  await cache.addAll(INSTALL_ASSETS);
  // The campaign is optional, and a stray asset match must not abort the install.
  await Promise.allSettled([CAMPAIGN, ...assets].map((url) => cache.add(url)));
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
    if (response.ok) await cache.put(key, response.clone());
    return response;
  });
  if (!cached) return fresh;
  const stalled = new Promise((resolve) => setTimeout(resolve, STALL_MS, cached.clone()));
  return Promise.race([fresh.catch(() => cached), stalled]);
}

async function campaignResponse(request, path) {
  if (!self.navigator.onLine) {
    const cache = await caches.open(CACHE);
    return (await cache.match(path, { ignoreVary: true })) ?? new Response(null, { status: 404 });
  }
  return networkFirst(request, path);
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
