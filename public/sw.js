// Offline support for /play only (registered with scope /play, production builds only).
// Handles the play shell and campaign files. Everything else, including /api/* and
// /lecturer, go straight to the network uncached.
const CACHE = "ke-play-v3";
const PAGE = "/play";
const CAMPAIGN = "/campaign.json";
const FIXTURE = "/fixture-campaign.json";
const FAVICON = "/favicon.ico";
const STATIC = "/_next/static/";

// The page's JS, CSS and fonts were requested before this worker existed, so
// their URLs are read out of the page HTML and fetched again here.
async function precache() {
  const cache = await caches.open(CACHE);
  const page = await fetch(PAGE, { cache: "no-store" });
  if (!page.ok) throw new Error(`precache ${PAGE} failed with ${page.status}`);
  const html = await page.clone().text();
  const assets = new Set(html.match(/\/_next\/static\/[^"'\\\s)<>]+/g) ?? []);
  await cache.put(PAGE, page);
  await cache.add(FIXTURE);
  await cache.add(FAVICON);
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
  if (request.mode === "navigate" && url.pathname === PAGE) {
    event.respondWith(networkFirst(request, PAGE));
  } else if (url.pathname === CAMPAIGN || url.pathname === FIXTURE) {
    event.respondWith(campaignResponse(request, url.pathname));
  } else if (url.pathname.startsWith(STATIC)) {
    event.respondWith(cacheFirst(request));
  } else if (url.pathname === FAVICON) {
    // The page links it with a cache-busting query, so match on the bare path.
    event.respondWith(caches.match(FAVICON).then((cached) => cached ?? fetch(request)));
  }
});
