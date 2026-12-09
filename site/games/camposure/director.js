// Live directing: turns measurements of people, light and the phone into short, ranked directions.
// Directions are phrased for the person holding the camera ("Step back", "Ask them to …") on the
// rear camera, and for yourself on the front camera ("Hold the phone …").
import { mainSubject } from './analysis.js';

// How each photo type wants people framed. Values are frame fractions.
export const profiles = {
  portrait: { people: true, eyeLine: [0.26, 0.42], minHead: 0.09, maxHead: 0.8, headroom: [0.02, 0.2], extents: ['closeup', 'headShoulders', 'waist', 'threeQuarter', 'full'], pose: true, turn: true, smile: true },
  outfit: { people: true, eyeLine: [0.06, 0.25], minHead: 0.04, maxHead: 0.14, headroom: [0.02, 0.12], extents: ['full'], pose: true, turn: true, feet: true, tallCamera: true },
  selfie: { people: true, eyeLine: [0.28, 0.45], minHead: 0.2, maxHead: 0.62, headroom: [0.01, 0.2], extents: ['closeup', 'headShoulders', 'waist'], pose: false, gaze: true, smile: true },
  groupSelfie: { people: true, group: true, eyeLine: [0.25, 0.5], minHead: 0.1, maxHead: 0.45, headroom: [0.02, 0.22], extents: ['closeup', 'headShoulders', 'waist'], gaze: true },
  group: { people: true, group: true, eyeLine: [0.2, 0.45], minHead: 0.04, maxHead: 0.3, headroom: [0.03, 0.25], extents: ['headShoulders', 'waist', 'threeQuarter', 'full'] },
  food: { people: false }, scenery: { people: false }, pet: { people: false }, concert: { people: false },
};

const ARROWS = { left: '←', right: '→', up: '↑', down: '↓' };

// With the phone on a tripod, "hold the phone…" directions become things you can do yourself.
const TRIPOD = [
  [/^Hold the phone further away/, 'Step back from the camera'],
  [/^Hold the phone a little further away/, 'Step back a little'],
  [/^Bring the phone a little closer/, 'Step a little closer to the camera'],
  [/^Someone is cut off: hold the phone further away/, 'Someone is cut off: everyone step back'],
  [/^Raise the phone to eye level or a little above/, 'Raise the camera to your eye level'],
  [/^Tilt the phone down a little/, 'Tilt the camera down a little'],
  [/^Tilt the phone up a little/, 'Tilt the camera up a little'],
];
// A selfie with the back camera, phone in hand: the person can't see the screen, so directions are
// spoken against their own body. The back camera held facing you sits where a front camera would, so
// the selfie logic applies as if mirrored (your left is the mirror-image left).
const REAR_SELFIE = [
  [/^Move the phone (left|right)/, 'Move the phone to your $1'],
  [/^Look at the lens, not the screen/, 'Look at the camera lens on the back of the phone'],
];
export function assess(input) {
  if (input.rearSelfie && !input.frontCamera) {
    const result = assessFrame({ ...input, frontCamera: true, mirrored: true, selfDirected: false });
    // The back camera is not the wide front one: no edge-stretch warning.
    result.issues = result.issues.filter((issue) => issue.id !== 'edgeStretch');
    for (const issue of result.issues) {
      for (const [pattern, replacement] of REAR_SELFIE) if (pattern.test(issue.text)) { issue.text = issue.text.replace(pattern, replacement); break; }
    }
    return result;
  }
  const result = assessFrame(input);
  if (input.selfDirected && !input.frontCamera) {
    for (const issue of result.issues) {
      // Keep any reason after the colon, e.g. "…: your head is cut off".
      for (const [pattern, replacement] of TRIPOD) if (pattern.test(issue.text)) { issue.text = issue.text.replace(pattern, replacement); break; }
    }
  }
  return result;
}

/**
 * Build the list of things to fix for this frame.
 * input: { scene, people, frontCamera, mirrored, light: {frame, face}, device: {roll, pitch, steady, known} }
 * Each issue: { id, priority (higher first), weight (score penalty), who, text, arrow?, blocking? }
 */
