// Background checks on a small greyscale copy of the visible frame (frame coordinates, 0..1):
// how busy the background is, and whether a strong vertical line (a pole, tree or door frame) stands
// straight up out of the subject's head — two classic portrait mistakes the subject can't see.

/** Luminance (0..255) from RGBA pixel data. */
export function toLuma(data) {
  const gray = new Float32Array(data.length / 4);
  for (let i = 0, j = 0; i < data.length; i += 4, j++) gray[j] = 0.2126 * data[i] + 0.7152 * data[i + 1] + 0.0722 * data[i + 2];
  return gray;
}

const clampInt = (value, min, max) => Math.min(max, Math.max(min, Math.round(value)));

/**
 * Share of background pixels on a strong edge (0..1), leaving out the people (their boxes, a little enlarged).
 * Plain walls and sky score near 0; shelves, crowds and foliage score high. null when too little background shows.
 */
export function backgroundClutter(gray, width, height, people = [], threshold = 40) {
  const boxes = people.map(({ box, head }) => {
    const left = Math.min(box.x, head ? head.x - head.size * 0.6 : box.x), right = Math.max(box.x + box.w, head ? head.x + head.size * 0.6 : 0);
    const top = Math.min(box.y, head ? head.top - head.size * 0.3 : box.y);
    const pad = 0.04;
    return { x0: (left - pad) * width, x1: (right + pad) * width, y0: (top - pad) * height, y1: (box.y + box.h + pad) * height };
  });
  let strong = 0, total = 0;
  for (let y = 1; y < height - 1; y++) {
    for (let x = 1; x < width - 1; x++) {
      if (boxes.some((b) => x >= b.x0 && x <= b.x1 && y >= b.y0 && y <= b.y1)) continue;
      const i = y * width + x;
      const g = Math.abs(gray[i + 1] - gray[i - 1]) + Math.abs(gray[i + width] - gray[i - width]);
      total++;
      if (g > threshold) strong++;
    }
  }
  return total < width * height * 0.15 ? null : strong / total;
}

/**
 * A strong, narrow vertical line in the band just above the head (above the hair), lined up with it.
 * Returns { x, strength } in frame coordinates, or null.
 */
export function headMerger(gray, width, height, head, threshold = 28) {
  if (!head) return null;
  const size = head.size;
  // Leave room for hair, then look about half a head higher.
  // (Small, distant heads get a band of at least ~8% of the frame, so there are rows enough to judge.)
  const y1 = clampInt((head.top - size * 0.3) * height, 0, height - 1), y0 = clampInt((head.top - Math.max(size * 0.95, size * 0.3 + 0.08)) * height, 0, height - 1);
  if (y1 - y0 < 4) return null;
  const half = Math.max(size * 0.3, 3 / width);
  const x0 = clampInt((head.x - half) * width, 2, width - 3), x1 = clampInt((head.x + half) * width, 2, width - 3);
  const columns = [];
  for (let x = x0; x <= x1; x++) {
    let hits = 0, sign = 0;
    for (let y = y0; y <= y1; y++) {
      const i = y * width + x;
      const d = gray[i + 1] - gray[i - 1];
      if (Math.abs(d) > threshold) { hits++; sign += Math.sign(d); }
    }
    const rows = y1 - y0 + 1;
    // A real line keeps the same edge direction (dark→light) all the way up.
    columns.push({ x, share: hits / rows, steady: Math.abs(sign) / Math.max(1, hits) });
  }
  const lines = columns.filter((column) => column.share >= 0.7 && column.steady >= 0.8);
  // Texture (curtains, foliage, stripes) fills the band with many separate edges; a pole makes one or two
  // runs of edge columns (its two sides, blurred a little by the small frame).
  let runs = 0, busy = 0;
  columns.forEach((column, index) => {
    if (column.share < 0.4) return;
    busy++;
    if (!index || columns[index - 1].share < 0.4) runs++;
  });
  if (!lines.length || runs > 2 || (columns.length >= 10 && busy > columns.length * 0.6)) return null;
  const best = lines.reduce((a, b) => (b.share > a.share ? b : a));
  return { x: best.x / width, strength: best.share };
}
