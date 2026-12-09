// Turns face-mesh and body-pose landmarks into measurements a photographer cares about.
// All coordinates are in "frame space": 0..1 across the area that will be captured,
// unmirrored (as the camera sees it). `aspect` is frame width / height.
// Landmark indices follow MediaPipe's Face Mesh (478 points) and BlazePose (33 points).

export const P = {
  nose: 0, leftEye: 2, rightEye: 5, leftEar: 7, rightEar: 8, mouthLeft: 9, mouthRight: 10,
  leftShoulder: 11, rightShoulder: 12, leftElbow: 13, rightElbow: 14, leftWrist: 15, rightWrist: 16,
  leftHip: 23, rightHip: 24, leftKnee: 25, rightKnee: 26, leftAnkle: 27, rightAnkle: 28,
  leftHeel: 29, rightHeel: 30, leftFoot: 31, rightFoot: 32,
};
export const F = { noseTip: 1, forehead: 10, chin: 152, rightEyeOuter: 33, leftEyeOuter: 263, rightCheek: 234, leftCheek: 454, upperLip: 13, lowerLip: 14 };
const deg = (radians) => radians * 180 / Math.PI;
const mean = (values) => values.reduce((sum, value) => sum + value, 0) / values.length;
const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

/** Map a landmark from video-normalised coordinates into the capture frame. */
export function toFrame(point, crop) {
  return { x: (point.x - crop.x) / crop.w, y: (point.y - crop.y) / crop.h, z: (point.z || 0) / crop.w, visibility: point.visibility ?? 1 };
}

/** The centred crop (in video-normalised units) that gives the requested aspect ratio. */
export function cropRect(videoWidth, videoHeight, ratio) {
  const videoRatio = videoWidth / videoHeight;
  if (!ratio || !Number.isFinite(ratio) || Math.abs(ratio - videoRatio) < 1e-3) return { x: 0, y: 0, w: 1, h: 1 };
  if (ratio < videoRatio) { const w = ratio / videoRatio; return { x: (1 - w) / 2, y: 0, w, h: 1 }; }
  const h = videoRatio / ratio;
  return { x: 0, y: (1 - h) / 2, w: 1, h };
}

const visible = (point, threshold = 0.5) => point && (point.visibility ?? 1) >= threshold;
const inFrame = (point, margin = 0) => point.x >= margin && point.x <= 1 - margin && point.y >= margin && point.y <= 1 - margin;

/** Head angles in degrees from the face mesh. yaw > 0: face turned towards frame right; pitch > 0: chin up; roll > 0: clockwise. */
export function headPose(landmarks, aspect) {
  const p = (index) => ({ x: landmarks[index].x * aspect, y: landmarks[index].y, z: landmarks[index].z * aspect });
  const rightEye = p(F.rightEyeOuter), leftEye = p(F.leftEyeOuter);
  const rightCheek = p(F.rightCheek), leftCheek = p(F.leftCheek);
  const forehead = p(F.forehead), chin = p(F.chin);
  return {
    roll: deg(Math.atan2(leftEye.y - rightEye.y, leftEye.x - rightEye.x)),
    yaw: deg(Math.atan2(leftCheek.z - rightCheek.z, leftCheek.x - rightCheek.x)),
    pitch: deg(Math.atan2(forehead.z - chin.z, chin.y - forehead.y)),
  };
}

function faceMetrics(face, aspect) {
  const { landmarks, blendshapes: b = {} } = face;
  let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
  for (const { x, y } of landmarks) { minX = Math.min(minX, x); maxX = Math.max(maxX, x); minY = Math.min(minY, y); maxY = Math.max(maxY, y); }
  const eyeY = (landmarks[F.rightEyeOuter].y + landmarks[F.leftEyeOuter].y) / 2;
  const height = maxY - minY;
  const shape = (name) => b[name] ?? 0;
  return {
    box: { x: minX, y: minY, w: maxX - minX, h: height },
    center: { x: (minX + maxX) / 2, y: (minY + maxY) / 2 },
    eyeY,
    // The mesh stops at the hairline; the top of the head is roughly a quarter of a face height higher.
    headTop: minY - height * 0.25,
    chinY: landmarks[F.chin].y,
    ...headPose(landmarks, aspect),
    blink: (shape('eyeBlinkLeft') + shape('eyeBlinkRight')) / 2,
    blinkMax: Math.max(shape('eyeBlinkLeft'), shape('eyeBlinkRight')),
    smile: (shape('mouthSmileLeft') + shape('mouthSmileRight')) / 2,
    mouthOpen: shape('jawOpen'),
    lookDown: (shape('eyeLookDownLeft') + shape('eyeLookDownRight')) / 2,
    lookUp: (shape('eyeLookUpLeft') + shape('eyeLookUpRight')) / 2,
    // Positive when both eyes look towards frame right (as the camera sees it).
    lookSide: ((shape('eyeLookOutLeft') - shape('eyeLookInLeft')) - (shape('eyeLookOutRight') - shape('eyeLookInRight'))) / 2,
    hasBlendshapes: 'eyeBlinkLeft' in b,
  };
}

