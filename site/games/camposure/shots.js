// Scoring candidate frames for "best of burst": open eyes, expressions, sharpness, and a steady phone.

/** Variance of the Laplacian of a greyscale image: higher means sharper. */
export function sharpness(gray, width, height) {
  let sum = 0, sumSquares = 0, count = 0;
  for (let y = 1; y < height - 1; y++) {
    for (let x = 1; x < width - 1; x++) {
      const i = y * width + x;
      const value = gray[i - width] + gray[i + width] + gray[i - 1] + gray[i + 1] - 4 * gray[i];
      sum += value; sumSquares += value * value; count++;
    }
  }
  if (!count) return 0;
  const mean = sum / count;
  return sumSquares / count - mean * mean;
}

/** Greyscale from RGBA pixels. */
export function toGray(rgba) {
  const gray = new Float32Array(rgba.length / 4);
  for (let i = 0, j = 0; i < rgba.length; i += 4, j++) gray[j] = 0.299 * rgba[i] + 0.587 * rgba[i + 1] + 0.114 * rgba[i + 2];
  return gray;
}

/**
 * Score one candidate frame (higher is better).
 * people: analysed people at that moment; sharp: sharpness value; shake: gyro shake estimate (0 = still).
 */
export function shotScore({ people = [], sharp = 0, shake = 0 }) {
  let score = 0;
  const faces = people.filter((person) => person.face?.hasBlendshapes);
  for (const { face } of faces) {
    // Closed eyes ruin a shot; a blink in a group is the classic failure.
    if (face.blink > 0.55 && face.blinkMax > 0.6) score -= 100;
    else score -= face.blink * 20;
    score += face.smile * 10;
    // Mid-word mouths look odd.
    if (face.mouthOpen > 0.35 && face.smile < 0.4) score -= 15;
    score -= face.lookDown * 10;
  }
  score += Math.log1p(Math.max(0, sharp)) * 6;
  score -= Math.min(shake, 3) * 12;
  return score;
}

/** Index of the best candidate. Ties keep the earliest (closest to when the shutter was pressed). */
export function bestShot(candidates) {
  let best = -1, bestScore = -Infinity;
  candidates.forEach((candidate, index) => {
    const score = shotScore(candidate);
    if (score > bestScore + 1e-9) { best = index; bestScore = score; }
  });
  return best;
}
