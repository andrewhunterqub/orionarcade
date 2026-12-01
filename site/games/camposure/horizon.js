// Finds a strong horizontal light/dark boundary (sky against land or sea) in a small luminance image.
// Used for scenery: horizon placement on a third, and tilt when no motion sensors are available.

function luminance(data, width, x, y) {
  const i = (y * width + x) * 4;
  return 0.2126 * data[i] + 0.7152 * data[i + 1] + 0.0722 * data[i + 2];
}

/** Row (0..1) of the strongest vertical brightness change between columns x0..x1, with its strength. */
function boundary(data, width, height, x0, x1) {
  const rows = [];
  for (let y = 0; y < height; y++) {
    let sum = 0;
    for (let x = x0; x < x1; x++) sum += luminance(data, width, x, y);
    rows.push(sum / (x1 - x0));
  }
  let best = -1, strength = 0;
  const from = Math.max(2, Math.floor(height * 0.1)), to = Math.min(height - 2, Math.ceil(height * 0.9));
  for (let y = from; y < to; y++) {
    // Compare two rows above with two rows below to ignore single-row noise.
    const change = Math.abs((rows[y - 2] + rows[y - 1]) - (rows[y] + rows[y + 1])) / 2;
    if (change > strength) { strength = change; best = y; }
  }
  return { y: best / height, strength };
}

/**
 * Returns { y, tilt, strength } or null when there is no clear horizon.
 * y: 0..1 from the top; tilt: degrees, positive when the right side is lower (picture rotated clockwise).
 */
export function findHorizon(data, width, height, { minStrength = 28 } = {}) {
  if (width < 8 || height < 8) return null;
  const whole = boundary(data, width, height, 0, width);
  if (whole.strength < minStrength) return null;
  const third = Math.floor(width / 3);
  const left = boundary(data, width, height, 0, third);
  const right = boundary(data, width, height, width - third, width);
  let tilt = 0;
  if (left.strength > minStrength * 0.6 && right.strength > minStrength * 0.6 && Math.abs(left.y - right.y) < 0.25) {
    // The two strips' centres are (width - third) pixels apart.
    tilt = Math.atan2((right.y - left.y) * height, width - third) * 180 / Math.PI;
  }
  return { y: whole.y, tilt, strength: whole.strength };
}