function angleAt(a, b, c, aspect) {
  const v1 = { x: (a.x - b.x) * aspect, y: a.y - b.y }, v2 = { x: (c.x - b.x) * aspect, y: c.y - b.y };
  const cos = (v1.x * v2.x + v1.y * v2.y) / (Math.hypot(v1.x, v1.y) * Math.hypot(v2.x, v2.y) || 1);
  return deg(Math.acos(clamp(cos, -1, 1)));
}

function poseMetrics(landmarks, aspect) {
  const L = (name) => landmarks[P[name]];
  const shouldersVisible = visible(L('leftShoulder')) && visible(L('rightShoulder'));
  const hipsVisible = visible(L('leftHip')) && visible(L('rightHip'));
  const visiblePoints = landmarks.filter((point) => visible(point, 0.5));
  const xs = visiblePoints.map(({ x }) => x), ys = visiblePoints.map(({ y }) => y);
  const metrics = {
    box: xs.length ? { x: Math.min(...xs), y: Math.min(...ys), w: Math.max(...xs) - Math.min(...xs), h: Math.max(...ys) - Math.min(...ys) } : null,
    shouldersVisible, hipsVisible,
    noseVisible: visible(L('nose'), 0.6),
  };
  if (shouldersVisible) {
    const ls = L('leftShoulder'), rs = L('rightShoulder');
    const dx = (ls.x - rs.x) * aspect, dy = ls.y - rs.y, dz = (ls.z - rs.z) * aspect;
    metrics.shoulderWidth = Math.hypot(dx, dy);
    metrics.shoulderTilt = deg(Math.atan2(dy, Math.abs(dx)));
    // 0° = square to the camera, 90° = side-on. Pose depth is approximate, so treat this as a coarse estimate.
    metrics.shoulderTurn = deg(Math.atan2(Math.abs(dz), Math.abs(dx)));
    metrics.facingAway = dx > 0 ? false : true; // A subject facing the camera has their left shoulder on frame right.
    metrics.shoulderMid = { x: (ls.x + rs.x) / 2, y: (ls.y + rs.y) / 2 };
  }
  if (hipsVisible) {
    const lh = L('leftHip'), rh = L('rightHip');
    metrics.hipTilt = deg(Math.atan2(lh.y - rh.y, Math.abs((lh.x - rh.x) * aspect)));
    metrics.hipMid = { x: (lh.x + rh.x) / 2, y: (lh.y + rh.y) / 2 };
  }
  if (shouldersVisible && hipsVisible) {
    // An arm hangs "glued" to the body when the elbow and wrist sit beside the torso with a nearly straight elbow.
    const torsoWidth = Math.abs(L('leftShoulder').x - L('rightShoulder').x);
    metrics.arms = ['left', 'right'].map((side) => {
      const shoulder = L(`${side}Shoulder`), elbow = L(`${side}Elbow`), wrist = L(`${side}Wrist`), hip = L(`${side}Hip`);
      if (!visible(elbow) || !visible(wrist)) return { side, known: false };
      const bend = 180 - angleAt(shoulder, elbow, wrist, aspect);
      const outward = Math.sign(shoulder.x - (metrics.shoulderMid.x));
      const elbowGap = (elbow.x - shoulder.x) * outward / (torsoWidth || 1);
      const wristGap = (wrist.x - hip.x) * outward / (torsoWidth || 1);
      const hanging = wrist.y > elbow.y && elbow.y > shoulder.y && wrist.y > hip.y - 0.25 * Math.abs(hip.y - shoulder.y);
      return { side, known: true, bend, elbowGap, wristGap, pressed: hanging && bend < 25 && elbowGap < 0.18 && wristGap < 0.22, raised: wrist.y < L('nose').y };
    });
  }
  const knee = (side) => visible(L(`${side}Hip`)) && visible(L(`${side}Knee`)) && visible(L(`${side}Ankle`)) ?
    180 - angleAt(L(`${side}Hip`), L(`${side}Knee`), L(`${side}Ankle`), aspect) : null;
  metrics.kneeBend = { left: knee('left'), right: knee('right') };
  if (visible(L('leftAnkle')) && visible(L('rightAnkle')) && shouldersVisible) {
    metrics.stance = Math.abs(L('leftAnkle').x - L('rightAnkle').x) * aspect / (metrics.shoulderWidth || 1);
  }
  // Head estimate from the pose when the face mesh is unavailable (e.g. far away for full-length shots).
  const eyes = [L('leftEye'), L('rightEye')].filter((point) => visible(point, 0.5));
  if (eyes.length && visible(L('nose'), 0.5)) {
    const eyeY = mean(eyes.map(({ y }) => y));
    const mouthY = mean([L('mouthLeft'), L('mouthRight')].map(({ y }) => y));
    const unit = Math.max(Math.abs(mouthY - eyeY), 0.004);
    metrics.head = { eyeY, top: eyeY - unit * 1.9, chin: mouthY + unit, x: L('nose').x, size: unit * 3 };
    // Ear visibility hints at a turned head when the face mesh is unavailable.
    const ears = [L('leftEar'), L('rightEar')];
    if (ears.every((point) => visible(point, 0.3))) {
      const span = ears[0].x - ears[1].x;
      metrics.head.yawHint = span ? deg(Math.asin(clamp(((L('nose').x - (ears[0].x + ears[1].x) / 2) / (span / 2)) * 0.9, -1, 1))) : 0;
    }
  }
  metrics.extent = framingExtent(landmarks);
  metrics.cuts = jointCuts(landmarks);
  metrics.feetVisible = ['leftAnkle', 'rightAnkle', 'leftHeel', 'rightHeel'].every((name) => visible(L(name), 0.5) && L(name).y < 0.985);
  metrics.handsRaised = [L('leftWrist'), L('rightWrist')].filter((wrist) => visible(wrist, 0.6) && visible(L('nose'), 0.5) && wrist.y < L('nose').y - 0.02).length;
  return metrics;
}

