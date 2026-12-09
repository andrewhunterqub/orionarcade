import { SKELETON_BONES, BONE_LIMB } from './poses.js';
// Draws tracking and composition guides over the preview. Coordinates come in frame space
// (0..1, unmirrored); the canvas covers the frame exactly, so mapping is a scale plus an optional flip.
const BONES = [[11, 12], [11, 13], [13, 15], [12, 14], [14, 16], [11, 23], [12, 24], [23, 24], [23, 25], [25, 27], [24, 26], [26, 28], [27, 29], [29, 31], [27, 31], [28, 30], [30, 32], [28, 32]];
// A sparse face outline (jaw, brows, eyes, nose, lips) from the 478-point mesh, enough to show tracking without clutter.
const FACE_POINTS = [10, 338, 297, 332, 284, 251, 389, 356, 454, 323, 361, 288, 397, 365, 379, 378, 400, 377, 152, 148, 176, 149, 150, 136, 172, 58, 132, 93, 234, 127, 162, 21, 54, 103, 67, 109,
  33, 160, 158, 133, 153, 144, 362, 385, 387, 263, 373, 380, 1, 4, 6, 168, 61, 291, 0, 17, 13, 14, 468, 473];

function makeStripes(context) {
  const tile = document.createElement('canvas');
  tile.width = tile.height = 12;
  const t = tile.getContext('2d');
  t.strokeStyle = '#ff3b30cc';
  t.lineWidth = 3;
  t.beginPath();
  t.moveTo(-3, 15); t.lineTo(15, -3);
  t.moveTo(-3, 3); t.lineTo(3, -3);
  t.moveTo(9, 15); t.lineTo(15, 9);
  t.stroke();
  return context.createPattern(tile, 'repeat');
}

