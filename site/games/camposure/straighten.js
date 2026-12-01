// Auto-straighten: rotate a slightly tilted photo level and crop away the empty corners.

/** Largest scale (0..1) of a same-shaped centred crop that fits inside a w×h image rotated by `degrees`. */
export function straightenScale(width, height, degrees) {
  const a = Math.abs(degrees) * Math.PI / 180, cos = Math.cos(a), sin = Math.sin(a);
  return Math.min(width / (width * cos + height * sin), height / (width * sin + height * cos));
}

/**
 * Angle (degrees, clockwise) to rotate a saved photo by, or 0 to leave it.
 * roll: phone rotation clockwise from level; rawFront: front camera saved unmirrored (rotation appears reversed).
 */
export function straightenAngle(roll, { rawFront = false, min = 0.8, max = 8 } = {}) {
  if (!Number.isFinite(roll) || Math.abs(roll) < min || Math.abs(roll) > max) return 0;
  return rawFront ? -roll : roll;
}

/** A new canvas with the photo rotated by `degrees` (clockwise) and cropped to its original shape. */
export function straighten(photo, degrees) {
  const { width, height } = photo;
  const scale = straightenScale(width, height, degrees);
  const out = Object.assign(document.createElement('canvas'), { width, height });
  const context = out.getContext('2d');
  context.imageSmoothingQuality = 'high';
  context.translate(width / 2, height / 2);
  context.rotate(degrees * Math.PI / 180);
  context.scale(1 / scale, 1 / scale);
  context.drawImage(photo, -width / 2, -height / 2);
  return out;
}

/** Where a point (0..1 photo coordinates) ends up after straighten(photo, degrees). */
export function straightenPoint({ x, y }, degrees, width, height) {
  const scale = straightenScale(width, height, degrees), a = degrees * Math.PI / 180;
  const px = (x - 0.5) * width, py = (y - 0.5) * height;
  const rx = (px * Math.cos(a) - py * Math.sin(a)) / scale, ry = (px * Math.sin(a) + py * Math.cos(a)) / scale;
  return { x: 0.5 + rx / width, y: 0.5 + ry / height };
}
