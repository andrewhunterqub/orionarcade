// Captured photos. Kept in memory; optionally persisted in this browser's IndexedDB (never uploaded).
const DB = 'camposure', STORE = 'photos';

function openDb() {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DB, 1);
    request.onupgradeneeded = () => request.result.createObjectStore(STORE, { keyPath: 'id' });
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}
async function tx(mode, run) {
  const db = await openDb();
  return new Promise((resolve, reject) => {
    const transaction = db.transaction(STORE, mode);
    const result = run(transaction.objectStore(STORE));
    transaction.oncomplete = () => { db.close(); resolve(result?.result ?? result); };
    transaction.onerror = () => { db.close(); reject(transaction.error); };
  });
}

export function createPhotoStore() {
  const photos = [];
  let persist = false;
  const listeners = new Set();
  const notify = () => listeners.forEach((listener) => listener(photos));
  const withUrl = (photo) => ({ ...photo, url: URL.createObjectURL(photo.blob) });
  return {
    photos,
    onChange(listener) { listeners.add(listener); },
    async setPersist(value) {
      persist = value;
      try {
        if (value) {
          for (const photo of photos) await tx('readwrite', (store) => store.put(strip(photo)));
        } else {
          await tx('readwrite', (store) => store.clear());
        }
      } catch { /* Storage can be unavailable (private browsing); photos stay in memory. */ }
    },
    async load() {
      persist = true;
      try {
        const saved = await tx('readonly', (store) => store.getAll());
        for (const photo of (saved || []).sort((a, b) => a.time - b.time)) {
          if (!photos.some((existing) => existing.id === photo.id)) photos.unshift(withUrl(photo));
        }
        notify();
      } catch { /* Ignore unavailable storage. */ }
    },
    async add(blob, details = {}) {
      const photo = withUrl({ id: `${Date.now()}-${Math.random().toString(36).slice(2, 8)}`, blob, time: Date.now(), ...details });
      photos.unshift(photo);
      notify();
      if (persist) { try { await tx('readwrite', (store) => store.put(strip(photo))); } catch { /* ignore */ } }
      return photo;
    },
    /** Put a removed photo back (undo), in time order (newest first). */
    async restore(photo) {
      const existing = photos.find((item) => item.id === photo.id);
      if (existing) return existing;
      const again = withUrl(strip(photo));
      const index = photos.findIndex((item) => item.time < again.time);
      photos.splice(index < 0 ? photos.length : index, 0, again);
      notify();
      if (persist) { try { await tx('readwrite', (store) => store.put(strip(again))); } catch { /* ignore */ } }
      return again;
    },
    async remove(id) {
      const index = photos.findIndex((photo) => photo.id === id);
      if (index < 0) return;
      URL.revokeObjectURL(photos[index].url);
      photos.splice(index, 1);
      notify();
      if (persist) { try { await tx('readwrite', (store) => store.delete(id)); } catch { /* ignore */ } }
    },
  };
}

function strip({ url, ...photo }) { return photo; }

export function fileName(time = Date.now()) {
  const date = new Date(time);
  const pad = (value) => String(value).padStart(2, '0');
  return `camposure-${date.getFullYear()}${pad(date.getMonth() + 1)}${pad(date.getDate())}-${pad(date.getHours())}${pad(date.getMinutes())}${pad(date.getSeconds())}.jpg`;
}