function assessFrame({ scene, people = [], frontCamera = false, mirrored = frontCamera, light = {}, device = {}, motion = 0, zoom = null, objects = null, horizon = null, selfDirected = false, aspect = 1, overhead = null, autoStraighten = false, background = null, blur = false }) {
  const profile = profiles[scene] || profiles.portrait;
  const issues = [];
  const add = (issue) => issues.push({ weight: 10, priority: 50, who: 'camera', ...issue });
  // Screen arrow for "the subject should move this way in the picture". Mirrored previews flip left/right.
  const screen = (direction) => (mirrored && (direction === 'left' || direction === 'right') ? (direction === 'left' ? 'right' : 'left') : direction);
  // "You" phrasing when you are the subject: front camera, or the rear camera on a tripod with you in the shot.
  const you = frontCamera || selfDirected;

  if (device.known && Math.abs(device.roll) > 2.5 && Math.abs(device.roll) < 30 && scene !== 'concert') {
    // Auto-straighten will level small tilts in the saved photo, so then it's only advice.
    const fixedLater = autoStraighten && Math.abs(device.roll) <= 8 && scene !== 'concert';
    add({ id: 'level', priority: profile.people ? 45 : 70, weight: fixedLater ? 4 : Math.min(15, Math.abs(device.roll) * 2), text: `Level the phone (${Math.round(Math.abs(device.roll))}° tilt)`, arrow: device.roll > 0 ? 'ccw' : 'cw' });
  }
  if (motion > 1.2) add({ id: 'steady', priority: 85, weight: 15, text: 'Hold still', blocking: true });

  if (scene === 'pet' && device.known && device.pitch < -30) {
    add({ id: 'petLevel', priority: 60, weight: 10, arrow: 'down', text: 'Get down to your pet’s eye level' });
  }
  if (scene === 'food' && device.known && device.pitch < -15 && device.pitch > -65) {
    add({ id: 'foodAngle', priority: 20, weight: 2, soft: true, text: 'Try straight overhead for flat dishes, or lower for tall ones' });
  }
  if ((scene === 'pet' || scene === 'food') && objects) objectIssues(scene, objects, add, device);
  if (scene === 'scenery' && horizon) {
    if (!device.known && Math.abs(horizon.tilt) > 2) {
      // Tilt is measured on the raw image; a mirrored preview turns the other way.
      add({ id: 'horizonTilt', priority: 70, weight: 12, arrow: (horizon.tilt > 0) !== mirrored ? 'cw' : 'ccw', text: 'Straighten the horizon' });
    }
    if (Math.abs(horizon.y - 0.5) < 0.07) {
      add({ id: 'horizonMiddle', priority: 30, weight: 5, arrow: horizon.y >= 0.5 ? 'up' : 'down', text: 'Horizon in the middle: put it on a third line' });
    }
  }
  if (overhead) {
    // Shooting straight down: the phone (and you) sit between the light and the subject.
    const zoomTip = zoom && zoom.max >= 2 && zoom.value < 1.5 ? ', or raise the phone and zoom to 2×' : '';
    const shadow = overhead.shadow;
    if (shadow) {
      const text = shadow.edge === 'bottom' ? `Your shadow is in the frame: turn so the light is beside you, not behind you${zoomTip}` :
        shadow.edge === 'top' ? `A shadow is coming in from the far side: move the dish or the lamp${zoomTip}` :
          `A shadow is coming in from the ${shadow.edge}: shift the phone or step aside so it clears the frame${zoomTip}`;
      add({ id: 'phoneShadow', priority: 75, weight: 14, who: 'light', text, raise: Boolean(zoomTip) });
    } else {
      add({ id: 'overheadTip', priority: 12, weight: 1, who: 'light', soft: true, text: 'From above, keep the light beside you so the phone’s shadow stays out of the picture' });
    }
  }
  if (scene === 'concert' && people.length) {
    // The decisive moment: shoot when the performer turns towards you.
    const performer = mainSubject(people);
    const yaw = performer.face ? performer.face.yaw : performer.pose?.head?.yawHint;
    const facing = (performer.face || performer.pose?.noseVisible) && Number.isFinite(yaw) && Math.abs(yaw) < 35;
    if (!facing) add({ id: 'performerAway', priority: 40, weight: 12, who: 'subject', text: 'Wait for the performer to turn towards you' });
  }
  if (!profile.people) return finish(issues, light, scene, null);

  if (!people.length) {
    add({ id: 'find', priority: 100, weight: 60, who: 'camera', blocking: true,
      text: you ? 'Bring your face into view' : profile.group ? 'Point the camera at the group' : 'Point the camera at your subject' });
    return finish(issues, light, scene, null);
  }
  const subject = mainSubject(people);
  const head = subject.head;
  const subjects = profile.group ? people : [subject];

  // Group: everyone in frame, close together, staggered.
  if (profile.group) {
    if (people.length === 1) add({ id: 'groupOne', priority: 30, weight: 5, text: you ? 'Waiting for everyone to squeeze in' : 'Only one person found: bring the group into frame' });
    const hidden = people.filter((person) => person.pose && !person.face && !person.pose.noseVisible);
    if (hidden.length) add({ id: 'hiddenFace', priority: 75, weight: 20, who: 'subject', text: 'Someone’s face is hidden: make sure everyone can see the camera' });
    if (people.length >= 2) {
      const sorted = [...people].sort((a, b) => a.box.x - b.box.x);
      const widths = sorted.map((person) => person.box.w || 0.1);
      const gaps = sorted.slice(1).map((person, index) => person.box.x - (sorted[index].box.x + sorted[index].box.w));
      if (gaps.some((gap, index) => gap > Math.max(widths[index], widths[index + 1]) * 0.8)) {
        add({ id: 'closer', priority: 55, weight: 12, who: 'subject', text: you ? 'Squeeze in closer together' : 'Ask everyone to move closer together' });
      }
    }
    const heads = people.filter((person) => person.head).map((person) => person.head);
    if (heads.length === 2 && !issues.some((issue) => issue.id === 'closer')) {
      // Couples: heads close together reads as connection; a big gap reads as two separate people.
      const [a, b] = heads, size = (a.size + b.size) / 2;
      if (Math.abs(a.x - b.x) * aspect > size * 2.2 && Math.abs(a.eyeY - b.eyeY) < size) {
        add({ id: 'couple', priority: 38, weight: 5, who: 'subject', text: you ? 'Lean your heads a little closer together' : 'Ask them to lean their heads a little closer' });
      }
    }
    if (heads.length >= 2 && !you) {
      const sizes = heads.map((h) => h.size);
      // Very different head sizes mean very different distances: not everyone will be sharp.
      if (Math.max(...sizes) > Math.min(...sizes) * 1.9) add({ id: 'depth', priority: 40, weight: 6, who: 'subject', text: 'Bring everyone to about the same distance from the camera' });
    }
    if (people.length >= 3 && !you) {
      // The tallest at one end makes the group lopsided: middle or back looks balanced.
      const order = [...people].filter((person) => person.head).sort((a, b) => (mirrored ? b.center.x - a.center.x : a.center.x - b.center.x));
      const tops = order.map((person) => person.head.top);
      const tallest = tops.indexOf(Math.min(...tops));
      const sorted = [...tops].sort((a, b) => a - b), median = sorted[sorted.length >> 1];
      const size = order[tallest]?.head.size || 0.05;
      if ((tallest === 0 || tallest === order.length - 1) && median - tops[tallest] > size * 0.6) {
        add({ id: 'tallestEdge', priority: 22, weight: 3, who: 'subject', soft: true, text: `Move the tallest person (${positionName(tallest, order.length)}) to the middle or the back` });
      }
    }
    if (heads.length >= 3 && !you) {
      const sizes = heads.map((h) => h.size), ys = heads.map((h) => h.eyeY);
      const spread = Math.max(...ys) - Math.min(...ys), size = sizes.reduce((a, b) => a + b, 0) / sizes.length;
      if (spread < size * 0.25) add({ id: 'stagger', priority: 20, weight: 4, who: 'subject', text: 'Stagger heights: some people slightly forward or lower' });
    }
  }

  // Edges and size. Uses the whole group for group shots.
  const union = subjects.reduce((box, person) => {
    const top = person.head ? Math.min(person.box.y, person.head.top) : person.box.y;
    return { x0: Math.min(box.x0, person.box.x), x1: Math.max(box.x1, person.box.x + person.box.w), y0: Math.min(box.y0, top), y1: Math.max(box.y1, person.box.y + person.box.h) };
  }, { x0: Infinity, x1: -Infinity, y0: Infinity, y1: -Infinity });
  // Tight portraits may trim the top of the hair on purpose: only a cut that reaches the forehead counts (calibrated on professional headshots).
  const headCut = head && head.top < -0.01 && (profile.extents.includes('closeup') ? head.eyeY < 0.2 || head.top < -head.size * 0.5 : true);
  const sideCut = subjects.some((person) => person.head && (person.head.x < 0.04 || person.head.x > 0.96));
  const tooBig = head && head.size > profile.maxHead;
  const wideAvailable = zoom && Number.isFinite(zoom.min) && zoom.min < 0.9 && zoom.value > zoom.min + 0.2;
  if ((headCut || sideCut) && profile.group && wideAvailable) {
    add({ id: 'wide', priority: 91, weight: 25, blocking: true, text: `Someone is cut off: switch to ${zoom.min.toFixed(1).replace(/^0/, '')}× to fit everyone in` });
  } else if (headCut || tooBig || sideCut) {
    add({ id: 'back', priority: 90, weight: 25, blocking: headCut || sideCut,
      text: headCut ? (you ? 'Hold the phone further away: your head is cut off' : 'Step back: the head is cut off') :
        sideCut ? (profile.group ? (you ? 'Someone is cut off: hold the phone further away' : 'Someone is cut off at the edge: step back') : (you ? 'Move into the middle' : 'Step back or re-centre: the face is at the edge')) :
          you ? 'Hold the phone a little further away' : 'Step back a little, or zoom out' });
  } else if (head && head.size < profile.minHead && !(profile.group && people.length > 3)) {
    add({ id: 'closer-camera', priority: 60, weight: 12, text: you ? 'Bring the phone a little closer' : profile.feet ? 'Move a little closer: keep head to toe in frame' : 'Move closer, or zoom in a little' });
  }

  if (subject.landmarks) {
    const pose = subject.pose;
    if (profile.feet && !pose.feetVisible) {
      add({ id: 'feet', priority: 88, weight: 25, text: 'Include the feet: step back or tilt down slightly', arrow: 'down' });
    }
    const cut = pose.cuts.find(({ edge, joint }) => edge === 'bottom' && ['knee', 'ankle'].includes(joint)) ||
      pose.cuts.find(({ joint }) => ['elbow', 'wrist'].includes(joint));
    if (cut && !(profile.feet && cut.joint === 'ankle')) {
      const advice = cut.joint === 'knee' ? 'crop mid-thigh or include the feet' : cut.joint === 'ankle' ? 'show the feet with some space below' : 'include the whole hand or crop above the elbow';
      add({ id: 'jointCut', priority: 40, weight: 6, text: `Frame edge cuts at the ${cut.joint}: ${advice}` });
    }
  }

  // Vertical placement: eyes on the upper third line, sensible headroom.
  if (profile.feet && head && subject.landmarks && subject.pose.feetVisible && !headCut) {
    // Full length: fill most of the frame height, balanced top and bottom.
    const feetY = Math.max(...[27, 28, 29, 30].map((index) => subject.landmarks[index].y));
    const top = head.top, bottom = 1 - feetY;
    if (feetY - top < 0.68) add({ id: 'fill', priority: 47, weight: 10, text: you ? 'Come a little closer' : 'Move closer: let head to toe fill the frame' });
    else if (top > bottom + 0.12) add({ id: 'bodyLow', priority: 46, weight: 8, arrow: 'down', text: 'Tilt down slightly: less space above the head' });
    else if (bottom > top + 0.12) add({ id: 'bodyHigh', priority: 46, weight: 8, arrow: 'up', text: 'Tilt up slightly: less space below the feet' });
  } else if (head && !headCut && !profile.group && !profile.feet) {
    const [low, high] = profile.eyeLine;
    if (head.eyeY > high + 0.04 && head.top > profile.headroom[1]) {
      add({ id: 'eyesHigh', priority: 50, weight: 12, arrow: 'down', text: you ? 'Tilt the phone down a little: too much space above your head' : 'Tilt down a little: eyes on the upper third line' });
    } else if (head.eyeY < low - 0.03 && head.top < profile.headroom[0]) {
      add({ id: 'eyesLow', priority: 50, weight: 10, arrow: 'up', text: you ? 'Tilt the phone up a little to give your head some space' : 'Tilt up a little: leave some space above the head' });
    }
  } else if (profile.group && union.y0 < 0.01 && !headCut) {
    add({ id: 'groupHeadroom', priority: 50, weight: 8, arrow: 'up', text: 'Tilt up a little: leave space above the heads' });
  }
  // Orientation: wide groups suit a landscape frame; full-length people suit a portrait one.
  if (profile.group && people.length >= 3 && aspect < 0.9 && (union.x1 - union.x0) > 0.85) {
    add({ id: 'goLandscape', priority: 58, weight: 8, arrow: 'cw', text: you ? 'Turn the phone sideways to fit everyone in' : 'Turn the phone sideways (landscape) to fit the group' });
  }
  if (profile.feet && aspect > 1.1) {
    add({ id: 'goPortrait', priority: 58, weight: 8, arrow: 'ccw', text: 'Turn the phone upright (portrait) for a full-length shot' });
  }
  // Front cameras are wide: faces near the side edges get stretched.
  if (frontCamera && profile.group && people.length > 1 && !sideCut && people.some((person) => person.head && (person.head.x < 0.13 || person.head.x > 0.87))) {
    add({ id: 'edgeStretch', priority: 52, weight: 6, who: 'subject', text: 'Faces at the edges get stretched: squeeze in towards the middle' });
  }
  // Groups: keep the whole group centred (the movement arrows show which way).
  if (profile.group && people.length > 1 && !headCut && !sideCut) {
    const offset = (union.x0 + union.x1) / 2 - 0.5;
    if (Math.abs(offset) > 0.12) {
      const toward = offset < 0 ? 'right' : 'left'; // Where the picture should move.
      add({ id: 'groupCentre', priority: 47, weight: 8, arrow: you ? (screen(toward) === 'left' ? 'right' : 'left') : screen(toward), text: you ? `Move the phone ${screen(toward) === 'left' ? 'right' : 'left'} to centre everyone` : `Pan ${toward === 'right' ? 'left' : 'right'} to centre the group` });
    }
  }

  // Horizontal: keep the subject away from the edges, with space in the direction they face.
  if (!profile.group && head && !sideCut) {
    const yaw = subject.face?.yaw ?? subject.pose?.head?.yawHint ?? 0;
    const x = head.x;
    if (x < 0.2 || x > 0.8) {
      const toward = x < 0.5 ? 'right' : 'left';
      // Selfies: say it in phone terms (the picture moves the opposite way to the phone), matching the arrows.
      const phoneWay = screen(toward) === 'left' ? 'right' : 'left';
      add({ id: 'centre', priority: 48, weight: 10, arrow: frontCamera ? phoneWay : screen(toward), text: selfDirected && !frontCamera ? `Step to your ${toward === 'right' ? 'left' : 'right'} a little` : frontCamera ? `Move the phone ${phoneWay} a little` : you ? `Move ${screen(toward) === 'left' ? 'left' : 'right'} a little on screen` : `Pan ${toward === 'right' ? 'left' : 'right'} a little to bring them in from the edge` });
    } else if (Math.abs(yaw) > 22 && ((yaw > 0 && x > 0.6) || (yaw < 0 && x < 0.4))) {
      const toward = yaw > 0 ? 'left' : 'right';
      add({ id: 'leadRoom', priority: 30, weight: 6, arrow: screen(toward), text: 'Leave space on the side they are looking towards' });
    }
  }

  // Posing and expression.
  // People in screen order (left to right as the user sees them) so group directions can name them.
  // Reverse for a mirrored preview, and when a group hears directions on a tripod (their left is the camera's right).
  const reverse = mirrored || (selfDirected && !frontCamera);
  const onScreen = [...people].sort((a, b) => (reverse ? b.center.x - a.center.x : a.center.x - b.center.x));
  for (const person of subjects) {
    const face = person.face;
    const named = profile.group && people.length > 1 ? `The person ${positionName(onScreen.indexOf(person), onScreen.length)}` : '';
    if (face) {
      if (face.hasBlendshapes && face.blink > 0.55 && face.blinkMax > 0.6) {
        add({ id: 'blink', priority: 70, weight: 18, who: 'subject', blocking: true, text: named ? `${named} blinked: wait a moment` : you ? 'Eyes open' : 'Eyes closed: wait a moment' });
      }
      if (Math.abs(face.roll) > 14 && !profile.group) {
        add({ id: 'roll', priority: 35, weight: 6, who: 'subject', text: you ? 'Straighten your head a little' : 'Ask them to straighten their head a little' });
      }
      // Thresholds calibrated on professional portraits: MediaPipe reads a natural, slightly lowered chin as about -5° to -20°.
      if (face.pitch > 18) add({ id: 'chinUp', priority: 42, weight: 8, who: 'subject', text: you ? 'Lower your chin a touch' : named ? `${named}: chin down a touch` : 'Chin down a touch' });
      else if (face.pitch < -24) add({ id: 'chinDown', priority: 42, weight: 8, who: 'subject', text: you ? 'Lift your chin a little' : named ? `${named}: lift the chin a little` : 'Lift the chin a little' });
      if (Math.abs(face.yaw) > 35 && profile.group && people.length > 1) add({ id: 'lookAway', priority: 62, weight: 10, who: 'subject', text: you ? 'Everyone look at the lens' : `${named} is looking away: everyone look at the camera` });
      if (Math.abs(face.yaw) > 40 && !profile.group) add({ id: 'faceAway', priority: 38, weight: 8, who: 'subject', text: you ? 'Turn your face towards the camera' : 'Ask them to turn their face towards the camera' });
      if (face.hasBlendshapes && face.mouthOpen > 0.45 && face.smile < 0.3 && !profile.group) {
        add({ id: 'talking', priority: 25, weight: 4, who: 'subject', soft: true, text: you ? 'Close your mouth gently between words' : 'Wait for a pause: they are mid-word' });
      }
      if (profile.gaze && face.hasBlendshapes && face.lookDown > 0.45) {
        add({ id: 'lens', priority: 46, weight: 8, who: 'subject', text: 'Look at the lens, not the screen' });
      }
    }
  }

  // Body posing advice assumes someone facing the camera: skip it for a back view (calibrated on real photos).
  if (profile.pose && subject.landmarks && !subject.pose.facingAway) {
    const pose = subject.pose;
    if (profile.turn && pose.shouldersVisible && Number.isFinite(pose.shoulderTurn) && pose.shoulderTurn < 12 && ['waist', 'threeQuarter', 'full'].includes(subject.extent)) {
      add({ id: 'square', priority: 32, weight: 7, who: 'subject', text: 'Turn the body slightly to one side, face to the camera' });
    }
    if (pose.arms && pose.arms.some((arm) => arm.pressed) && ['waist', 'threeQuarter', 'full'].includes(subject.extent)) {
      add({ id: 'arms', priority: 31, weight: 6, who: 'subject', text: 'Give the arms some space: a hand on the hip or in a pocket' });
    }
    // Side-on, perspective makes level shoulders look tilted, so only judge them when roughly facing the camera.
    if (Number.isFinite(pose.shoulderTilt) && Math.abs(pose.shoulderTilt) > 12 && !(pose.shoulderTurn > 45)) {
      add({ id: 'shoulders', priority: 28, weight: 5, who: 'subject', text: 'Relax and level the shoulders' });
    }
    if (profile.feet && Number.isFinite(pose.stance) && pose.stance < 0.8 && Math.abs(pose.hipTilt || 0) < 3 &&
        Math.max(pose.kneeBend.left ?? 0, pose.kneeBend.right ?? 0) < 8) {
      add({ id: 'weight', priority: 26, weight: 5, who: 'subject', text: 'Shift the weight onto the back leg; bend the front knee slightly' });
    }
  }
  if (profile.tallCamera && device.known && device.pitch < -12) {
    add({ id: 'pitchDown', priority: 44, weight: 7, text: 'Hold the phone upright at waist height: tilting down shortens legs' });
  }
  // Camera height for faces: looking up from below is rarely flattering; looking far down shrinks people.
  const close = ['closeup', 'headShoulders', 'waist'].includes(subject.extent);
  if (device.known && close && !profile.feet) {
    if (device.pitch > 12) {
      add({ id: 'lowAngle', priority: 44, weight: 7, arrow: 'up', text: you ? 'Raise the phone to eye level or a little above' : 'Raise the camera to their eye level: shooting from below is rarely flattering' });
    } else if (device.pitch < -25 && !you) {
      add({ id: 'highAngle', priority: 36, weight: 5, arrow: 'down', text: 'Lower the camera towards their eye level' });
    }
  }
  // Wide-angle distortion: very close faces at 1× look stretched; step back and zoom in.
  if (!you && head && head.size > 0.3 && zoom && zoom.max >= 2 && zoom.value < 1.5 && ['portrait'].includes(scene)) {
    add({ id: 'zoomIn', priority: 37, weight: 6, text: 'Step back and zoom to 2× for a more flattering face' });
  }
  // Background: a line growing out of the head, and clutter that competes with the subject (one person only).
  if (background && head && !profile.group) {
    if (background.merger) {
      add({ id: 'merger', priority: 36, weight: 6, text: you ? 'Something lines up behind your head: shift a little to one side' : 'A pole or line is right behind their head: step a little to one side' });
    }
    if (background.clutter > 0.33 && !blur) add({ id: 'busyBackground', priority: 22, weight: 4, soft: true, text: 'Busy background: try a plainer spot, or turn on Blur' });
  }
  // A slight three-quarter turn of the face is usually more flattering than dead-on (only once nothing else needs fixing).
  if ((scene === 'portrait' || scene === 'selfie') && subject.face && Math.abs(subject.face.yaw) < 6 && !issues.some((issue) => issue.who === 'subject')) {
    add({ id: 'threeQuarter', priority: 9, weight: 1, who: 'subject', soft: true, text: you ? 'Try turning your face a touch to one side' : 'Try a slight turn of the face to one side' });
  }
  if (profile.smile && subject.face?.hasBlendshapes && subject.face.smile < 0.15 && !issues.some((issue) => issue.who === 'subject')) {
    add({ id: 'smile', priority: 10, weight: 2, who: 'subject', soft: true, text: you ? 'Relax your face: think of something fun' : 'Relax: a soft, natural smile' });
  }
  return finish(issues, light, scene, subject, { you, frontCamera });
}

