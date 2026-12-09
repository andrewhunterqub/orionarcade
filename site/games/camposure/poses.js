// Pose ideas with live matching. Each pose is a set of limb directions as the camera sees a
// subject facing it (angles in degrees, image coordinates: 0 = towards frame right, 90 = down).
// "left"/"right" are the subject's own sides; their left side appears on frame right.
// The live pose is compared limb by limb (2D directions), as is or mirrored.
import { P } from './analysis.js';

const DOWN = 90, UP = -90;
const relaxed = { leftUpper: 80, leftFore: 88, rightUpper: 100, rightFore: 92 };
const standing = { leftThigh: 88, leftShin: 90, rightThigh: 92, rightShin: 90 };

export const POSES = [
  {
    id: 'hip', fixes: ['arms'], flattering: 0.95, name: 'Hand on hip', scenes: ['portrait', 'outfit'], mirror: true,
    steps: ['Turn the body slightly to one side', 'Put one hand on the hip, elbow out', 'Let the other arm hang loose'],
    limbs: { ...relaxed, leftUpper: 55, leftFore: 150, ...standing },
    weights: { leftUpper: 1, leftFore: 1.4, rightUpper: 0.6, rightFore: 0.4 },
    hints: { leftArm: 'Put the hand on the hip, elbow pointing out', rightArm: 'Let the other arm relax down by the side' },
  },
  {
    id: 'pockets', fixes: ['arms'], flattering: 0.8, name: 'Hands in pockets', scenes: ['portrait', 'outfit'], mirror: false,
    steps: ['Slide both hands into the front pockets', 'Relax the shoulders down', 'Shift weight onto one leg'],
    limbs: { leftUpper: 72, leftFore: 115, rightUpper: 108, rightFore: 65, ...standing },
    weights: { leftUpper: 0.6, leftFore: 1, rightUpper: 0.6, rightFore: 1 },
    hints: { leftArm: 'Both hands into the pockets, elbows slightly out', rightArm: 'Both hands into the pockets, elbows slightly out' },
  },
  {
    id: 'crossed', fixes: ['arms'], flattering: 0.55, name: 'Arms crossed', scenes: ['portrait'], mirror: false,
    steps: ['Fold the arms loosely at chest height', 'Keep the shoulders relaxed', 'Chin slightly forward and down'],
    limbs: { leftUpper: 82, leftFore: 190, rightUpper: 98, rightFore: -10 },
    weights: { leftUpper: 0.5, leftFore: 1.2, rightUpper: 0.5, rightFore: 1.2 },
    hints: { leftArm: 'Fold the arms loosely across the chest', rightArm: 'Fold the arms loosely across the chest' },
  },
  {
    id: 'chin', fixes: ['arms'], flattering: 0.75, name: 'Hand to chin', scenes: ['portrait', 'selfie'], mirror: true,
    steps: ['Bring one hand up, resting lightly near the chin or jaw', 'Keep the touch light: no pressing on the face', 'Other arm relaxed or across the body'],
    limbs: { ...relaxed, leftUpper: 105, leftFore: -105 },
    weights: { leftUpper: 0.8, leftFore: 1.6, rightUpper: 0.3, rightFore: 0.3 },
    hints: { leftArm: 'Bring one hand up lightly to the chin', rightArm: 'Relax the other arm' },
  },
  {
    id: 'hair', fixes: ['arms'], raisesHand: true, flattering: 0.7, name: 'Hand in hair', scenes: ['portrait', 'outfit', 'selfie'], mirror: true,
    steps: ['Raise one hand and run it gently through the hair', 'Elbow up and out to the side', 'Look slightly away from the camera, then back'],
    limbs: { ...relaxed, leftUpper: -40, leftFore: -150, ...standing },
    weights: { leftUpper: 1.2, leftFore: 1.2, rightUpper: 0.3, rightFore: 0.3 },
    hints: { leftArm: 'Raise one hand to the hair, elbow up and out', rightArm: 'Relax the other arm' },
  },
  {
    id: 'step', fixes: ['weight', 'arms'], flattering: 0.95, name: 'Step forward', scenes: ['outfit'], mirror: true,
    steps: ['Weight on the back leg', 'Front foot forward, knee softly bent', 'Arms loose, or one hand on the hip'],
    limbs: { ...relaxed, leftThigh: 78, leftShin: 100, rightThigh: 95, rightShin: 92 },
    weights: { leftThigh: 1, leftShin: 1.4, rightThigh: 0.6, rightShin: 0.6, leftUpper: 0.2, rightUpper: 0.2 },
    hints: { leftLeg: 'Bend the front knee softly, foot forward', rightLeg: 'Keep the weight on the back leg' },
  },
  {
    id: 'cheer', raisesHand: true, flattering: 0.75, name: 'Arms up', scenes: ['group', 'groupSelfie', 'outfit', 'portrait'], mirror: false,
    steps: ['Everyone throws both arms up', 'Big smiles', 'Take a burst: someone always blinks'],
    limbs: { leftUpper: -45, leftFore: -75, rightUpper: -135, rightFore: -105 },
    weights: { leftUpper: 1, leftFore: 1, rightUpper: 1, rightFore: 1 },
    hints: { leftArm: 'Both arms up high!', rightArm: 'Both arms up high!' },
  },
  {
    id: 'wave', raisesHand: true, flattering: 0.5, name: 'Wave', scenes: ['portrait', 'group', 'selfie', 'groupSelfie'], mirror: true,
    steps: ['Raise one hand to shoulder height, palm to the camera', 'Big natural smile', 'Look into the lens'],
    limbs: { ...relaxed, leftUpper: 20, leftFore: UP },
    weights: { leftUpper: 0.8, leftFore: 1.4, rightUpper: 0.3, rightFore: 0.3 },
    hints: { leftArm: 'Raise one hand to shoulder height for a wave', rightArm: 'Relax the other arm' },
  },
  {
    id: 'hips', fixes: ['arms'], flattering: 0.8, name: 'Hands on hips', scenes: ['portrait', 'outfit'], mirror: false,
    steps: ['Both hands on the hips, elbows out', 'Feet hip-width apart, weight even', 'Chin forward and slightly down'],
    limbs: { leftUpper: 50, leftFore: 140, rightUpper: 130, rightFore: 40, ...standing },
    weights: { leftUpper: 1, leftFore: 1.2, rightUpper: 1, rightFore: 1.2 },
    hints: { leftArm: 'Both hands on the hips, elbows out', rightArm: 'Both hands on the hips, elbows out' },
  },
  {
    id: 'open', flattering: 0.7, name: 'Arms wide', scenes: ['outfit', 'portrait', 'group'], mirror: false,
    steps: ['Open both arms out wide at shoulder height', 'Chest up, look up and out', 'Great with a big view behind'],
    limbs: { leftUpper: -10, leftFore: -20, rightUpper: 190, rightFore: 200, ...standing },
    weights: { leftUpper: 1, leftFore: 1, rightUpper: 1, rightFore: 1 },
    hints: { leftArm: 'Open both arms out wide', rightArm: 'Open both arms out wide' },
  },
  {
    id: 'peace', raisesHand: true, flattering: 0.6, name: 'Peace sign', scenes: ['selfie', 'groupSelfie', 'portrait', 'group'], mirror: true,
    steps: ['Raise one hand beside the face', 'Peace sign, palm to the camera', 'Keep the hand clear of the face'],
    limbs: { ...relaxed, leftUpper: 75, leftFore: -80 },
    weights: { leftUpper: 0.6, leftFore: 1.6, rightUpper: 0.2, rightFore: 0.2 },
    hints: { leftArm: 'Raise one hand beside the face for a peace sign', rightArm: 'Relax the other arm' },
  },
  {
    id: 'jump', raisesHand: true, flattering: 0.65, name: 'Jump', scenes: ['group', 'outfit'], mirror: false,
    steps: ['Count down together: 3, 2, 1', 'Everyone jumps with knees bent and arms up', 'Use the self-timer or Best of burst'],
    limbs: { leftUpper: -50, leftFore: -70, rightUpper: -130, rightFore: -110, leftThigh: 60, leftShin: 120, rightThigh: 120, rightShin: 60 },
    weights: { leftUpper: 0.8, leftFore: 0.6, rightUpper: 0.8, rightFore: 0.6, leftThigh: 0.6, leftShin: 0.6, rightThigh: 0.6, rightShin: 0.6 },
    hints: { leftArm: 'Arms up as you jump!', rightArm: 'Arms up as you jump!', leftLeg: 'Bend the knees in the air', rightLeg: 'Bend the knees in the air' },
  },
];

