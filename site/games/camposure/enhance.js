// Post-shot touch-ups: auto levels with a little colour, and a composition-led reframe.

/** Black and white points from the 0.5% and 99.5% luminance percentiles. */
export function levels(pixels, { low = 0.005, high = 0.995 } = {}) {
  const histogram = new Uint32Array(256);
  let count = 0;
  for (let i = 0; i < pixels.length; i += 16) { // Every 4th pixel is plenty.
    histogram[Math.round(0.2126 * pixels[i] + 0.7152 * pixels[i + 1] + 0.0722 * pixels[i + 2])]++;
    count++;
  }
  const find = (fraction) => {
    let seen = 0;
    for (let value = 0; value < 256; value++) { seen += histogram[value]; if (seen >= fraction * count) return value; }
    return 255;
  };
  let black = find(low), white = find(high);
  // Leave well-exposed images alone, and never stretch too hard.
  black = Math.min(black, 40);
  white = Math.max(white, 200);
  return { black, white };
}

/** Auto levels plus a gentle saturation lift, in place on RGBA pixels. */
export function enhancePixels(pixels, { saturation = 1.12 } = {}) {
  const { black, white } = levels(pixels);
  const scale = 255 / Math.max(1, white - black);
  for (let i = 0; i < pixels.length; i += 4) {
    let r = (pixels[i] - black) * scale, g = (pixels[i + 1] - black) * scale, b = (pixels[i + 2] - black) * scale;
    const grey = 0.2126 * r + 0.7152 * g + 0.0722 * b;
    r = grey + (r - grey) * saturation; g = grey + (g - grey) * saturation; b = grey + (b - grey) * saturation;
    pixels[i] = r; pixels[i + 1] = g; pixels[i + 2] = b; // Uint8ClampedArray clamps.
  }
  return { black, white };
}

/**
 * A tighter crop (same shape, `scale` of the size) that puts the eyes on the upper third and keeps space
 * in the direction the subject faces. subject: { eyeY, x, top, bottom, yaw } in 0..1 photo coordinates.
 * Returns { x, y, w, h } in 0..1 units, or null when no better framing is possible.
 */
export function reframe(subject, { scale = 0.8 } = {}) {
  if (!subject || !Number.isFinite(subject.eyeY) || !Number.isFinite(subject.x)) return null;
  const w = scale, h = scale;
  let y = subject.eyeY - h / 3;
  // Keep the whole head and a little room above it.
  if (Number.isFinite(subject.top)) y = Math.min(y, subject.top - h * 0.04);
  const facing = Math.abs(subject.yaw || 0) > 15 ? Math.sign(subject.yaw) : 0;
  let x = subject.x - (facing ? (facing > 0 ? w / 3 : (2 * w) / 3) : w / 2);
  x = Math.min(1 - w, Math.max(0, x));
  y = Math.min(1 - h, Math.max(0, y));
  return { x, y, w, h };
}