/** Framing for pets and dishes from object detection boxes ({ kind: 'pet' | 'food', box } in frame space). */
export function objectIssues(scene, objects, add, device = {}) {
  const kind = scene === 'pet' ? 'pet' : 'food';
  const found = objects.filter((object) => object.kind === kind);
  if (!found.length) {
    add({ id: `find-${kind}`, priority: 80, weight: 20, text: kind === 'pet' ? 'Find your pet in the frame' : 'Point the camera at the food or drink' });
    return;
  }
  const area = ({ box }) => Math.max(0, Math.min(1, box.x + box.w) - Math.max(0, box.x)) * Math.max(0, Math.min(1, box.y + box.h) - Math.max(0, box.y));
  const main = found.reduce((best, object) => (area(object) > area(best) ? object : best));
  const { box } = main;
  const edges = { left: box.x < 0.01, right: box.x + box.w > 0.99, top: box.y < 0.01, bottom: box.y + box.h > 0.99 };
  const cut = Object.values(edges).some(Boolean);
  const size = area(main);
  if (kind === 'pet') {
    // Pets often sit on the bottom edge (the floor); only the top and sides count as cut off.
    if ((edges.left || edges.right || edges.top) && size < 0.75) add({ id: 'petCut', priority: 70, weight: 14, text: edges.top ? 'Leave room above the ears: step back or tilt up' : 'Your pet is cut off at the edge: step back a little' });
    else if (size < 0.05) add({ id: 'petSmall', priority: 55, weight: 10, text: 'Get closer to your pet, or zoom in' });
  } else {
    // Angle for the dish: flat food from overhead, tall food and drinks from the side or 45°.
    const FLAT = ['pizza', 'bowl', 'donut', 'broccoli'], TALL = ['cup', 'wine glass', 'bottle', 'cake', 'sandwich', 'hot dog'];
    if (device?.flat && device.pitch < -60 && TALL.includes(main.label)) {
      add({ id: 'foodTallOverhead', priority: 35, weight: 5, text: `A ${main.label} shows its shape from the side: lower the phone to about 45°` });
    } else if (device?.known && device.pitch > -40 && FLAT.includes(main.label)) {
      add({ id: 'foodFlatSide', priority: 35, weight: 5, text: `A ${main.label} looks best from straight above: raise the phone overhead` });
    }
    if (size < 0.08) add({ id: 'foodSmall', priority: 55, weight: 10, text: 'Move closer: let the dish fill more of the frame' });
    else if (cut && size < 0.45) add({ id: 'foodCut', priority: 40, weight: 6, text: 'Show the whole dish, or go in close on purpose' });
    const centre = box.x + box.w / 2;
    if (!cut && size < 0.5 && Math.abs(centre - 0.5) > 0.3) add({ id: 'foodEdge', priority: 30, weight: 5, text: 'Bring the dish in from the edge, onto a third line' });
  }
}