const LIMBS = {
  leftUpper: [P.leftShoulder, P.leftElbow], leftFore: [P.leftElbow, P.leftWrist],
  rightUpper: [P.rightShoulder, P.rightElbow], rightFore: [P.rightElbow, P.rightWrist],
  leftThigh: [P.leftHip, P.leftKnee], leftShin: [P.leftKnee, P.leftAnkle],
  rightThigh: [P.rightHip, P.rightKnee], rightShin: [P.rightKnee, P.rightAnkle],
};
const GROUP = { leftUpper: 'leftArm', leftFore: 'leftArm', rightUpper: 'rightArm', rightFore: 'rightArm', leftThigh: 'leftLeg', leftShin: 'leftLeg', rightThigh: 'rightLeg', rightShin: 'rightLeg' };
const SWAP = { leftUpper: 'rightUpper', leftFore: 'rightFore', rightUpper: 'leftUpper', rightFore: 'leftFore', leftThigh: 'rightThigh', leftShin: 'rightShin', rightThigh: 'leftThigh', rightShin: 'leftShin' };

const angleDiff = (a, b) => Math.abs(((a - b + 540) % 360) - 180);
const rad = (degrees) => degrees * Math.PI / 180;

/** The same pose seen with the subject's sides swapped (e.g. the other hand on the hip). */
export function mirrorPose(pose) {
  const limbs = {}, weights = {}, hints = {};
  for (const [limb, angle] of Object.entries(pose.limbs)) limbs[SWAP[limb]] = 180 - angle;
  for (const [limb, weight] of Object.entries(pose.weights)) weights[SWAP[limb]] = weight;
  for (const [group, hint] of Object.entries(pose.hints || {})) hints[group.startsWith('left') ? group.replace('left', 'right') : group.replace('right', 'left')] = hint;
  return { ...pose, limbs, weights, hints, mirrored: true };
}

