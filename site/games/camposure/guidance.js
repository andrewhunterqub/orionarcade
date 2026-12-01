// How to move the phone: a direction and size for moving/tilting it, a rotation, and closer/further.
// Everything is in screen terms, for animated arrows drawn over the preview.
//
// Moving or panning the phone shifts the picture the other way on screen. That holds for the rear
// camera and for the mirrored selfie preview alike, so the phone arrow is simply opposite to the
// shift the picture needs.
import { mainSubject } from './analysis.js';

const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

/**
 * input: { profile, people, mirrored, device: { known, roll }, horizon }
 * returns { move: { x, y } | null, rotate: degrees (positive = turn the phone clockwise) | 0, distance: -1 closer | 0 | 1 further, target }
 * move is in frame fractions (x right, y down) and only present when the offset is worth fixing.
 */
export function phoneGuidance({ profile, people = [], mirrored = false, device = {}, horizon = null, minMove = 0.06, objects = [], kind = null }) {
  const result = { move: null, rotate: 0, distance: 0, target: null };
  // Rotation: from the level sensor, or a detected horizon when there is no sensor.
  if (device.known && Math.abs(device.roll) > 2 && Math.abs(device.roll) < 30) result.rotate = -device.roll;
  // A horizon sloping down to the right means the phone is turned anticlockwise: turn it clockwise.
  else if (!device.known && horizon && Math.abs(horizon.tilt) > 2) result.rotate = mirrored ? -horizon.tilt : horizon.tilt;
  if (!profile?.people && kind && objects.length) {
    // Pets and dishes: bring the largest one towards the centre.
    const found = objects.filter((object) => object.kind === kind);
    if (found.length) {
      const main = found.reduce((a, b) => (a.box.w * a.box.h >= b.box.w * b.box.h ? a : b));
      const shiftX = 0.5 - (main.box.x + main.box.w / 2), shiftY = 0.5 - (main.box.y + main.box.h / 2);
      const move = { x: clamp(-(mirrored ? -shiftX : shiftX), -0.5, 0.5), y: clamp(-shiftY, -0.5, 0.5) };
      if (Math.hypot(move.x, move.y) >= minMove) result.move = move;
    }
    return result;
  }
  if (!profile?.people || !people.length) return result;

  const subjects = profile.group ? people.filter((person) => person.head) : [mainSubject(people)].filter((person) => person?.head);
  if (!subjects.length) return result;
  const heads = subjects.map((person) => person.head);
  const left = Math.min(...subjects.map((person) => Math.min(person.box.x, person.head.x - person.head.size / 2)));
  const right = Math.max(...subjects.map((person) => Math.max(person.box.x + person.box.w, person.head.x + person.head.size / 2)));
  const top = Math.min(...heads.map((head) => head.top));
  const centreX = (left + right) / 2;
  const eyeY = heads.reduce((sum, head) => sum + head.eyeY, 0) / heads.length;

  // Where the picture should be: centred across, eyes at the profile's eye line.
  const [low, high] = profile.eyeLine || [0.3, 0.4];
  const targetEye = profile.feet ? null : (low + high) / 2;
  let shiftX = 0.5 - centreX; // How far the picture must move (unmirrored image coordinates).
  let shiftY = targetEye === null ? 0 : targetEye - eyeY;
  // Only nudge vertically when the eyes are outside the comfortable band.
  if (targetEye !== null && eyeY >= low - 0.03 && eyeY <= high + 0.04) shiftY = 0;
  // Groups: the only vertical direction is room above the tallest head (matching the director).
  if (profile.group) shiftY = top < 0.03 ? 0.08 - top : 0;
  if (Math.abs(shiftX) < 0.08) shiftX = 0;
  const screenShiftX = mirrored ? -shiftX : shiftX;
  const move = { x: clamp(-screenShiftX, -0.5, 0.5), y: clamp(-shiftY, -0.5, 0.5) };
  if (Math.hypot(move.x, move.y) >= minMove) result.move = move;
  result.target = { x: mirrored ? 1 - 0.5 : 0.5, y: targetEye };

  // Distance: someone cut off or crammed against the edges → further; a small, distant subject → closer.
  const width = right - left, size = Math.max(...heads.map((head) => head.size));
  const cut = top < -0.01 || left < 0.02 || right > 0.98;
  if (cut || width > 0.94 || size > (profile.maxHead || 1)) result.distance = 1;
  else if (size < (profile.minHead || 0) && width < 0.6) result.distance = -1;
  // When everything must fit, sideways moves come second to stepping back.
  if (result.distance === 1 && cut && result.move) result.move = { x: result.move.x * 0.5, y: result.move.y * 0.5 };
  return result;
}
