// Background blur ("portrait mode") for saved photos, from a person segmentation mask.

/** Soft edge: maps segmentation confidence to opacity with a smooth ramp between low and high. */
export function maskAlpha(confidence, low = 0.25, high = 0.75) {
  const t = Math.min(1, Math.max(0, (confidence - low) / (high - low)));
  return t * t * (3 - 2 * t);
}

/** Blur strength in pixels for an image, relative to its size. */
export function blurRadius(width, height, strength = 1) {
  return Math.max(4, Math.round(Math.min(width, height) * 0.018 * strength));
}

function supportsFilter(context) {
  return 'filter' in context && (() => { context.filter = 'blur(2px)'; const ok = context.filter === 'blur(2px)'; context.filter = 'none'; return ok; })();
}

/**
 * Returns a new canvas: the photo with its background blurred.
 * segment(canvas) -> { mask, width, height } with person confidence per pixel.
 */
export function blurBackground(photo, segment, { strength = 1 } = {}) {
  const width = photo.width, height = photo.height;
  const make = (w, h) => Object.assign(document.createElement('canvas'), { width: w, height: h });
  // Segment a smaller copy; the mask is scaled up with smoothing, which also feathers its edge.
  const scale = Math.min(1, 512 / Math.max(width, height));
  const small = make(Math.round(width * scale), Math.round(height * scale));
  small.getContext('2d').drawImage(photo, 0, 0, small.width, small.height);
  const { mask, width: mw, height: mh } = segment(small);
  const maskCanvas = make(mw, mh);
  const maskContext = maskCanvas.getContext('2d');
  const pixels = maskContext.createImageData(mw, mh);
  for (let i = 0; i < mask.length; i++) pixels.data[i * 4 + 3] = Math.round(maskAlpha(mask[i]) * 255);
  maskContext.putImageData(pixels, 0, 0);

  const background = make(width, height);
  const bg = background.getContext('2d');
  const radius = blurRadius(width, height, strength);
  if (supportsFilter(bg)) {
    bg.filter = `blur(${radius}px)`;
    bg.drawImage(photo, 0, 0);
    bg.filter = 'none';
  } else {
    // Fallback blur: shrink and enlarge with smoothing, twice.
    const tiny = make(Math.max(8, Math.round(width / radius)), Math.max(8, Math.round(height / radius)));
    const mid = make(tiny.width * 3, tiny.height * 3);
    tiny.getContext('2d').drawImage(photo, 0, 0, tiny.width, tiny.height);
    mid.getContext('2d').drawImage(tiny, 0, 0, mid.width, mid.height);
    bg.imageSmoothingQuality = 'high';
    bg.drawImage(mid, 0, 0, width, height);
  }
  const person = make(width, height);
  const fg = person.getContext('2d');
  fg.drawImage(photo, 0, 0);
  fg.globalCompositeOperation = 'destination-in';
  fg.imageSmoothingQuality = 'high';
  fg.drawImage(maskCanvas, 0, 0, width, height);
  bg.drawImage(person, 0, 0);
  // Release the temporary canvases now: iOS limits total canvas memory and frees it lazily.
  for (const canvas of [small, maskCanvas, person]) canvas.width = canvas.height = 0;
  return background;
}