// Animated phone-movement arrows: a sliding chevron arrow for moving/tilting, an arc for rotating,
// and corner arrows for closer/further. Positions are in screen pixels.
function label(context, text, x, y) {
  context.font = '700 14px system-ui, sans-serif';
  context.textAlign = 'center';
  context.textBaseline = 'middle';
  const w = context.measureText(text).width + 18;
  context.fillStyle = '#000000b0';
  context.beginPath();
  if (context.roundRect) context.roundRect(x - w / 2, y - 13, w, 26, 13); else context.rect(x - w / 2, y - 13, w, 26);
  context.fill();
  context.fillStyle = '#eaffde';
  context.fillText(text, x, y + 1);
}
function chevron(context, x, y, angle, size, alpha) {
  context.save();
  context.translate(x, y);
  context.rotate(angle);
  context.globalAlpha = alpha;
  context.beginPath();
  context.moveTo(-size * 0.5, -size * 0.7);
  context.lineTo(size * 0.35, 0);
  context.lineTo(-size * 0.5, size * 0.7);
  context.stroke();
  context.restore();
}
// A solid arrow from (x1, y1) to (x2, y2), outlined for contrast on any background.
function arrow(context, x1, y1, x2, y2, size, colour) {
  const angle = Math.atan2(y2 - y1, x2 - x1);
  const head = size * 2.4;
  const bx = x2 - Math.cos(angle) * head * 0.8, by = y2 - Math.sin(angle) * head * 0.8;
  const path = () => {
    context.beginPath();
    context.moveTo(x1, y1);
    context.lineTo(bx, by);
    context.moveTo(x2, y2);
    context.lineTo(x2 - Math.cos(angle - 0.5) * head, y2 - Math.sin(angle - 0.5) * head);
    context.moveTo(x2, y2);
    context.lineTo(x2 - Math.cos(angle + 0.5) * head, y2 - Math.sin(angle + 0.5) * head);
  };
  context.lineWidth = size + 4;
  context.strokeStyle = '#000000a0';
  path(); context.stroke();
  context.lineWidth = size;
  context.strokeStyle = colour;
  path(); context.stroke();
}
function drawMotion(context, motion, width, height, time) {
  const cx = width / 2, cy = height / 2, unit = Math.min(width, height);
  const phase = (time % 1200) / 1200; // Repeating animation, 1.2 s.
  const pulse = 0.5 - 0.5 * Math.cos(phase * Math.PI * 2);
  const keep = (x, y, margin = 80) => [Math.min(width - margin, Math.max(margin, x)), Math.min(height - 20, Math.max(20, y))];
  context.save();
  context.lineCap = 'round';
  context.lineJoin = 'round';
  if (motion.move) {
    const { x, y } = motion.move;
    const angle = Math.atan2(y * height, x * width);
    const length = Math.max(unit * 0.2, Math.min(unit * 0.34, Math.hypot(x * width, y * height) * 1.3));
    // The arrow grows out from the centre and back, so it reads as "move this way".
    const reach = length * (0.75 + 0.25 * pulse);
    arrow(context, cx, cy, cx + Math.cos(angle) * reach, cy + Math.sin(angle) * reach, Math.max(6, unit * 0.025), '#d3ef9b');
    const horizontal = Math.abs(x * width) > Math.abs(y * height);
    const text = horizontal ? `Move phone ${x > 0 ? 'right' : 'left'}` : `${motion.slide ? 'Move' : 'Tilt'} phone ${y > 0 ? 'down' : 'up'}`;
    label(context, text, ...keep(cx - Math.cos(angle) * 40, cy - Math.sin(angle) * 40 + (horizontal ? 36 : 0)));
  }
  if (Math.abs(motion.rotate) > 0) {
    // An arc around the centre, with a head that sweeps in the direction to turn the phone.
    const radius = unit * 0.2, clockwise = motion.rotate > 0;
    const start = -Math.PI / 2 - 0.9, end = -Math.PI / 2 + 0.9;
    const head = clockwise ? start + (end - start) * (0.35 + 0.65 * phase) : end - (end - start) * (0.35 + 0.65 * phase);
    for (const [lineWidth, colour] of [[9, '#00000080'], [5, '#ffcf70']]) {
      context.lineWidth = lineWidth;
      context.strokeStyle = colour;
      context.beginPath();
      if (clockwise) context.arc(cx, cy, radius, start, head);
      else context.arc(cx, cy, radius, head, end);
      context.stroke();
      chevron(context, cx + Math.cos(head) * radius, cy + Math.sin(head) * radius, head + (clockwise ? Math.PI / 2 : -Math.PI / 2), unit * 0.05, 1);
    }
    label(context, `Rotate phone ${clockwise ? '↻' : '↺'} ${Math.round(Math.abs(motion.rotate))}°`, ...keep(cx, cy - radius - 26));
  }
  if (motion.orient) {
    // A phone outline turning a quarter turn: to landscape (clockwise) or back to portrait.
    const toLandscape = motion.orient === 'landscape';
    const t = Math.min(1, phase * 1.4), eased = t * t * (3 - 2 * t);
    const angle = (toLandscape ? eased : 1 - eased) * Math.PI / 2;
    const w = unit * 0.16, h = unit * 0.3;
    context.save();
    context.translate(cx, cy);
    context.rotate(angle);
    for (const [lineWidth, colour] of [[9, '#00000080'], [5, '#d3ef9b']]) {
      context.lineWidth = lineWidth;
      context.strokeStyle = colour;
      context.beginPath();
      if (context.roundRect) context.roundRect(-w / 2, -h / 2, w, h, w * 0.18); else context.rect(-w / 2, -h / 2, w, h);
      context.stroke();
    }
    context.restore();
    label(context, toLandscape ? 'Turn phone sideways' : 'Turn phone upright', ...keep(cx, cy + h * 0.75 + 20));
  }
  if (motion.distance) {
    // Four diagonal arrows: outwards for "further away", inwards for "closer".
    const outwards = motion.distance > 0;
    const inner = unit * 0.16, outer = unit * (0.3 + 0.04 * pulse);
    for (const [sx, sy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) {
      const from = outwards ? inner : outer, to = outwards ? outer : inner;
      const k = Math.SQRT1_2;
      arrow(context, cx + sx * from * k, cy + sy * from * k, cx + sx * to * k, cy + sy * to * k, Math.max(5, unit * 0.02), '#d3ef9b');
    }
    label(context, outwards ? motion.furtherText || 'Further away' : motion.closerText || 'Closer', ...keep(cx, cy + unit * 0.36));
  }
  context.restore();
}

export function createOverlay(canvas) {
  const context = canvas.getContext('2d');
  let width = 0, height = 0, ratio = 1, stripes = null;
  function resize() {
    ratio = Math.min(window.devicePixelRatio || 1, 2);
    const rect = canvas.getBoundingClientRect();
    if (Math.round(rect.width * ratio) !== canvas.width || Math.round(rect.height * ratio) !== canvas.height) {
      canvas.width = Math.round(rect.width * ratio);
      canvas.height = Math.round(rect.height * ratio);
    }
    width = rect.width; height = rect.height;
  }
  return {
    resize,
    clear() { context.clearRect(0, 0, canvas.width, canvas.height); },
    /**
     * state: { people, mirrored, showTracking, profile, ready, focusIssue, subject }
     */
    draw({ people = [], mirrored = false, showTracking = true, profile = null, ready = false, subject = null, highlight = null, guides = [], objects = [], horizon = null, zebra = null, motion = null, time = 0, shadowEdge = null, headCue = null }) {
      // Measured in layout() (resize); only measure here if that hasn't happened yet.
      if (!width || !height) resize();
      context.setTransform(ratio, 0, 0, ratio, 0, 0);
      context.clearRect(0, 0, width, height);
      const X = (x) => (mirrored ? 1 - x : x) * width, Y = (y) => y * height;
      const accent = ready ? '#9be37a' : '#d3ef9b';
      // Target band for the eyes (portrait-style profiles).
      if (profile?.eyeLine && subject?.head && !profile.group && !profile.feet) {
        const [low, high] = profile.eyeLine;
        const inBand = subject.head.eyeY >= low - 0.03 && subject.head.eyeY <= high + 0.04;
        context.fillStyle = inBand ? '#9be37a18' : '#ffcf7018';
        context.fillRect(0, Y(low), width, Y(high) - Y(low));
        context.setLineDash([6, 6]);
        context.strokeStyle = inBand ? '#9be37a88' : '#ffcf7088';
        context.lineWidth = 1;
        context.beginPath();
        context.moveTo(0, Y(low)); context.lineTo(width, Y(low));
        context.moveTo(0, Y(high)); context.lineTo(width, Y(high));
        context.stroke();
        context.setLineDash([]);
      }
      if (zebra) {
        // Diagonal stripes over areas bright enough to lose detail.
        stripes ??= makeStripes(context);
        context.fillStyle = stripes;
        const cellW = width / zebra.width, cellH = height / zebra.height;
        for (let y = 0; y < zebra.height; y++) {
          for (let x = 0; x < zebra.width; x++) {
            const i = (y * zebra.width + x) * 4;
            if (0.2126 * zebra.data[i] + 0.7152 * zebra.data[i + 1] + 0.0722 * zebra.data[i + 2] < 248) continue;
            const screenX = mirrored ? width - (x + 1) * cellW : x * cellW;
            context.fillRect(screenX, y * cellH, cellW + 0.5, cellH + 0.5);
          }
        }
      }
      for (const { points, diffs, move } of guides) {
        if (move) {
          // Animated arrow from the live joint towards where the outline wants it.
          const pulse = 0.55 + 0.45 * (0.5 - 0.5 * Math.cos(((time % 1200) / 1200) * Math.PI * 2));
          const x1 = X(move.from.x), y1 = Y(move.from.y), x2 = X(move.to.x), y2 = Y(move.to.y);
          if (Math.hypot(x2 - x1, y2 - y1) > 18) arrow(context, x1, y1, x1 + (x2 - x1) * pulse, y1 + (y2 - y1) * pulse, 7, '#ffb15c');
        }
        // Pose idea outline: green where the limb matches, amber where it needs to move.
        context.lineCap = 'round';
        context.lineWidth = 10;
        for (const [a, b] of SKELETON_BONES) {
          const limb = BONE_LIMB[`${a}-${b}`];
          const diff = limb ? diffs?.[limb] : 0;
          context.strokeStyle = diff == null ? '#ffffff40' : diff <= 25 ? '#9be37a80' : '#ffb15c99';
          context.beginPath();
          context.moveTo(X(points[a].x), Y(points[a].y));
          context.lineTo(X(points[b].x), Y(points[b].y));
          context.stroke();
        }
        const neck = { x: (points.leftShoulder.x + points.rightShoulder.x) / 2, y: points.leftShoulder.y };
        const radius = Math.abs(neck.y - points.head.y) * height * 0.62;
        context.lineWidth = 6;
        context.strokeStyle = '#ffffff40';
        context.beginPath();
        context.arc(X(points.head.x), Y(points.head.y), radius, 0, Math.PI * 2);
        context.stroke();
      }
      if (horizon) {
        // Detected horizon: green on a third line, amber elsewhere.
        const onThird = Math.abs(horizon.y - 1 / 3) < 0.05 || Math.abs(horizon.y - 2 / 3) < 0.05;
        const slope = Math.tan(horizon.tilt * Math.PI / 180) * (mirrored ? -1 : 1);
        context.strokeStyle = onThird && Math.abs(horizon.tilt) <= 2 ? '#9be37acc' : '#ffcf70cc';
        context.lineWidth = 2;
        context.setLineDash([10, 6]);
        context.beginPath();
        context.moveTo(0, Y(horizon.y) - width / 2 * slope);
        context.lineTo(width, Y(horizon.y) + width / 2 * slope);
        context.stroke();
        context.setLineDash([]);
      }
      if (shadowEdge) {
        // Mark the edge a shadow is coming in from (mirrored previews swap left and right).
        const edge = mirrored && (shadowEdge === 'left' || shadowEdge === 'right') ? (shadowEdge === 'left' ? 'right' : 'left') : shadowEdge;
        const band = Math.min(width, height) * 0.06;
        const gradient = { top: [0, 0, 0, band], bottom: [0, height, 0, height - band], left: [0, 0, band, 0], right: [width, 0, width - band, 0] }[edge];
        const fill = context.createLinearGradient(...gradient);
        fill.addColorStop(0, '#ffb15ccc');
        fill.addColorStop(1, '#ffb15c00');
        context.fillStyle = fill;
        if (edge === 'top') context.fillRect(0, 0, width, band);
        else if (edge === 'bottom') context.fillRect(0, height - band, width, band);
        else if (edge === 'left') context.fillRect(0, 0, band, height);
        else context.fillRect(width - band, 0, band, height);
        label(context, 'Shadow', edge === 'left' ? band + 40 : edge === 'right' ? width - band - 40 : width / 2, edge === 'top' ? band + 16 : edge === 'bottom' ? height - band - 16 : height / 2);
      }
      if (headCue) {
        // Small animated arrows at the head: chin up/down, straighten, or turn the face.
        const pulse = 0.5 - 0.5 * Math.cos(((time % 1200) / 1200) * Math.PI * 2);
        const hx = X(headCue.x), hy = Y(headCue.y), r = Math.max(24, headCue.size * height * 0.6);
        const flip = mirrored ? -1 : 1;
        context.save();
        context.lineCap = 'round';
        if (headCue.kind === 'chinDown' || headCue.kind === 'chinUp') {
          const dir = headCue.kind === 'chinDown' ? 1 : -1; // chinDown: "chin down a touch".
          const x = hx + r * 1.25, y = Y(headCue.chinY);
          arrow(context, x, y - dir * r * 0.35, x, y + dir * r * (0.2 + 0.3 * pulse), 6, '#ffb15c');
        } else if (headCue.kind === 'roll') {
          // Turn the head back towards upright: opposite to its tilt, flipped for a mirrored preview.
          const clockwise = (headCue.roll < 0) !== mirrored;
          const start = -Math.PI / 2 - 0.7, end = -Math.PI / 2 + 0.7, head = clockwise ? start + (end - start) * (0.4 + 0.6 * pulse) : end - (end - start) * (0.4 + 0.6 * pulse);
          context.lineWidth = 6;
          context.strokeStyle = '#ffb15c';
          context.beginPath();
          if (clockwise) context.arc(hx, hy, r * 1.3, start, head); else context.arc(hx, hy, r * 1.3, head, end);
          context.stroke();
        } else if (headCue.kind === 'turn') {
          // Face turned away: turn back towards the lens. Three-quarter: a small turn either way (shown to the right).
          const way = (headCue.yaw ? -Math.sign(headCue.yaw) : 1) * flip;
          const y = Math.max(16, Y(headCue.top) - 14); // Above the head, clear of the eyes.
          arrow(context, hx - way * r * 0.5, y, hx + way * r * (0.4 + 0.5 * pulse), y, 6, '#ffb15c');
        }
        context.restore();
      }
      if (motion) drawMotion(context, motion, width, height, time);
      if (!showTracking) return;
      for (const { box, label } of objects) {
        // Corner brackets around detected pets and dishes.
        const x0 = X(box.x), x1 = X(box.x + box.w), y0 = Y(box.y), y1 = Y(box.y + box.h);
        const left = Math.min(x0, x1), right = Math.max(x0, x1);
        const arm = Math.min(24, (right - left) / 4, (y1 - y0) / 4);
        context.strokeStyle = '#d3ef9bcc';
        context.lineWidth = 3;
        context.beginPath();
        for (const [x, y, dx, dy] of [[left, y0, 1, 1], [right, y0, -1, 1], [left, y1, 1, -1], [right, y1, -1, -1]]) {
          context.moveTo(x + dx * arm, y); context.lineTo(x, y); context.lineTo(x, y + dy * arm);
        }
        context.stroke();
        context.fillStyle = '#d3ef9b';
        context.font = '700 12px system-ui, sans-serif';
        context.textAlign = 'left';
        context.fillText(label, left + 4, Math.max(14, y0 - 6));
      }
      for (const person of people) {
        const main = person === subject;
        // With a pose outline showing, the live skeleton steps back so the outline reads clearly.
        const posing = guides.length > 0;
        const alpha = posing ? '55' : main ? 'dd' : '88';
        if (person.landmarks) {
          const points = person.landmarks;
          context.lineWidth = main ? 3 : 2;
          context.lineCap = 'round';
          context.strokeStyle = `${accent}${alpha}`;
          context.beginPath();
          for (const [a, b] of BONES) {
            const p = points[a], q = points[b];
            if ((p.visibility ?? 1) < 0.5 || (q.visibility ?? 1) < 0.5) continue;
            context.moveTo(X(p.x), Y(p.y));
            context.lineTo(X(q.x), Y(q.y));
          }
          context.stroke();
          context.fillStyle = `#ffffff${alpha}`;
          for (let index = 11; index < 33; index++) {
            const p = points[index];
            if ((p.visibility ?? 1) < 0.5 || (index > 16 && index < 23)) continue;
            context.beginPath();
            context.arc(X(p.x), Y(p.y), main ? 3.5 : 2.5, 0, Math.PI * 2);
            context.fill();
          }
          // Flag joints that a frame edge cuts through.
          for (const cut of person.pose?.cuts || []) {
            const indices = { knee: [25, 26], ankle: [27, 28], elbow: [13, 14], wrist: [15, 16], hip: [23, 24] }[cut.joint];
            for (const index of indices) {
              const p = points[index];
              if (Math.abs((cut.edge === 'bottom' ? p.y - 1 : cut.edge === 'left' ? p.x : p.x - 1)) > 0.04) continue;
              context.strokeStyle = '#ff8a7a';
              context.lineWidth = 2.5;
              context.beginPath();
              context.arc(X(p.x), Y(Math.min(p.y, 0.985)), 10, 0, Math.PI * 2);
              context.stroke();
            }
          }
        }
        if (person.faceLandmarks && !posing) {
          context.fillStyle = `${accent}${main ? 'cc' : '77'}`;
          for (const index of FACE_POINTS) {
            const p = person.faceLandmarks[index];
            if (!p) continue;
            context.fillRect(X(p.x) - 1.2, Y(p.y) - 1.2, 2.4, 2.4);
          }
        }
        if (person.face?.hasBlendshapes && person.face.blink > 0.55 && person.faceLandmarks) {
          const eye = person.faceLandmarks[168];
          context.fillStyle = '#ff8a7a';
          context.font = '600 13px system-ui, sans-serif';
          context.textAlign = 'center';
          context.fillText('blink', X(eye.x), Y(person.face.box.y) - 6);
        }
      }
      if (highlight === 'headroom' && subject?.head) {
        context.strokeStyle = '#ffcf70';
        context.lineWidth = 2;
        context.setLineDash([4, 4]);
        context.beginPath();
        context.moveTo(0, Y(Math.max(0, subject.head.top)));
        context.lineTo(width, Y(Math.max(0, subject.head.top)));
        context.stroke();
        context.setLineDash([]);
      }
    },
  };
}
