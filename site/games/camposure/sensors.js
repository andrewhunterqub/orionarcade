// Phone attitude from the orientation sensors: roll (horizon tilt) and pitch (camera pointing up/down),
// plus a shake estimate from the gyroscope. All optional; the app works without them.

/** Gravity direction in device coordinates from DeviceOrientationEvent beta/gamma (degrees). */
export function gravity(beta, gamma) {
  const b = beta * Math.PI / 180, g = gamma * Math.PI / 180;
  return { x: Math.cos(b) * Math.sin(g), y: -Math.sin(b), z: -Math.cos(b) * Math.cos(g) };
}

const normalise = (angle) => ((angle + 540) % 360) - 180;

/**
 * roll: degrees the phone is rotated clockwise from level (top leaning right), for the current screen orientation.
 *   The horizon then appears rotated the other way on screen; the fix is to rotate the phone back (counter-clockwise).
 * pitch: degrees the rear camera points above (+) or below (−) the horizon.
 */
export function attitude(beta, gamma, screenAngle = 0) {
  const g = gravity(beta, gamma);
  const deviceRoll = Math.atan2(g.x, -g.y) * 180 / Math.PI;
  const pitch = Math.asin(Math.max(-1, Math.min(1, g.z))) * 180 / Math.PI;
  // Facing straight up or down, the horizon is undefined.
  const flat = Math.hypot(g.x, g.y) < 0.35;
  return { roll: normalise(deviceRoll + screenAngle), pitch, flat };
}

export function createSensors() {
  const state = { known: false, roll: 0, pitch: 0, flat: false, shake: 0 };
  let listening = false;
  const screenAngle = () => screen.orientation?.angle ?? (typeof window.orientation === 'number' ? window.orientation : 0);
  function onOrientation(event) {
    if (event.beta == null || event.gamma == null) return;
    const next = attitude(event.beta, event.gamma, screenAngle());
    // Light smoothing to keep the level indicator calm.
    state.roll = state.known ? state.roll + normalise(next.roll - state.roll) * 0.35 : next.roll;
    state.pitch = state.known ? state.pitch * 0.65 + next.pitch * 0.35 : next.pitch;
    state.flat = next.flat;
    state.known = !next.flat;
  }
  function onMotion(event) {
    const rate = event.rotationRate;
    if (!rate) return;
    const magnitude = Math.hypot(rate.alpha || 0, rate.beta || 0, rate.gamma || 0);
    state.shake = state.shake * 0.8 + (magnitude / 20) * 0.2;
  }
  return {
    state,
    /** Must be called from a user gesture on iOS. Resolves even if permission is refused. */
    async start() {
      if (listening) return;
      // Ask where the browser wants permission (iOS, and newer Chrome). Listen regardless of the answer:
      // where access is refused, the events simply never arrive.
      // Both requests start synchronously, inside the user's tap, as iOS requires.
      try {
        const asks = [DeviceOrientationEvent, DeviceMotionEvent]
          .filter((type) => typeof type !== 'undefined' && typeof type.requestPermission === 'function')
          .map((type) => type.requestPermission().catch(() => {}));
        await Promise.all(asks);
      } catch { /* listen anyway */ }
      window.addEventListener('deviceorientation', onOrientation);
      window.addEventListener('devicemotion', onMotion);
      listening = true;
    },
    stop() {
      window.removeEventListener('deviceorientation', onOrientation);
      window.removeEventListener('devicemotion', onMotion);
      listening = false;
      state.known = false;
    },
  };
}
