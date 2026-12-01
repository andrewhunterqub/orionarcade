export const scenes = {
  food: { facing: 'environment', guide: 'plate', frame: 'Place the dish near a thirds intersection; leave space for the table.',
    tips: ['Try overhead for flat arrangements and a lower, angled view for tall dishes.', 'Use soft window light from the side. Turn off mixed-colour room lights.', 'Tidy the plate and table; keep only props that support the dish, not distract from it.'] },
  scenery: { facing: 'environment', guide: 'none', frame: 'Put the horizon on the upper or lower third, not in the middle.',
    tips: ['Choose one clear subject; use a path, shoreline, or foreground detail to lead the eye towards it.', 'Keep the horizon level and try placing it on a third; exclude details that compete with your subject.', 'Seek gentle early- or late-day light when practical. Choose a safe viewpoint before composing.'] },
  portrait: { facing: 'environment', guide: '', frame: 'Place the eyes near the upper third; leave a little headroom.',
    tips: ['Offer a slight shoulder turn or a shift of weight onto one leg; let your partner choose what feels comfortable.', 'Use soft light and encourage relaxed movement or a natural expression instead of holding a rigid pose.', 'Step back and use modest zoom if supported; keep faces away from the edges and check the background.'] },
  outfit: { facing: 'environment', guide: 'full', frame: 'Keep the full outfit in frame, with space above the head and below the feet.',
    tips: ['Hold the camera around waist height and keep it upright; leave room for the entire outfit and shoes.', 'Set the feet first: try one foot forward and weight on one leg, then give hands a relaxed place to rest.', 'Offer a slight body turn and a choice of where to look. Use a simple background; avoid cropping through joints.'] },
  selfie: { facing: 'user', guide: '', frame: 'Keep your eyes near the upper third and look towards the lens.',
    tips: ['Try the camera slightly above eye level and vary the angle; keep the phone secure.', 'Face a window or open sky for soft light, then adjust your position to reduce strong facial shadows.', 'Check the background and choose an expression that suits the moment; do not force a smile or pose.'] },
  groupSelfie: { facing: 'user', guide: 'wide', frame: 'Keep everyone inside the guide and away from the stretched edges.',
    tips: ['Increase camera distance so everyone fits; secure the phone if using a selfie stick.', 'Keep faces at a similar distance and check the background and edges before shooting.', 'Face the same soft light; let everyone settle into a comfortable expression.'] },
  group: { facing: 'environment', guide: 'wide', frame: 'Leave room for everyone and one recognisable detail of the location.',
    tips: ['Stagger heights and turn shoulders slightly towards the centre.', 'Keep people on a similar focal plane and check that every face is visible.', 'Step back first; use a wider available camera only if you need more space.'] },
  pet: { facing: 'environment', guide: 'wide', faceFraming: false, frame: 'Get down to your pet’s eye level; leave room around ears, paws, and the direction they look.',
    tips: ['Focus on the nearest eye and choose a simple background with space behind your pet.', 'Try gentle morning or evening light, or open shade. Avoid flash and wait for a brief pause in movement.', 'Keep sessions short and comfortable; never force a pose or lure your pet into danger.'] },
  concert: { facing: 'environment', guide: 'full', faceFraming: false, frame: 'Frame the performer with some stage context; leave space for instruments and gestures.',
    tips: ['Respect venue rules and other spectators. Keep flash off; it will not light a distant stage.', 'Anticipate expressive moments as light reaches different musicians; brace your phone and avoid microphones blocking faces.', 'Protect bright stage highlights and accept dark backgrounds or missed moments. Avoid excessive digital zoom.'] },
};

export function analyseLight(data) {
  if (!data.length || data.length % 4) return null;
  let total = 0, dark = 0, bright = 0;
  const luminances = [];
  for (let i = 0; i < data.length; i += 4) {
    const value = .2126 * data[i] + .7152 * data[i + 1] + .0722 * data[i + 2];
    total += value;
    dark += value < 40;
    bright += value > 240;
    luminances.push(value);
  }
  const mean = total / luminances.length;
  return { mean, dark: dark / luminances.length, bright: bright / luminances.length };
}

export function quantize(value, range) {
  const step = range.step > 0 ? range.step : .1;
  return Math.min(range.max, Math.max(range.min,
    range.min + Math.round((value - range.min) / step) * step));
}