function finish(issues, light, scene, subject, { you = false, frontCamera = false } = {}) {
  const add = (issue) => issues.push({ weight: 10, priority: 50, who: 'light', ...issue });
  const frame = light.frame, face = light.face;
  if (face && subject?.head) {
    if (face.face < 55 && face.background > face.face + 45) {
      add({ id: 'backlit', priority: 65, weight: 15, text: you ? 'Backlit: turn round so the bright light is in front of you, behind the phone' : 'Backlit: swap places so the bright light is behind you, the photographer' });
    }
    else if (face.face < 50) add({ id: 'faceDark', priority: 60, weight: 12, text: 'The face is in shadow: find more light on the face' });
    else if (face.clipped > 0.12) add({ id: 'faceBright', priority: 58, weight: 10, text: 'The face is too bright: move into softer light or shade' });
    else if (Math.abs(face.balance) > 0.45) {
      // The brighter side of the face is where the light is. As the camera sees it, frame right is the
      // subject's own left (front or rear camera alike, before any mirroring).
      const towards = face.balance > 0 ? 'right' : 'left';
      const theirs = towards === 'right' ? 'left' : 'right';
      add({ id: 'sideLight', priority: 34, weight: 6, towards, text: you ? `Harsh side light: turn your face a little to your ${theirs}, towards the light` : `Harsh side light: ask them to turn a little to their ${theirs}, towards the light` });
    }
  } else if (frame && scene !== 'concert') {
    if (frame.mean < 55) add({ id: 'dark', priority: 60, weight: 12, text: 'Too dark: move towards the light and hold steady' });
    else if (frame.bright > 0.18) add({ id: 'bright', priority: 55, weight: 10, text: 'Bright areas are blowing out: change your angle' });
  } else if (frame && scene === 'concert' && frame.bright > 0.08) {
    add({ id: 'stageBright', priority: 55, weight: 8, text: 'Stage highlights are clipping: lower the exposure' });
  }
  issues.sort((a, b) => b.priority - a.priority);
  const score = Math.max(0, Math.round(100 - issues.reduce((sum, issue) => sum + issue.weight, 0)));
  return { issues, score, ready: !issues.some((issue) => issue.blocking) && !issues.some((issue) => issue.weight >= 12), subject };
}

