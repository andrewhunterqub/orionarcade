// A short review of a captured photo: what works, what the photographer and the subject could do better,
// and an idea for the next, different shot — each with an instruction for both people.
import { SHOT_LISTS } from './shotlist.js';

// For each shot-list item: what the photographer does (camera) and what the subject does.
// When one person is both (front camera, tripod), `you` replaces them where the wording differs.
export const NEXT_SHOTS = {
  portrait: {
    headshot: { camera: 'Step in or zoom until head and shoulders fill the frame', subject: 'Chin forward and a little down; relax the shoulders',
      you: { camera: 'Bring the camera closer: head and shoulders filling the frame', subject: 'Chin forward and a little down; relax your shoulders' } },
    waist: { camera: 'Frame from the waist up, eyes on the upper third', subject: 'Turn the body a little; one hand on the hip or in a pocket',
      you: { camera: 'Move the camera back to frame you from the waist up', subject: 'Turn your body a little; one hand on the hip or in a pocket' } },
    full: { camera: 'Step back, hold the phone upright at waist height and include the feet', subject: 'Weight on the back leg, front knee soft',
      you: { camera: 'Put the phone upright at waist height, far enough back to include your feet', subject: 'Weight on your back leg, front knee soft' } },
    laugh: { camera: 'Hold the shutter for a burst as the laugh starts', subject: 'Fake the biggest laugh you can… then a real one',
      you: { camera: 'Set the timer with a burst', subject: 'Fake the biggest laugh you can… then a real one' } },
    away: { camera: 'Keep shooting while they look away', subject: 'Look off to the side at something, then slowly back',
      you: { camera: 'Set the timer', subject: 'Look off to the side at something, then slowly back to the lens' } },
  },
  outfit: {
    front: { camera: 'Step back, phone upright at waist height, feet in frame', subject: 'Face the camera, weight on one leg',
      you: { camera: 'Phone upright at waist height, far enough back to show your feet', subject: 'Face the camera, weight on one leg' } },
    angle: { camera: 'Keep the head-to-toe framing', subject: 'Turn the body about 30° to one side, face back to the camera' },
    detail: { camera: 'Step in to frame from the waist up', subject: 'Adjust a sleeve or jacket, like no one is watching',
      you: { camera: 'Move the camera in to frame you from the waist up', subject: 'Adjust a sleeve or jacket, like no one is watching' } },
    pose: { camera: 'Open Poses and pick an outline', subject: 'Match the outline, limb by limb' },
  },
  selfie: {
    smile: { camera: 'Hold the phone slightly above eye level', subject: 'Think of someone who makes you laugh' },
    angle: { camera: 'Keep the phone where it is', subject: 'Turn your face a touch to one side, one ear nearer the lens' },
    wide: { camera: 'Hold the phone further away so the background shows', subject: 'Move a little to one side of the frame' },
  },
  group: {
    all: { camera: 'Shoot a burst: one frame will have everyone’s eyes open', subject: 'Everyone look at the lens, chins slightly forward' },
    laugh: { camera: 'Shoot a burst on the laugh', subject: 'On three, everyone shout your favourite food!' },
    pose: { camera: 'Open Poses and pick a group pose', subject: 'Everyone: arms up on three!' },
  },
  pet: {
    eye: { camera: 'Get down to your pet’s eye level', subject: 'Hold a treat right next to the lens' },
    close: { camera: 'Get close: fill the frame with the face', subject: 'Make a squeaky noise just above the lens' },
    wide: { camera: 'Step back to show where they are' },
  },
  food: {
    overhead: { camera: 'Hold the phone flat, straight above the dish, light from the side' },
    angle: { camera: 'Lower the phone to about 45° for the side of the dish' },
    close: { camera: 'Go in close on the best-looking detail' },
  },
  scenery: {
    third: { camera: 'Put the horizon on the upper or lower third line' },
    people: { camera: 'Add a person for scale', subject: 'Stand on a third line, small in the frame' },
  },
};
NEXT_SHOTS.groupSelfie = NEXT_SHOTS.group;