/** How much of the body is in frame: close-up, head-and-shoulders, waist, three-quarter, or full length. */
export function framingExtent(landmarks) {
  const seen = (index) => visible(landmarks[index], 0.5) && inFrame(landmarks[index], -0.01);
  if ([P.leftAnkle, P.rightAnkle].some(seen)) return 'full';
  if ([P.leftKnee, P.rightKnee].some(seen)) return 'threeQuarter';
  if ([P.leftHip, P.rightHip].some(seen)) return 'waist';
  if ([P.leftShoulder, P.rightShoulder].some(seen)) return 'headShoulders';
  return 'closeup';
}

/** Joints sitting right on a frame edge: crops through joints look accidental. */
const PARENT = { [P.leftAnkle]: P.leftKnee, [P.rightAnkle]: P.rightKnee, [P.leftKnee]: P.leftHip, [P.rightKnee]: P.rightHip };
export function jointCuts(landmarks, band = 0.035) {
  const joints = { knee: [P.leftKnee, P.rightKnee], ankle: [P.leftAnkle, P.rightAnkle], elbow: [P.leftElbow, P.rightElbow], wrist: [P.leftWrist, P.rightWrist], hip: [P.leftHip, P.rightHip] };
  const cuts = [];
  for (const [joint, indices] of Object.entries(joints)) {
    for (const index of indices) {
      const point = landmarks[index];
      // Only joints the model actually sees (the skeleton hides the rest).
      if (!visible(point)) continue;
      // At the bottom edge, a cut ankle or knee also needs the joint above it in view and higher up;
      // otherwise the leg is a guess beyond the frame. Side edges keep horizontal limbs (seated, reclining).
      const above = landmarks[PARENT[index]];
      const guessedLeg = PARENT[index] !== undefined && (!visible(above) || above.y > point.y - 0.04);
      const edges = { bottom: point.y - 1, left: -point.x, right: point.x - 1 };
      for (const [edge, distance] of Object.entries(edges)) {
        if (edge === 'bottom' && guessedLeg) continue;
        const across = edge === 'bottom' ? point.x : point.y;
        if (Math.abs(distance) < band && across > -0.02 && across < 1.02) cuts.push({ joint, edge });
      }
    }
  }
  return cuts.filter((cut, index) => cuts.findIndex((other) => other.joint === cut.joint && other.edge === cut.edge) === index);
}

