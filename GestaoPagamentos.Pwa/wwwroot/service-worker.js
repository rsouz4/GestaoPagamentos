// In development, always fetch from the network and do not enable offline support.
// This is because caching would make development more difficult (changes would not
// be reflected on the first load after each change).
self.addEventListener('fetch', () => { });
// Mesmo comportamento do publicado: o botão "Atualizar" do aviso de nova versão troca o service worker.
self.addEventListener('message', event => { if (event.data === 'SKIP_WAITING') self.skipWaiting(); });
