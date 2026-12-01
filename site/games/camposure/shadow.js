// Overhead shots: find a shadow reaching into the frame from an edge (typically the phone's or the
// photographer's own shadow when shooting food or a flat lay from above).

/**
 * data: RGBA pixels of a small image (width × height). Returns { edge, area, depth } or null.
 * edge: 'bottom' | 'top' | 'left' | 'right' — where the shadow comes in from (as the camera sees it).
 */
export function findEdgeShadow(data, width, height, { minArea = 0.04, maxArea = 0.5 } = {}) {
  const count = width * height;
  if (count < 64) return null;
  const lum = new Float32Array(count);
  for (let i = 0; i < count; i++) lum[i] = 0.2126 * data[i * 4] + 0.7152 * data[i * 4 + 1] + 0.0722 * data[i * 4 + 2];
  const sorted = Float32Array.from(lum).sort();
  const median = sorted[count >> 1];
  if (median < 60) return null; // Too dark overall to tell a shadow from the scene.
  const dark = (i) => lum[i] < median * 0.62;
  // Flood-fill dark pixels connected to the frame edge.
  const seen = new Uint8Array(count), stack = [];
  const touches = { top: 0, bottom: 0, left: 0, right: 0 };
  for (let x = 0; x < width; x++) { stack.push(x, (height - 1) * width + x); }
  for (let y = 0; y < height; y++) { stack.push(y * width, y * width + width - 1); }
  let area = 0, sum = 0;
  while (stack.length) {
    const i = stack.pop();
    if (seen[i] || !dark(i)) continue;
    seen[i] = 1;
    area++; sum += lum[i];
    const x = i % width, y = (i / width) | 0;
    if (y === 0) touches.top++;
    if (y === height - 1) touches.bottom++;
    if (x === 0) touches.left++;
    if (x === width - 1) touches.right++;
    if (x > 0) stack.push(i - 1);
    if (x < width - 1) stack.push(i + 1);
    if (y > 0) stack.push(i - width);
    if (y < height - 1) stack.push(i + width);
  }
  const fraction = area / count;
  if (fraction < minArea || fraction > maxArea) return null;
  // A cast shadow comes in from one side. Dark surroundings (a slate or table around a plate) touch
  // opposite edges or most of the border, so they don't count.
  if ((touches.top && touches.bottom) || (touches.left && touches.right)) return null;
  const ranked = Object.entries(touches).sort((a, b) => b[1] - a[1]);
  const total = ranked.reduce((sum, [, n]) => sum + n, 0);
  if (ranked.filter(([, n]) => n > 0).length > 2 || ranked[0][1] < total * 0.6) return null;
  const edge = ranked[0][0];
  return { edge, area: fraction, depth: 1 - sum / area / median };
}