/**
 * Smooths directions over time so the on-screen cue does not flicker.
 * An issue must be seen in most recent frames before it is shown, and a shown cue stays for a minimum time.
 */
export function createDirector({ showAfter = 0.55, hideBelow = 0.25, minShowMs = 1400, timeConstant = 230 } = {}) {
  const presence = new Map();
  let current = null, shownAt = 0, score = 0, lastNow = null;
  const resolved = [];
  return {
    update(assessment, now) {
      // Smoothing depends on elapsed time, not frame count, so fast and slow devices behave alike.
      const dt = lastNow === null ? 100 : Math.min(1000, Math.max(1, now - lastNow));
      lastNow = now;
      const rate = 1 - Math.exp(-dt / timeConstant);
      const seen = new Map(assessment.issues.map((issue) => [issue.id, issue]));
      for (const id of new Set([...presence.keys(), ...seen.keys()])) {
        const value = (presence.get(id)?.value || 0) * (1 - rate) + (seen.has(id) ? rate : 0);
        if (value < 0.02 && !seen.has(id)) presence.delete(id);
        else presence.set(id, { value, issue: seen.get(id) || presence.get(id).issue });
      }
      score = score ? score * (1 - rate) + assessment.score * rate : assessment.score;
      const candidates = [...presence.values()].filter(({ value }) => value >= showAfter).map(({ issue }) => issue).sort((a, b) => b.priority - a.priority);
      const currentState = current && presence.get(current.id);
      const keep = currentState && (currentState.value >= hideBelow) && (now - shownAt < minShowMs || currentState.value >= showAfter);
      let fixed = null;
      if (current && (!currentState || currentState.value < hideBelow)) { fixed = current; resolved.push({ id: current.id, at: now }); }
      const top = candidates[0];
      if (!keep || (top && top.priority >= (current?.priority ?? 0) + 25 && now - shownAt > 500)) {
        const next = top || null;
        if (next?.id !== current?.id) { current = next; shownAt = now; }
      } else if (currentState) current = currentState.issue;
      return {
        current,
        fixed,
        others: candidates.filter((issue) => issue.id !== current?.id),
        score: Math.round(score),
        ready: assessment.ready,
      };
    },
    reset() { presence.clear(); current = null; score = 0; lastNow = null; },
  };
}

