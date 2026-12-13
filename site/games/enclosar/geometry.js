// Plane geometry for measuring: homographies (mat millimetres <-> photo pixels), the camera's position
// recovered from one, height (parallax) correction, convex hulls and minimum-area rectangles.

/** Solve A x = b (n×n, row-major arrays) by Gaussian elimination with partial pivoting. */
export function solve(A, b) {
  const n = b.length, M = A.map((row, i) => [...row, b[i]]);
  for (let c = 0; c < n; c++) {
    let p = c;
    for (let r = c + 1; r < n; r++) if (Math.abs(M[r][c]) > Math.abs(M[p][c])) p = r;
    if (Math.abs(M[p][c]) < 1e-12) return null;
    [M[c], M[p]] = [M[p], M[c]];
    for (let r = 0; r < n; r++) {
      if (r === c) continue;
      const f = M[r][c] / M[c][c];
      for (let k = c; k <= n; k++) M[r][k] -= f * M[c][k];
    }
  }
  return M.map((row, i) => row[n] / row[i]);
}

/** Normalising similarity for a point set (Hartley): centroid to 0, mean distance √2. */
function normaliser(points) {
  const cx = points.reduce((s, p) => s + p.x, 0) / points.length, cy = points.reduce((s, p) => s + p.y, 0) / points.length;
  const d = points.reduce((s, p) => s + Math.hypot(p.x - cx, p.y - cy), 0) / points.length || 1;
  const k = Math.SQRT2 / d;
  return [k, 0, -k * cx, 0, k, -k * cy, 0, 0, 1];
}

