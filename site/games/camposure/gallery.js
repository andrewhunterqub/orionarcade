// The photo gallery and viewer: grid, previous/next, save, share, delete, and edited copies.
import { fileName } from './photos.js';
import { enhancePixels, reframe } from './enhance.js';
import { sessionSummary } from './stats.js';

const $ = (id) => document.getElementById(id);

export function createGallery({ store, settings, toast, sceneNames: SCENE_NAMES }) {
  let viewing = null;
  function showGrid() {
    viewing = null;
    $('viewer').hidden = true;
    $('photos').hidden = false;
    $('all-actions').hidden = false;
  }
  function renderGallery() {
    const photos = store.photos;
    const latest = photos[0];
    $('thumb').hidden = !latest;
    if (latest) $('thumb').src = latest.url;
    $('open-gallery').disabled = !photos.length;
    $('photo-count').hidden = photos.length < 2;
    $('photo-count').textContent = photos.length;
    $('photos').replaceChildren(...photos.map((photo) => {
      const button = document.createElement('button');
      const image = document.createElement('img');
      image.src = photo.url;
      image.alt = `Photo taken ${new Date(photo.time).toLocaleTimeString()}`;
      image.loading = 'lazy';
      button.append(image);
      if (Number.isFinite(photo.score)) {
        const badge = document.createElement('span');
        badge.className = 'badge';
        badge.textContent = photo.score;
        button.append(badge);
      }
      button.addEventListener('click', () => openPhoto(photo));
      return button;
    }));
    $('session-summary').textContent = sessionSummary(photos);
  $('gallery-storage').textContent = settings.keepPhotos ? 'They are also kept in this browser’s storage.' : 'Unsaved photos are lost when you close the page.';
    if (viewing && !photos.includes(viewing)) showGrid();
    const files = photos.map((photo) => new File([photo.blob], fileName(photo.time), { type: 'image/jpeg' }));
    $('share-all').hidden = photos.length < 2 || !(navigator.canShare?.({ files }));
    if (!photos.length && $('gallery').open) $('gallery').close();
  }
  function stepPhoto(delta) {
    const photos = store.photos;
    const index = photos.indexOf(viewing);
    if (index < 0) return;
    const next = photos[index + delta];
    if (next) openPhoto(next);
  }
  function openPhoto(photo) {
    viewing = photo;
    $('viewer').hidden = false;
    $('photos').hidden = true;
    $('all-actions').hidden = true;
    const index = store.photos.indexOf(photo);
    $('prev-photo').hidden = index <= 0;
    $('next-photo').hidden = index >= store.photos.length - 1;
    $('viewer-image').src = photo.url;
    $('gallery').scrollTop = 0;
    $('save-photo').href = photo.url;
    $('save-photo').download = fileName(photo.time);
    const name = SCENE_NAMES[photo.scene] || photo.scene;
    $('viewer-notes').textContent = `${name}${Number.isFinite(photo.score) ? ` · readiness ${photo.score}` : ''}${photo.reason === 'auto' ? ' · auto-captured' : photo.reason === 'timer' ? ' · self-timer' : photo.reason === 'smile' ? ' · smile shutter' : photo.reason === 'edit' ? ' · edited copy' : ''}${photo.burst > 1 && !photo.notes?.some((note) => note.startsWith('Night mode')) ? ` · best of ${photo.burst}` : ''}${photo.blurred ? ' · background blurred' : ''}${photo.notes?.length ? `. At capture: ${photo.notes.join('; ')}.` : '. Nothing left to fix at capture.'}`;
    renderReview(photo.review);
    const file = new File([photo.blob], fileName(photo.time), { type: 'image/jpeg' });
    $('share-photo').hidden = !(navigator.canShare?.({ files: [file] }));
    $('reframe-photo').hidden = !reframe(photo.subject);
    $('enhance-photo').disabled = $('reframe-photo').disabled = false;
  }

  // What worked, what each person could do better, and the next shot to try.
  function renderReview(review) {
    const box = $('viewer-review');
    box.replaceChildren();
    box.hidden = !review;
    if (!review) return;
    const el = (tag, className, text) => Object.assign(document.createElement(tag), { className, textContent: text || '' });
    box.append(el('h3', 'review-verdict', review.verdict));
    const section = (title, items, kind) => {
      if (!items?.length) return;
      const list = el('ul', `review-list ${kind}`);
      for (const item of items) list.append(el('li', '', item));
      box.append(el('h4', '', title), list);
    };
    section('What works', review.works, 'good');
    if (review.you) section('Next time', [...review.camera, ...review.subject], 'fix');
    else {
      section(review.people ? 'Photographer' : 'Next time', review.camera, 'fix');
      section(review.people ? 'Subject' : 'Also', review.subject, 'fix');
    }
    if (review.next) {
      const lines = [review.next.camera, review.next.subject].filter(Boolean);
      section(`Try next: ${review.next.label}`, lines, 'next');
    }
  }

  // Make an edited copy of a photo: draw it, change it, save it next to the original.
  async function editCopy(photo, label, edit) {
    $('enhance-photo').disabled = $('reframe-photo').disabled = true;
    try {
      const bitmap = await createImageBitmap(photo.blob);
      const canvas = edit(bitmap);
      bitmap.close?.();
      const blob = await new Promise((resolve) => canvas.toBlob(resolve, 'image/jpeg', 0.92));
      canvas.width = canvas.height = 0;
      if (!blob) throw new Error('encode failed');
      const { id, url, blob: _, time, ...details } = photo;
      const copy = await store.add(blob, { ...details, burst: 1, notes: [label], reason: 'edit' });
      openPhoto(copy);
    } catch (error) {
      console.warn(error);
      toast('Could not edit this photo.');
      $('enhance-photo').disabled = $('reframe-photo').disabled = false;
    }
  }
  function enhanceCanvas(bitmap) {
    const canvas = Object.assign(document.createElement('canvas'), { width: bitmap.width, height: bitmap.height });
    const context = canvas.getContext('2d', { willReadFrequently: true });
    context.drawImage(bitmap, 0, 0);
    const image = context.getImageData(0, 0, canvas.width, canvas.height);
    enhancePixels(image.data);
    context.putImageData(image, 0, 0);
    return canvas;
  }
  function reframeCanvas(bitmap, subject) {
    const crop = reframe(subject);
    const canvas = Object.assign(document.createElement('canvas'), { width: Math.round(bitmap.width * crop.w), height: Math.round(bitmap.height * crop.h) });
    const context = canvas.getContext('2d');
    context.imageSmoothingQuality = 'high';
    context.drawImage(bitmap, crop.x * bitmap.width, crop.y * bitmap.height, canvas.width, canvas.height, 0, 0, canvas.width, canvas.height);
    return canvas;
  }

  $('open-gallery').addEventListener('click', () => { showGrid(); $('gallery').showModal(); });
  $('prev-photo').addEventListener('click', () => stepPhoto(-1));
  $('next-photo').addEventListener('click', () => stepPhoto(1));
  let swipeX = null;
  $('viewer-image').addEventListener('pointerdown', (event) => { swipeX = event.clientX; });
  $('viewer-image').addEventListener('pointerup', (event) => {
    if (swipeX === null) return;
    const dx = event.clientX - swipeX;
    swipeX = null;
    if (Math.abs(dx) > 50) stepPhoto(dx < 0 ? 1 : -1);
  });
  $('gallery').addEventListener('keydown', (event) => {
    if (!viewing) return;
    if (event.key === 'ArrowRight') stepPhoto(1);
    if (event.key === 'ArrowLeft') stepPhoto(-1);
  });
  $('share-all').addEventListener('click', async () => {
    try { await navigator.share({ files: store.photos.map((photo) => new File([photo.blob], fileName(photo.time), { type: 'image/jpeg' })) }); } catch { /* cancelled */ }
  });
  $('delete-all').addEventListener('click', async () => {
    if (!confirm(`Delete all ${store.photos.length} photos from this app? Saved copies elsewhere are not affected.`)) return;
    const removed = [...store.photos];
    for (const photo of removed) await store.remove(photo.id);
    toast(`${removed.length} photos deleted`, 6000, { label: 'Undo', run: async () => { for (const photo of removed) await store.restore(photo); } });
  });
  $('back-to-grid').addEventListener('click', showGrid);
  $('delete-photo').addEventListener('click', async () => {
    if (!viewing) return;
    const photos = store.photos, index = photos.indexOf(viewing);
    const next = photos[index + 1] || photos[index - 1];
    const removed = viewing;
    await store.remove(viewing.id);
    if (next) openPhoto(next); else showGrid();
    toast('Photo deleted', 5000, { label: 'Undo', run: async () => openPhoto(await store.restore(removed)) });
  });
  $('enhance-photo').addEventListener('click', () => { if (viewing) editCopy(viewing, 'Enhanced copy: auto levels and a little colour', enhanceCanvas); });
  $('reframe-photo').addEventListener('click', () => {
    const subject = viewing?.subject;
    if (subject) editCopy({ ...viewing, subject: null }, 'Reframed copy: eyes on the upper third, room to look into', (bitmap) => reframeCanvas(bitmap, subject));
  });
  $('share-photo').addEventListener('click', async () => {
    if (!viewing) return;
    try { await navigator.share({ files: [new File([viewing.blob], fileName(viewing.time), { type: 'image/jpeg' })] }); } catch { /* cancelled */ }
  });
  store.onChange(renderGallery);
  return { render: renderGallery, showGrid };
}