/** Pair face meshes with body poses (nearest nose) and summarise each person. */
export function buildPeople({ faces = [], poses = [] }, aspect) {
  const faceData = faces.map((face) => ({ face, metrics: faceMetrics(face, aspect) }));
  const people = poses.map(({ landmarks }) => ({ pose: poseMetrics(landmarks, aspect), landmarks }));
  const unmatched = new Set(faceData.keys());
  for (const person of people) {
    const nose = person.landmarks[P.nose];
    let best = -1, bestDistance = Infinity;
    for (const index of unmatched) {
      const { box } = faceData[index].metrics;
      const distance = Math.hypot((box.x + box.w / 2 - nose.x) * aspect, box.y + box.h / 2 - nose.y);
      if (distance < Math.max(box.w * aspect, box.h) && distance < bestDistance) { best = index; bestDistance = distance; }
    }
    if (best >= 0) { person.face = faceData[best].metrics; person.faceLandmarks = faceData[best].face.landmarks; unmatched.delete(best); }
  }
  for (const index of unmatched) people.push({ face: faceData[index].metrics, faceLandmarks: faceData[index].face.landmarks, pose: null, landmarks: null });
  for (const person of people) Object.assign(person, summarise(person));
  return people.sort((a, b) => a.center.x - b.center.x);
}

function summarise({ face, pose }) {
  const head = face ? { eyeY: face.eyeY, top: face.headTop, chin: face.chinY, x: face.center.x, size: face.box.h * 1.25 } : pose?.head;
  const box = pose?.box ? { ...pose.box } : face ? { ...face.box } : { x: 0, y: 0, w: 0, h: 0 };
  if (head) {
    const top = Math.min(box.y, head.top);
    box.h += box.y - top;
    box.y = top;
  }
  return {
    head,
    box,
    center: { x: head?.x ?? box.x + box.w / 2, y: box.y + box.h / 2 },
    extent: pose?.extent || 'closeup',
    // Size of the person relative to the frame, used to pick the main subject.
    prominence: (head?.size || 0) * 4 + box.h * box.w,
  };
}

/** The main subject: the most prominent person (largest, nearest the camera). */
export function mainSubject(people) {
  return people.reduce((best, person) => (!best || person.prominence > best.prominence ? person : best), null);
}

/** Brightness of the face against the rest of the frame, and left/right balance across the face. */
export function faceLight(data, width, height, box) {
  if (!box || box.w <= 0 || box.h <= 0) return null;
  const x0 = clamp(Math.floor(box.x * width), 0, width - 1), x1 = clamp(Math.ceil((box.x + box.w) * width), 1, width);
  const y0 = clamp(Math.floor((box.y + box.h * 0.15) * height), 0, height - 1), y1 = clamp(Math.ceil((box.y + box.h * 0.85) * height), 1, height);
  if (x1 - x0 < 2 || y1 - y0 < 2) return null;
  const mid = (x0 + x1) / 2;
  let face = 0, count = 0, left = 0, leftCount = 0, right = 0, rightCount = 0, clipped = 0, all = 0, allCount = 0;
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const i = (y * width + x) * 4;
      const value = 0.2126 * data[i] + 0.7152 * data[i + 1] + 0.0722 * data[i + 2];
      all += value; allCount++;
      if (x >= x0 && x < x1 && y >= y0 && y < y1) {
        face += value; count++;
        clipped += value > 245;
        if (x < mid) { left += value; leftCount++; } else { right += value; rightCount++; }
      }
    }
  }
  const leftMean = left / (leftCount || 1), rightMean = right / (rightCount || 1);
  const background = allCount > count ? (all - face) / (allCount - count) : all / allCount;
  return {
    face: face / count,
    background,
    clipped: clipped / count,
    // > 0 means the frame-right side of the face is brighter.
    balance: (rightMean - leftMean) / Math.max(1, (rightMean + leftMean) / 2),
  };
}