/** 3×3 matrices as flat row-major arrays of 9. */
export function multiply(a, b) {
  const r = new Array(9);
  for (let i = 0; i < 3; i++) for (let j = 0; j < 3; j++) r[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
  return r;
}
export function invert(m) {
  const [a, b, c, d, e, f, g, h, i] = m;
  const A = e * i - f * h, B = -(d * i - f * g), C = d * h - e * g;
  const det = a * A + b * B + c * C;
  if (Math.abs(det) < 1e-15) return null;
  return [A / det, -(b * i - c * h) / det, (b * f - c * e) / det, B / det, (a * i - c * g) / det, -(a * f - c * d) / det, C / det, -(a * h - b * g) / det, (a * e - b * d) / det];
}
export function apply(H, x, y) {
  const w = H[6] * x + H[7] * y + H[8];
  return { x: (H[0] * x + H[1] * y + H[2]) / w, y: (H[3] * x + H[4] * y + H[5]) / w };
}

/** Least-squares homography taking each src point to its dst point (at least 4 pairs). */
export function homography(src, dst) {
  if (src.length < 4) return null;
  const Ts = normaliser(src), Td = normaliser(dst);
  const s = src.map((p) => apply(Ts, p.x, p.y)), d = dst.map((p) => apply(Td, p.x, p.y));
  // Normal equations for h (h33 = 1).
  const AtA = Array.from({ length: 8 }, () => new Array(8).fill(0)), Atb = new Array(8).fill(0);
  const add = (row, rhs) => { for (let i = 0; i < 8; i++) { Atb[i] += row[i] * rhs; for (let j = 0; j < 8; j++) AtA[i][j] += row[i] * row[j]; } };
  for (let k = 0; k < s.length; k++) {
    const { x, y } = s[k], { x: u, y: v } = d[k];
    add([x, y, 1, 0, 0, 0, -u * x, -u * y], u);
    add([0, 0, 0, x, y, 1, -v * x, -v * y], v);
  }
  const h = solve(AtA, Atb);
  if (!h) return null;
  const Hn = [...h, 1];
  const H = multiply(invert(Td), multiply(Hn, Ts));
  return H.map((value) => value / H[8]);
}

/** RMS distance (in dst units) between mapped src points and dst points. */
export function reprojectionError(H, src, dst) {
  let sum = 0;
  for (let k = 0; k < src.length; k++) { const p = apply(H, src[k].x, src[k].y); sum += (p.x - dst[k].x) ** 2 + (p.y - dst[k].y) ** 2; }
  return Math.sqrt(sum / src.length);
}

/**
 * Where the camera was, from the homography H (mat mm -> image px) of a w×h photo.
 * The focal length comes from the homography itself when the view is oblique enough to fix it,
 * otherwise from a typical phone main camera. Returns { f, centre: {x, y, z} } in mat millimetres
 * (z = height above the mat).
 */
export function cameraPose(H, width, height) {
  const cx = width / 2, cy = height / 2;
  // Move the principal point to the origin.
  const h = multiply([1, 0, -cx, 0, 1, -cy, 0, 0, 1], H);
  const [h11, h12, h13, h21, h22, h23, h31, h32, h33] = h;
  const guesses = [];
  const a = h31 * h32, b = h31 * h31 - h32 * h32;
  if (Math.abs(a) > 1e-12) guesses.push(-(h11 * h12 + h21 * h22) / a);
  if (Math.abs(b) > 1e-12) guesses.push(-(h11 * h11 + h21 * h21 - h12 * h12 - h22 * h22) / b);
  const typical = 0.8 * Math.max(width, height);
  const valid = guesses.filter((f2) => f2 > 0).map(Math.sqrt).filter((f) => f > 0.45 * Math.max(width, height) && f < 2.5 * Math.max(width, height));
  // A nearly straight-down view can't fix f; the typical value is then just as good (heights barely matter there).
  const f = valid.length ? valid.reduce((s, v) => s + v, 0) / valid.length : typical;
  const k = (v) => [v[0] / f, v[1] / f, v[2]];
  const r1 = k([h11, h21, h31]), r2 = k([h12, h22, h32]), t0 = k([h13, h23, h33]);
  const lambda = 2 / (Math.hypot(...r1) + Math.hypot(...r2));
  const R1 = r1.map((v) => v * lambda), R2 = r2.map((v) => v * lambda), t = t0.map((v) => v * lambda);
  const R3 = [R1[1] * R2[2] - R1[2] * R2[1], R1[2] * R2[0] - R1[0] * R2[2], R1[0] * R2[1] - R1[1] * R2[0]];
  // Camera centre C = -Rᵀ t, with R = [R1 R2 R3] as columns.
  const C = [-(R1[0] * t[0] + R1[1] * t[1] + R1[2] * t[2]), -(R2[0] * t[0] + R2[1] * t[1] + R2[2] * t[2]), -(R3[0] * t[0] + R3[1] * t[1] + R3[2] * t[2])];
  return { f, centre: { x: C[0], y: C[1], z: Math.abs(C[2]) }, fromPhoto: valid.length > 0 };
}

/**
 * A point seen at mat position p (where its ray meets the mat) actually lies at height `height` above the mat:
 * slide it back along the ray towards the camera.
 */
export function atHeight(p, camera, height) {
  if (!camera || !height) return { ...p };
  const k = Math.max(0, (camera.centre.z - height) / camera.centre.z);
  return { x: camera.centre.x + (p.x - camera.centre.x) * k, y: camera.centre.y + (p.y - camera.centre.y) * k };
}

/** Convex hull (Andrew's monotone chain), counter-clockwise. */
export function convexHull(points) {
  const pts = [...points].sort((a, b) => a.x - b.x || a.y - b.y);
  if (pts.length < 3) return pts;
  const cross = (o, a, b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
  const lower = [], upper = [];
  for (const p of pts) { while (lower.length >= 2 && cross(lower[lower.length - 2], lower[lower.length - 1], p) <= 0) lower.pop(); lower.push(p); }
  for (let i = pts.length - 1; i >= 0; i--) { const p = pts[i]; while (upper.length >= 2 && cross(upper[upper.length - 2], upper[upper.length - 1], p) <= 0) upper.pop(); upper.push(p); }
  upper.pop(); lower.pop();
  return lower.concat(upper);
}

/** Minimum-area enclosing rectangle of a point set: { cx, cy, w, h, angle } (angle in radians, w ≥ h). */
export function minAreaRect(points) {
  const hull = convexHull(points);
  let best = null;
  for (let i = 0; i < hull.length; i++) {
    const a = hull[i], b = hull[(i + 1) % hull.length];
    const angle = Math.atan2(b.y - a.y, b.x - a.x), c = Math.cos(angle), s = Math.sin(angle);
    let minU = Infinity, maxU = -Infinity, minV = Infinity, maxV = -Infinity;
    for (const p of hull) {
      const u = p.x * c + p.y * s, v = -p.x * s + p.y * c;
      if (u < minU) minU = u; if (u > maxU) maxU = u; if (v < minV) minV = v; if (v > maxV) maxV = v;
    }
    const area = (maxU - minU) * (maxV - minV);
    if (!best || area < best.area) {
      const mu = (minU + maxU) / 2, mv = (minV + maxV) / 2;
      best = { area, cx: mu * c - mv * s, cy: mu * s + mv * c, w: maxU - minU, h: maxV - minV, angle };
    }
  }
  if (!best) return null;
  // Keep the long side along the angle, and the angle within ±90°.
  if (best.h > best.w) { [best.w, best.h] = [best.h, best.w]; best.angle += Math.PI / 2; }
  while (best.angle > Math.PI / 2) best.angle -= Math.PI;
  while (best.angle <= -Math.PI / 2) best.angle += Math.PI;
  return best;
}

export const median = (values) => {
  if (!values.length) return NaN;
  const s = Float64Array.from(values).sort(), m = s.length >> 1;
  return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2;
};
