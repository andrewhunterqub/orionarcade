// Night mode: average several frames to reduce sensor noise when the phone is steady.

/** Accumulate RGBA frames (same size) into a running sum. */
export function createStack(length) {
  const sum = new Float32Array(length);
  let count = 0;
  return {
    add(pixels) {
      for (let i = 0; i < length; i++) sum[i] += pixels[i];
      count++;
    },
    get count() { return count; },
    /** The mean frame as RGBA bytes (alpha opaque), optionally brightened by `gain`. */
    result(gain = 1) {
      const out = new Uint8ClampedArray(length);
      if (!count) return out;
      const scale = gain / count;
      for (let i = 0; i < length; i++) out[i] = (i & 3) === 3 ? 255 : Math.round(sum[i] * scale);
      return out;
    },
    /** Average brightness of the stacked frame (0–255). */
    mean() {
      if (!count) return 0;
      let total = 0;
      for (let i = 0; i < length; i += 4) total += 0.2126 * sum[i] + 0.7152 * sum[i + 1] + 0.0722 * sum[i + 2];
      return total / (length / 4) / count;
    },
  };
}

/** Mean absolute difference between two frames on a sparse grid: a cheap "did the picture move?" check. */
export function frameDifference(a, b, step = 97) {
  let total = 0, samples = 0;
  for (let i = 0; i < a.length; i += step * 4) {
    total += Math.abs(a[i] - b[i]) + Math.abs(a[i + 1] - b[i + 1]) + Math.abs(a[i + 2] - b[i + 2]);
    samples += 3;
  }
  return samples ? total / samples : 0;
}

/** Mean brightness of each block in a cols×rows grid: a noise-free summary for movement checks. */
export function blockMeans(pixels, width, height, cols = 32, rows = 24) {
  const sums = new Float32Array(cols * rows), counts = new Uint32Array(cols * rows);
  for (let y = 0; y < height; y += 2) {
    const row = Math.min(rows - 1, Math.floor(y * rows / height));
    for (let x = 0; x < width; x += 2) {
      const i = (y * width + x) * 4, cell = row * cols + Math.min(cols - 1, Math.floor(x * cols / width));
      sums[cell] += pixels[i] + pixels[i + 1] + pixels[i + 2];
      counts[cell] += 3;
    }
  }
  for (let i = 0; i < sums.length; i++) sums[i] /= counts[i] || 1;
  return sums;
}

/** Mean absolute difference between two block summaries. */
export function blockDifference(a, b) {
  let total = 0;
  for (let i = 0; i < a.length; i++) total += Math.abs(a[i] - b[i]);
  return a.length ? total / a.length : 0;
}

/** Brightening for a night stack: more frames means less noise, so it can take more gain. */
export function nightGain(mean, frames) {
  if (frames < 3 || mean <= 0) return 1;
  return Math.min(2.2, Math.max(1, 80 / mean));
}
