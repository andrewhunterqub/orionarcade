// Browser-only inference: the CDN serves code, and Hugging Face serves model files, never frames.
const runtimeUrl = 'https://cdn.jsdelivr.net/npm/@huggingface/transformers@3.8.1';
export const candidateScenes = {
  food: ['a photo of a plated meal on a table', 'a photo of a drink, coffee, or dessert', 'a close-up photo of food and ingredients'],
  scenery: ['a photo of a natural landscape, mountains, or a beach', 'a scenic travel photo of buildings, a street, or a landmark', 'a photo of a scenic outdoor view'],
  portrait: ['a close-up portrait of one person', 'a photo of a person from the shoulders or waist up', 'a selfie showing one person\'s face'],
  outfit: ['a full-length photo of a person showing their outfit and shoes', 'a mirror selfie showing a person\'s clothing from head to toe', 'a fashion photo showing the whole body of one person'],
  group: ['a photo of several people posing together', 'a group selfie showing multiple faces', 'a photo of friends or family gathered for a picture'],
  pet: ['a close-up photo of a pet dog or cat', 'a photo of a pet rabbit, bird, or other household animal', 'a photo of a pet playing or resting'],
  concert: ['a photo of musicians performing on a concert stage', 'a photo of a singer or band under stage lighting', 'a photo of a live music performance with instruments and an audience'],
  unknown: ['a photo of an empty room, furniture, or an unrelated object', 'a photo of a computer screen, document, or text', 'a blurry, dark, or unclear photo'],
};

export function aggregateSceneScores(results) {
  return Object.entries(candidateScenes).map(([scene, prompts]) => ({
    scene,
    // Every scene has the same number of prompts, so extra descriptions do not bias a category.
    score: results.reduce((sum, { label, score }) =>
      prompts.includes(label) && Number.isFinite(score) && score >= 0 && score <= 1 ? sum + score : sum, 0),
  }));
}

export function frameBounds(width, height, size = 224) {
  if (!(width > 0 && height > 0 && Number.isFinite(width) && Number.isFinite(height))) {
    throw new Error('Camera frame dimensions are unavailable.');
  }
  const scale = size / Math.max(width, height);
  return { x: (size - width * scale) / 2, y: (size - height * scale) / 2, width: width * scale, height: height * scale };
}

export async function loadSceneClassifier(onProgress) {
  const { pipeline, env } = await import(runtimeUrl);
  env.allowLocalModels = false;
  // GitHub Pages does not supply cross-origin isolation headers for threaded WASM.
  env.backends.onnx.wasm.numThreads = 1;
  const classify = await pipeline('zero-shot-image-classification', 'Xenova/clip-vit-base-patch32', {
    dtype: 'q8',
    device: 'wasm',
    progress_callback: onProgress,
  });
  return async (canvas) => {
    const results = await classify(canvas.toDataURL(), Object.values(candidateScenes).flat());
    return aggregateSceneScores(results);
  };
}

export function chooseScene(results, facing) {
  const sorted = [...results].filter(({ score }) => Number.isFinite(score) && score >= 0 && score <= 1).sort((a, b) => b.score - a.score);
  const best = sorted[0];
  if (!best || !Object.hasOwn(candidateScenes, best.scene) || best.scene === 'unknown' ||
      best.score < .4 || best.score - (sorted[1]?.score || 0) < .08) return null;
  if (facing === 'user' && best.scene === 'portrait') return 'selfie';
  if (facing === 'user' && best.scene === 'group') return 'groupSelfie';
  return best.scene;
}

export function stabilizeScene(previous, scene) {
  if (!scene) return { scene: null, count: 0 };
  return { scene, count: previous.scene === scene ? previous.count + 1 : 1 };
}