/**
 * The other person's most useful direction, to show under the main cue: when the main cue is for the
 * photographer (camera or light), the subject's top direction, and the other way round. Small refinements
 * (weight < 5) are left out. `shown` ({ id, at }) is kept for 1.5 s while it still applies, so the line is steady.
 */
// Pairs that fix the same thing from both ends: shown together, both people over-correct.
// (A camera below the face makes the chin read as raised; turning to the light and turning to the camera disagree.)
const CONFLICTS = [
  ['lowAngle', 'chinUp'], ['lowAngle', 'chinDown'], ['highAngle', 'chinUp'], ['highAngle', 'chinDown'], ['pitchDown', 'chinDown'],
  ['sideLight', 'faceAway'], ['sideLight', 'threeQuarter'], ['backlit', 'faceAway'], ['backlit', 'threeQuarter'], ['level', 'roll'],
];
const conflicts = (a, b) => CONFLICTS.some(([x, y]) => (x === a && y === b) || (x === b && y === a));

export function secondDirection(view, shown = { id: null, at: 0 }, now = 0) {
  if (!view?.current) return null;
  const wantSubject = view.current.who !== 'subject';
  const fits = (issue) => issue && (issue.who === 'subject') === wantSubject && issue.weight >= 5 && !conflicts(issue.id, view.current.id);
  const held = shown.id && view.others.find((issue) => issue.id === shown.id);
  if (fits(held) && now - shown.at < 1500) return held;
  return view.others.find(fits) || null;
}

