// Light finder: turn slowly while the light on the face is scored, then go back to the best direction.

/** 0..1 quality of the light on a face: bright enough, not blown out, even, and not backlit. */
export function lightScore(face) {
  if (!face) return 0;
  const level = 1 - Math.min(1, Math.abs(face.face - 150) / 110);       // Well exposed face.
  const even = 1 - Math.min(1, Math.abs(face.balance) / 0.8);           // Even across the face.
  const front = face.background > face.face + 40 ? 0.4 : 1;            // Penalise backlight.
  const clipped = 1 - Math.min(1, face.clipped * 4);                    // Blown-out skin.
  return Math.max(0, level * 0.45 + even * 0.35 + clipped * 0.2) * front;
}

/**
 * A small state machine. update(score, now) returns { phase, text, progress }.
 * Phases: 'sweep' (turn slowly, recording), 'return' (go back to the best light), 'found', 'none' (no face seen).
 */
export function createLightFinder({ sweepMs = 12000, near = 0.95 } = {}) {
  let started = null, best = 0, seen = 0, phase = 'sweep', foundAt = null;
  return {
    update(score, now) {
      if (started === null) started = now;
      if (score > 0) seen++;
      if (phase === 'sweep') {
        best = Math.max(best, score);
        const progress = Math.min(1, (now - started) / sweepMs);
        if (progress < 1) return { phase, progress, text: 'Turn slowly on the spot, all the way round' };
        if (!seen || best < 0.15) { phase = 'none'; return { phase, progress: 1, text: 'No face found. Try again facing the camera.' }; }
        phase = 'return';
      }
      if (phase === 'return') {
        const closeness = best ? score / best : 0;
        if (closeness >= near) { phase = 'found'; foundAt = now; }
        else return { phase, progress: closeness, text: closeness > 0.8 ? 'Nearly there: keep turning slowly' : 'Now turn back slowly towards the best light' };
      }
      if (phase === 'found') return { phase, progress: 1, text: 'There! This is your best light', done: now - foundAt > 2500 };
      return { phase, progress: 1, text: 'No face found. Try again facing the camera.', done: true };
    },
    get best() { return best; },
  };
}
