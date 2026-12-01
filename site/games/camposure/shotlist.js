// Shot lists: a few varied shots per scene, ticked off automatically from what was captured.
export const SHOT_LISTS = {
  portrait: [
    { id: 'headshot', label: 'Headshot (head and shoulders)', test: (s) => ['closeup', 'headShoulders'].includes(s.extent) },
    { id: 'waist', label: 'Waist up', test: (s) => s.extent === 'waist' },
    { id: 'full', label: 'Full length', test: (s) => s.extent === 'full' },
    { id: 'laugh', label: 'Big laugh', test: (s) => s.smile > 0.75 && s.mouthOpen > 0.25 },
    { id: 'away', label: 'Candid: looking away', test: (s) => Math.abs(s.yaw) > 25 },
  ],
  outfit: [
    { id: 'front', label: 'Full length, facing the camera', test: (s) => s.extent === 'full' && s.turn < 25 },
    { id: 'angle', label: 'Full length, body turned', test: (s) => s.extent === 'full' && s.turn >= 25 },
    { id: 'detail', label: 'Detail: waist up', test: (s) => ['waist', 'threeQuarter'].includes(s.extent) },
    { id: 'pose', label: 'Matched a pose idea', test: (s) => s.poseMatched },
  ],
  selfie: [
    { id: 'smile', label: 'Smile', test: (s) => s.smile > 0.6 },
    { id: 'angle', label: 'Head turned slightly', test: (s) => Math.abs(s.yaw) > 12 && Math.abs(s.yaw) < 35 },
    { id: 'wide', label: 'Wider, with the background', test: (s) => s.headSize < 0.28 },
  ],
  group: [
    { id: 'all', label: 'Everyone in, eyes open', test: (s) => s.people >= 2 && !s.blinked },
    { id: 'laugh', label: 'Everyone laughing', test: (s) => s.people >= 2 && s.allSmiling },
    { id: 'pose', label: 'Fun pose (arms up, jump…)', test: (s) => s.poseMatched },
  ],
  pet: [
    { id: 'eye', label: 'At eye level', test: (s) => s.pitch !== null && s.pitch > -20 },
    { id: 'close', label: 'Close-up', test: (s) => s.objectSize > 0.25 },
    { id: 'wide', label: 'With their surroundings', test: (s) => s.objectSize > 0 && s.objectSize < 0.12 },
  ],
  food: [
    { id: 'overhead', label: 'Straight overhead', test: (s) => s.flatDown },
    { id: 'angle', label: 'At a low angle', test: (s) => s.pitch !== null && s.pitch > -45 },
    { id: 'close', label: 'Close-up detail', test: (s) => s.objectSize > 0.45 },
  ],
  scenery: [
    { id: 'third', label: 'Horizon on a third', test: (s) => s.horizonY !== null && Math.abs(Math.abs(s.horizonY - 0.5) - 1 / 6) < 0.06 },
    { id: 'people', label: 'With a person for scale', test: (s) => s.people >= 1 },
  ],
};
SHOT_LISTS.groupSelfie = SHOT_LISTS.group;
SHOT_LISTS.concert = [];

/** Ids of shots in `scene` that a capture with summary `shot` satisfies. */
export function shotsFor(scene, shot) {
  return (SHOT_LISTS[scene] || []).filter((item) => {
    try { return item.test(shot); } catch { return false; }
  }).map((item) => item.id);
}

/** A capture summary from analysis results; every field has a safe default. */
export function summariseShot({ subject = null, people = [], device = {}, objects = [], horizon = null, poseMatched = false } = {}) {
  const face = subject?.face;
  const faces = people.filter((person) => person.face?.hasBlendshapes);
  return {
    extent: subject?.extent || null,
    smile: face?.smile ?? 0,
    mouthOpen: face?.mouthOpen ?? 0,
    yaw: face?.yaw ?? 0,
    turn: subject?.pose?.shoulderTurn ?? 0,
    headSize: subject?.head?.size ?? 1,
    people: people.length,
    blinked: faces.some((person) => person.face.blink > 0.55),
    allSmiling: faces.length >= 2 && faces.every((person) => person.face.smile > 0.6),
    pitch: device.known ? device.pitch : null,
    // Phone held flat, camera facing down (the level is undefined then, so `known` is false).
    flatDown: Boolean(device.flat && device.pitch < -60),
    objectSize: Math.max(0, ...objects.map(({ box }) => box.w * box.h)),
    horizonY: horizon ? horizon.y : null,
    poseMatched,
  };
}