/** Live limb angles (degrees, image coordinates) from frame-space landmarks. */
export function limbAngles(landmarks, aspect) {
  const angles = {};
  for (const [limb, [a, b]] of Object.entries(LIMBS)) {
    const p = landmarks[a], q = landmarks[b];
    if (!p || !q || (p.visibility ?? 1) < 0.5 || (q.visibility ?? 1) < 0.5) continue;
    angles[limb] = Math.atan2(q.y - p.y, (q.x - p.x) * aspect) * 180 / Math.PI;
  }
  return angles;
}

function scoreAgainst(pose, angles) {
  let total = 0, weightSum = 0;
  const limbs = {};
  for (const [limb, target] of Object.entries(pose.limbs)) {
    const weight = pose.weights[limb] ?? 0.25;
    if (!(limb in angles)) continue;
    const diff = angleDiff(angles[limb], target);
    limbs[limb] = diff;
    total += weight * Math.max(0, Math.cos(rad(Math.min(diff, 90)))) ** 4;
    weightSum += weight;
  }
  // Limbs we cannot see count as half matched so a hidden arm does not dominate.
  const expected = Object.keys(pose.limbs).reduce((sum, limb) => sum + (pose.weights[limb] ?? 0.25), 0);
  const missing = expected - weightSum;
  return { score: expected ? Math.round(100 * (total + missing * 0.5) / expected) : 0, limbs, seen: weightSum / (expected || 1) };
}

/**
 * Compare a live pose with a pose idea. Returns { score 0–100, pose (as matched, possibly mirrored), worst: { group, diff, hint } }.
 */
export function matchPose(pose, landmarks, aspect) {
  const angles = limbAngles(landmarks, aspect);
  const options = [pose, ...(pose.mirror ? [mirrorPose(pose)] : [])].map((option) => ({ option, ...scoreAgainst(option, angles) }));
  const best = options.reduce((a, b) => (b.score > a.score ? b : a));
  let worst = null;
  for (const [limb, diff] of Object.entries(best.limbs)) {
    const weighted = diff * (best.option.weights[limb] ?? 0.25);
    if (diff > 30 && (!worst || weighted > worst.weighted)) worst = { limb, group: GROUP[limb], diff, weighted, hint: best.option.hints?.[GROUP[limb]] };
  }
  return { score: best.score, seen: best.seen, pose: best.option, worst, angles };
}

// Body proportions relative to torso length (shoulder midpoint to hip midpoint).
const BODY = { shoulder: 0.55, hip: 0.36, upper: 0.55, fore: 0.5, thigh: 0.78, shin: 0.72, head: 0.42 };

