// A live checklist of the classic flattering-portrait basics, ticked from tracking.
// Each item: { id, label, state: true (done) | false (not yet) | null (can't tell right now) }.
export function flatteringChecklist({ subject = null, device = {}, frontCamera = false } = {}) {
  const face = subject?.face, pose = subject?.pose;
  const known = (value) => (value === undefined || value === null || Number.isNaN(value) ? null : value);
  const items = [
    { id: 'turn', label: 'Body turned slightly (not square to the camera)',
      state: pose?.shouldersVisible && Number.isFinite(pose.shoulderTurn) && ['waist', 'threeQuarter', 'full'].includes(subject.extent) ? pose.shoulderTurn >= 12 : null },
    { id: 'chin', label: 'Chin level or slightly down and forward',
      state: face ? face.pitch <= 18 && face.pitch >= -24 : null },
    { id: 'angle', label: 'Face turned slightly (three-quarter view)',
      state: face ? Math.abs(face.yaw) >= 6 && Math.abs(face.yaw) <= 40 : null },
    { id: 'tilt', label: 'Head straight or only gently tilted',
      state: face ? Math.abs(face.roll) <= 14 : null },
    { id: 'arms', label: 'Space between arms and body',
      state: pose?.arms && ['waist', 'threeQuarter', 'full'].includes(subject.extent) ? !pose.arms.some((arm) => arm.pressed) : null },
    { id: 'eyes', label: 'Eyes open, looking at the lens',
      state: face?.hasBlendshapes ? face.blink < 0.55 && face.lookDown < 0.45 && Math.abs(face.yaw) <= 40 : null },
    { id: 'expression', label: 'Relaxed expression',
      state: face?.hasBlendshapes ? face.smile >= 0.15 || face.mouthOpen < 0.2 : null },
    { id: 'camera', label: frontCamera ? 'Phone at eye level or slightly above' : 'Camera at eye level or slightly above',
      state: device.known ? device.pitch <= 12 && device.pitch >= -25 : null },
  ];
  return items.map((item) => ({ ...item, state: known(item.state) }));
}
