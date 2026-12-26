// Lets a phone install Humans (site.webmanifest). It must never store anything: every page shows member data, and a
// cached page outlives signing out on a shared phone. With no fetch listener, requests go straight to the network.
//
// To change it, edit this file: browsers check it on every visit and the new version takes over at once.
// To remove it, keep the file and replace the listener with `self.registration.unregister()`. Deleting the file
// leaves the old worker running on every phone that has it.
self.addEventListener('install', function () { self.skipWaiting(); });