/** Points for drawing a pose idea, anchored at a shoulder midpoint with a torso length (frame units, y down). */
export function poseSkeleton(pose, anchor = { x: 0.5, y: 0.3 }, torso = 0.25, aspect = 0.75) {
  const at = (from, angle, length) => ({ x: from.x + Math.cos(rad(angle)) * length * torso / aspect, y: from.y + Math.sin(rad(angle)) * length * torso });
  const hipMid = { x: anchor.x, y: anchor.y + torso };
  const half = (fraction) => fraction * torso / 2 / aspect;
  const points = {
    head: { x: anchor.x, y: anchor.y - BODY.head * torso },
    leftShoulder: { x: anchor.x + half(BODY.shoulder), y: anchor.y }, rightShoulder: { x: anchor.x - half(BODY.shoulder), y: anchor.y },
    leftHip: { x: hipMid.x + half(BODY.hip), y: hipMid.y }, rightHip: { x: hipMid.x - half(BODY.hip), y: hipMid.y },
  };
  const limbs = { ...relaxed, ...standing, ...pose.limbs };
  points.leftElbow = at(points.leftShoulder, limbs.leftUpper, BODY.upper);
  points.leftWrist = at(points.leftElbow, limbs.leftFore, BODY.fore);
  points.rightElbow = at(points.rightShoulder, limbs.rightUpper, BODY.upper);
  points.rightWrist = at(points.rightElbow, limbs.rightFore, BODY.fore);
  points.leftKnee = at(points.leftHip, limbs.leftThigh, BODY.thigh);
  points.leftAnkle = at(points.leftKnee, limbs.leftShin, BODY.shin);
  points.rightKnee = at(points.rightHip, limbs.rightThigh, BODY.thigh);
  points.rightAnkle = at(points.rightKnee, limbs.rightShin, BODY.shin);
  return points;
}

export const SKELETON_BONES = [
  ['leftShoulder', 'rightShoulder'], ['leftShoulder', 'leftHip'], ['rightShoulder', 'rightHip'], ['leftHip', 'rightHip'],
  ['leftShoulder', 'leftElbow'], ['leftElbow', 'leftWrist'], ['rightShoulder', 'rightElbow'], ['rightElbow', 'rightWrist'],
  ['leftHip', 'leftKnee'], ['leftKnee', 'leftAnkle'], ['rightHip', 'rightKnee'], ['rightKnee', 'rightAnkle'],
];
export const BONE_LIMB = { 'leftShoulder-leftElbow': 'leftUpper', 'leftElbow-leftWrist': 'leftFore', 'rightShoulder-rightElbow': 'rightUpper', 'rightElbow-rightWrist': 'rightFore', 'leftHip-leftKnee': 'leftThigh', 'leftKnee-leftAnkle': 'leftShin', 'rightHip-rightKnee': 'rightThigh', 'rightKnee-rightAnkle': 'rightShin' };

/** Where to anchor the guide on a live subject: their shoulder midpoint and torso length. */
export function anchorFor(landmarks) {
  const ls = landmarks[P.leftShoulder], rs = landmarks[P.rightShoulder], lh = landmarks[P.leftHip], rh = landmarks[P.rightHip];
  if ([ls, rs].some((point) => !point || (point.visibility ?? 1) < 0.5)) return null;
  const anchor = { x: (ls.x + rs.x) / 2, y: (ls.y + rs.y) / 2 };
  const hipsSeen = [lh, rh].every((point) => point && (point.visibility ?? 1) >= 0.5);
  const torso = hipsSeen ? Math.abs((lh.y + rh.y) / 2 - anchor.y) : Math.abs(ls.x - rs.x) * 1.6;
  return { anchor, torso: Math.max(torso, 0.05) };
}

/** A small stand-alone SVG figure of the pose for the picker. */
export function poseIcon(pose) {
  const points = poseSkeleton(pose, { x: 0.5, y: 0.24 }, 0.26, 0.7);
  const line = SKELETON_BONES.map(([a, b]) => `M${(points[a].x * 100).toFixed(1)} ${(points[a].y * 100).toFixed(1)}L${(points[b].x * 100).toFixed(1)} ${(points[b].y * 100).toFixed(1)}`).join('');
  return `<svg viewBox="0 0 100 100" aria-hidden="true"><circle cx="${(points.head.x * 100).toFixed(1)}" cy="${(points.head.y * 100 + 3).toFixed(1)}" r="7"/><path d="${line}"/></svg>`;
}

export function posesFor(scene) {
  return POSES.filter((pose) => pose.scenes.includes(scene));
}

/**
 * The pose to suggest next: the most flattering idea for the scene, weighted towards what is easy to reach
 * from how the subject is standing now. `exclude` skips ideas already suggested this session.
 */
export function suggestPose(scene, landmarks, aspect, { exclude = [], issues = [] } = {}) {
  const candidates = posesFor(scene).filter((pose) => !exclude.includes(pose.id));
  if (!candidates.length) return null;
  let best = null, bestScore = -1;
  for (const pose of candidates) {
    const closeness = landmarks ? matchPose(pose, landmarks, aspect).score / 100 : 0.5;
    // Poses that fix what is wrong right now (arms pressed in, weight on both legs) get a boost.
    const fixesNow = (pose.fixes || []).some((id) => issues.includes(id)) ? 0.12 : 0;
    const score = (pose.flattering ?? 0.6) * 0.65 + closeness * 0.35 + fixesNow;
    if (score > bestScore) { best = pose; bestScore = score; }
  }
  return best;
}