export function arrowSymbol(direction) {
  return ({ ...ARROWS, cw: '↻', ccw: '↺' })[direction] || '';
}

/** Where someone stands as seen on screen: "on the left", "in the middle", "2nd from the left". */
export function positionName(index, count) {
  if (count === 2) return index === 0 ? 'on the left' : 'on the right';
  if (count === 3) return ['on the left', 'in the middle', 'on the right'][index];
  return `${['1st', '2nd', '3rd'][index] || `${index + 1}th`} from the left`;
}

/** One-line reasons, shown in the tips sheet so the directions teach as well as direct. */
export const WHY = {
  arms: 'A gap between arm and waist shows the shape of the body; arms pressed flat make it look wider.',
  back: 'Cropping the top of the head or a face at the edge looks accidental.',
  backlit: 'Bright light behind the subject leaves the face in shadow; light should fall on the face.',
  blink: 'A blink ruins an otherwise good shot. Wait a beat and shoot again.',
  bodyHigh: 'Balanced space above and below a full-length figure looks deliberate.',
  bodyLow: 'Balanced space above and below a full-length figure looks deliberate.',
  bright: 'Blown-out highlights lose all detail and cannot be recovered.',
  centre: 'Faces jammed against the edge feel cramped; give them room.',
  chinDown: 'A dropped chin hides the eyes and adds a double chin; lifting it a little opens the face.',
  chinUp: 'A raised chin shows the nostrils and looks aloof; slightly down and forward defines the jaw.',
  closer: 'Gaps between people break up a group; closer looks warmer and fits the frame better.',
  'closer-camera': 'Filling more of the frame with the subject removes distractions and shows expression.',
  dark: 'Little light means blur and noise. More light beats any setting.',
  depth: 'Phones focus at one distance; people much nearer or further away will be soft.',
  eyesHigh: 'Eyes near the upper third line is the classic, comfortable placement for portraits.',
  eyesLow: 'A little space above the head stops the frame feeling cramped.',
  faceAway: 'A face turned far from the camera hides expression; a slight turn is flattering, a big one is not.',
  faceBright: 'Harsh light on the face blows out skin tones; soft light is kinder.',
  faceDark: 'The eyes and face are the subject: they need the most light.',
  feet: 'Cutting off the feet in a full-length shot looks like a mistake.',
  fill: 'Full-length shots look best when the person fills most of the frame height.',
  find: 'The director needs to see your subject to help.',
  'find-pet': 'The director needs to see your pet to help.',
  'find-food': 'The director needs to see the dish to help.',
  foodAngle: 'Flat dishes look best from overhead; tall ones (burgers, drinks) from the side.',
  foodCut: 'A half-cropped plate looks accidental unless you go in close on purpose.',
  foodEdge: 'Dishes look composed on a third line, not drifting off the edge.',
  foodSmall: 'Food needs detail and texture; get close enough to see it.',
  groupHeadroom: 'Heads touching the top edge feel cramped.',
  groupOne: 'Group mode looks for several people.',
  hiddenFace: 'Everyone in a group shot should be able to see the lens.',
  highAngle: 'Shooting down from above makes people look small.',
  horizonMiddle: 'A horizon through the middle splits the picture in two; on a third it gives sky or land the emphasis.',
  horizonTilt: 'A sloping horizon is the most noticeable mistake in a landscape.',
  jointCut: 'Frame edges through knees, ankles, elbows or wrists look like amputations; crop between joints.',
  leadRoom: 'Leave space in the direction someone looks, so the picture has somewhere to go.',
  lens: 'In selfies, looking at the screen reads as looking down; look at the lens.',
  level: 'A tilted horizon or building lines make a photo feel off balance.',
  lookAway: 'One person looking away is the classic group photo flaw.',
  lowAngle: 'From below, the camera sees under the chin and up the nose. Eye level or a little above is more flattering.',
  petCut: 'Ears and paws cut by the frame edge look accidental.',
  petLevel: 'At their eye level, pets look like characters rather than something seen from above.',
  petSmall: 'Get close enough to see the eyes and fur.',
  pitchDown: 'Tilting the phone down shrinks legs; keep it upright at waist height for full-length shots.',
  roll: 'A slight head tilt can be charming; a big one looks unintentional.',
  shoulders: 'Uneven, raised shoulders look tense.',
  sideLight: 'Hard light from one side leaves half the face in deep shadow.',
  smile: 'A relaxed, genuine expression matters more than anything else.',
  square: 'Square-on shoulders look wide and static; a slight turn slims and adds shape.',
  stageBright: 'Stage spotlights blow out easily; expose for the brightest part.',
  stagger: 'Heads in a straight line look like a police line-up; varied heights are livelier.',
  steady: 'Movement while shooting causes blur, especially indoors.',
  talking: 'Mid-word mouths rarely look good; wait for a pause.',
  weight: 'Weight on the back leg with a soft front knee is relaxed and flattering.',
  wide: 'The ultra-wide lens fits more people in without stepping back.',
  groupCentre: 'A centred group feels balanced; off to one side, the empty space looks like a mistake.',
  phoneShadow: 'Shooting straight down puts the phone and your head between the light and the subject; their shadow is the classic flat-lay mistake.',
  overheadTip: 'With the light to one side, the phone’s shadow falls away from the subject instead of across it.',
  threeQuarter: 'A face turned slightly (a three-quarter view) shows its shape; dead-on can look flat and wide.',
  edgeStretch: 'Wide-angle front cameras stretch whatever sits near the edges; faces look wider there.',
  performerAway: 'Faces and expressions make concert photos; wait for the moment the performer turns your way.',
  foodTallOverhead: 'From above, a drink or a tall dish becomes a circle; from the side you see its layers and shape.',
  foodFlatSide: 'Flat dishes like pizza show their toppings best from straight above.',
  tallestEdge: 'A group slopes when the tallest stands at one end; in the middle or at the back the shape is balanced.',
  goLandscape: 'A wide group fits a wide frame; in a tall one everyone ends up small.',
  goPortrait: 'A standing person is tall: an upright frame lets them fill it.',
  couple: 'With two people, heads close together reads as connection; a gap reads as two strangers.',
  zoomIn: 'Close-up at 1× stretches faces (big nose, small ears); stepping back and zooming flattens features naturally.',
  merger: 'A pole, tree or door frame lined up behind someone looks like it grows out of their head; a small step sideways moves it.',
  busyBackground: 'Detail behind the subject competes for attention; a plain backdrop or a blurred one makes them stand out.',
  pose: 'Matching the outline gets the limbs into a pose that is known to work.',
};
