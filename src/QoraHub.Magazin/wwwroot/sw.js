// R-OWNER-APP (0.26): lets the phone install the admin panel as an app. Nothing is cached: the numbers are always live.
self.addEventListener("install", function () { self.skipWaiting(); });
self.addEventListener("activate", function (e) { e.waitUntil(self.clients.claim()); });
self.addEventListener("fetch", function () { /* the network as usual */ });