// Once the shot list is done: variations that make a set more interesting.
const VARIATIONS = {
  people: [
    { label: 'Landscape, off-centre', camera: 'Turn the phone sideways and put them on a third line', subject: 'Look into the open side of the frame',
      you: { camera: 'Turn the phone sideways and place yourself on a third line', subject: 'Look into the open side of the frame' } },
    { label: 'Softer light', camera: 'Find open shade, or put a window beside them', subject: 'Turn your face towards the brightest light',
      you: { camera: 'Find open shade, or stand beside a window', subject: 'Turn your face towards the brightest light' } },
    { label: 'From a little higher', camera: 'Raise the phone just above their eye level', subject: 'Look up at the lens, chin slightly forward',
      you: { camera: 'Raise the phone just above your eye level', subject: 'Look up at the lens, chin slightly forward' } },
    { label: 'Candid moment', camera: 'Keep shooting between poses', subject: 'Walk, laugh or fix your hair: ignore the camera' },
  ],
  pet: [{ label: 'Action', camera: 'Shoot a burst at a fast shutter', subject: 'Throw a toy past the camera' }],
  food: [{ label: 'Human touch', camera: 'Frame a hand reaching in', subject: 'Reach for the dish or pour a drink' }],
  scenery: [{ label: 'Foreground interest', camera: 'Lower the phone and include a rock, path or flowers in front' }],
};

const MAX = 3;

/**
 * input: { scene, issues: the directions live at capture ([] if none), checklist: flattering items,
 *          score, shake, blinked, you (the subject holds the phone), done: shot-list ids done so far, count: photos taken }
 * returns { verdict, works: [text], camera: [text], subject: [text], next: { label, camera, subject } | null }
 */
export function reviewShot({ scene, issues = [], checklist = [], score = null, shake = 0, blinked = false, people = true, light = null, you = false, done = new Set(), count = 0 } = {}) {
  const camera = [], subject = [];
  if (shake > 0.8) camera.push('Hold the phone still (brace your elbows) to keep it sharp');
  if (blinked) subject.push('Eyes open: take another straight away');
  for (const issue of issues) {
    const list = issue.who === 'subject' ? subject : camera;
    if (!list.includes(issue.text)) list.push(issue.text);
  }

  const works = [];
  const ids = new Set(issues.map((issue) => issue.id));
  const cameraIssues = issues.some((issue) => issue.who === 'camera');
  const lightIssues = issues.some((issue) => issue.who === 'light');
  if (!cameraIssues) works.push(people ? 'Well framed: good space around the subject' : 'Well framed');
  if (!lightIssues && light) works.push(people ? 'Good light on the face' : 'Good exposure');
  if (shake <= 0.4) works.push('Sharp: the phone was steady');
  const goodPose = checklist.filter((item) => item.state === true && !ids.has(item.id));
  const POSITIVE = { turn: 'Body turned: a slimmer, more natural shape', chin: 'Chin at a flattering angle', angle: 'Face turned slightly: shows its shape',
    arms: 'Space between arms and body', eyes: 'Eyes open, looking at the lens', expression: 'Relaxed expression', camera: 'Camera at a flattering height' };
  for (const item of goodPose) if (POSITIVE[item.id]) works.push(POSITIVE[item.id]);

  const penalty = issues.reduce((sum, issue) => sum + (issue.weight || 0), 0);
  const value = Number.isFinite(score) ? score : 100 - penalty;
  const serious = blinked || shake > 0.8 || issues.some((issue) => issue.blocking || issue.weight >= 12);
  const verdict = serious ? 'Worth another try' : value >= 85 ? 'Strong shot' : value >= 65 ? 'Good shot' : 'Worth another try';

  return { you, people, verdict, works: works.slice(0, MAX), camera: camera.slice(0, MAX), subject: subject.slice(0, MAX), next: nextShot(scene, done, count, you) };
}

/** The next shot to try: the first shot-list item not yet taken, then variations. */
export function nextShot(scene, done = new Set(), count = 0, you = false) {
  const list = SHOT_LISTS[scene] || [];
  const ideas = NEXT_SHOTS[scene] || {};
  // One person doing both: use the self-directed wording where there is one.
  const words = (idea) => {
    const { you: own, ...rest } = idea;
    return you && own ? { ...rest, ...own } : rest;
  };
  const item = list.find((shot) => !done.has(shot.id) && ideas[shot.id]);
  if (item) return { id: item.id, label: item.label, ...words(ideas[item.id]) };
  const kind = ['pet', 'food', 'scenery'].includes(scene) ? scene : scene === 'concert' ? null : 'people';
  const options = (kind && VARIATIONS[kind]) || [];
  if (!options.length) return null;
  let pick = options[count % options.length];
  // One person doing both: skip ideas that need a separate photographer.
  if (you && pick.label === 'Candid moment') pick = options[(count + 1) % options.length];
  return { id: `variation-${pick.label}`, ...words(pick) };
}
