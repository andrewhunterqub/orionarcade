// On-device face and body tracking with MediaPipe Tasks Vision.
// The runtime (WASM) comes from jsDelivr and the models from Google's model storage.
// Only code and model files are downloaded: camera frames never leave the device.
export const VISION_VERSION = '0.10.21';
export const runtimeBase = `https://cdn.jsdelivr.net/npm/@mediapipe/tasks-vision@${VISION_VERSION}`;
export const modelUrls = {
  poseLite: 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_lite/float16/1/pose_landmarker_lite.task',
  poseFull: 'https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/1/pose_landmarker_full.task',
  face: 'https://storage.googleapis.com/mediapipe-models/face_landmarker/face_landmarker/float16/1/face_landmarker.task',
};

/** Download a file with progress callbacks (loaded, total). */
export async function fetchWithProgress(url, onProgress = () => {}, fetcher = fetch) {
  const response = await fetcher(url);
  if (!response.ok) throw new Error(`Download failed (${response.status}): ${url}`);
  const total = Number(response.headers.get('content-length')) || 0;
  if (!response.body?.getReader) {
    const buffer = new Uint8Array(await response.arrayBuffer());
    onProgress(buffer.length, buffer.length);
    return buffer;
  }
  const reader = response.body.getReader();
  const chunks = [];
  let loaded = 0;
  for (;;) {
    const { done, value } = await reader.read();
    if (done) break;
    chunks.push(value);
    loaded += value.length;
    onProgress(loaded, total);
  }
  const buffer = new Uint8Array(loaded);
  let offset = 0;
  for (const chunk of chunks) { buffer.set(chunk, offset); offset += chunk.length; }
  return buffer;
}

async function create(Task, fileset, options, delegate) {
  const attempt = (which) => Task.createFromOptions(fileset, { ...options, baseOptions: { ...options.baseOptions, delegate: which } });
  // GPU (WebGL) is much faster on phones; fall back to CPU where it is unavailable.
  if (delegate === 'CPU') return attempt('CPU');
  try { return await attempt('GPU'); } catch { return attempt('CPU'); }
}

/**
 * Load face and pose trackers. Returns { detect(video, timestamp, which), close(), delegate }.
 * quality: 'lite' (faster) or 'full' (more accurate pose). delegate: 'GPU' (default, with CPU fallback) or 'CPU'.
 * onProgress(fraction) reports model download progress.
 */
let runtime = null;
/** The MediaPipe module and WASM file set, loaded once and shared by all trackers. */
async function loadRuntime(importer) {
  runtime ??= (async () => {
    const vision = await importer(`${runtimeBase}/vision_bundle.mjs`);
    const fileset = await vision.FilesetResolver.forVisionTasks(`${runtimeBase}/wasm`);
    return { vision, fileset };
  })().catch((error) => { runtime = null; throw error; });
  return runtime;
}

export const objectModelUrl = 'https://storage.googleapis.com/mediapipe-models/object_detector/efficientdet_lite0/int8/1/efficientdet_lite0.tflite';
// COCO categories that matter for pet and food photos.
export const PET_LABELS = ['dog', 'cat', 'bird', 'horse', 'sheep', 'cow', 'teddy bear'];
export const FOOD_LABELS = ['banana', 'apple', 'sandwich', 'orange', 'broccoli', 'carrot', 'hot dog', 'pizza', 'donut', 'cake', 'cup', 'bowl', 'wine glass', 'bottle'];

/** Pet and food detector (about 4.6 MB). CPU by default: the quantised model finds nothing on some GPU delegates, and it runs only a few times a second. Returns { detect(video, timestamp) -> [{ label, score, box (video-normalised) }], close() }. */
export async function loadObjects({ delegate = 'CPU', importer = (url) => import(url) } = {}) {
  const [{ vision, fileset }, model] = await Promise.all([loadRuntime(importer), fetchWithProgress(objectModelUrl)]);
  const detector = await create(vision.ObjectDetector, fileset, {
    baseOptions: { modelAssetBuffer: model },
    runningMode: 'VIDEO',
    scoreThreshold: 0.35,
    maxResults: 8,
    categoryAllowlist: [...PET_LABELS, ...FOOD_LABELS],
  }, delegate);
  let lastTimestamp = 0;
  return {
    detect(source, timestamp) {
      const time = Math.max(Math.round(timestamp), lastTimestamp + 1);
      lastTimestamp = time;
      const width = source.videoWidth || source.width, height = source.videoHeight || source.height;
      return normaliseObjects(detector.detectForVideo(source, time), width, height);
    },
    close() { detector.close(); },
  };
}

export function normaliseObjects(result, width, height) {
  return (result?.detections || []).map(({ categories, boundingBox: b }) => ({
    label: categories?.[0]?.categoryName || '',
    score: categories?.[0]?.score || 0,
    box: { x: b.originX / width, y: b.originY / height, w: b.width / width, h: b.height / height },
  })).filter(({ label }) => label);
}

export const segmenterModelUrl = 'https://storage.googleapis.com/mediapipe-models/image_segmenter/selfie_segmenter/float16/1/selfie_segmenter.tflite';

/** Person segmentation (about 250 KB) for background blur. Returns { segment(canvas) -> { mask: Float32Array, width, height } }. */
export async function loadSegmenter({ importer = (url) => import(url) } = {}) {
  const [{ vision, fileset }, model] = await Promise.all([loadRuntime(importer), fetchWithProgress(segmenterModelUrl)]);
  const segmenter = await create(vision.ImageSegmenter, fileset, {
    baseOptions: { modelAssetBuffer: model },
    runningMode: 'IMAGE',
    outputConfidenceMasks: true,
    outputCategoryMask: false,
  }, 'CPU');
  return {
    segment(canvas) {
      const result = segmenter.segment(canvas);
      const mask = result.confidenceMasks[0];
      const output = { mask: mask.getAsFloat32Array().slice(), width: mask.width, height: mask.height };
      result.close?.();
      return output;
    },
    close() { segmenter.close(); },
  };
}

export async function loadVision({ quality = 'lite', maxPeople = 6, delegate = 'GPU', onProgress = () => {}, importer = (url) => import(url) } = {}) {
  const poseUrl = quality === 'full' ? modelUrls.poseFull : modelUrls.poseLite;
  const sizes = { face: 3.8e6, pose: quality === 'full' ? 9.4e6 : 5.8e6 };
  const loaded = { face: 0, pose: 0 };
  const report = (key) => (bytes, total) => {
    if (total) sizes[key] = total;
    loaded[key] = bytes;
    onProgress(Math.min(1, (loaded.face + loaded.pose) / (sizes.face + sizes.pose)));
  };
  const [{ vision, fileset }, faceModel, poseModel] = await Promise.all([
    loadRuntime(importer),
    fetchWithProgress(modelUrls.face, report('face')),
    fetchWithProgress(poseUrl, report('pose')),
  ]);
  // If one tracker fails to build, close the other so its GPU and WASM memory is released.
  const settled = await Promise.allSettled([
    create(vision.FaceLandmarker, fileset, {
      baseOptions: { modelAssetBuffer: faceModel },
      runningMode: 'VIDEO',
      numFaces: maxPeople,
      outputFaceBlendshapes: true,
      outputFacialTransformationMatrixes: false,
      minFaceDetectionConfidence: 0.5,
      minFacePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    }, delegate),
    create(vision.PoseLandmarker, fileset, {
      baseOptions: { modelAssetBuffer: poseModel },
      runningMode: 'VIDEO',
      numPoses: maxPeople,
      minPoseDetectionConfidence: 0.5,
      minPosePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    }, delegate),
  ]);
  const failure = settled.find((item) => item.status === 'rejected');
  if (failure) {
    for (const item of settled) if (item.status === 'fulfilled') item.value.close();
    throw failure.reason;
  }
  const [face, pose] = settled.map((item) => item.value);
  let lastTimestamp = 0;
  return {
    delegate,
    /** Run the trackers on one frame. Timestamps must increase, so they are nudged forward if needed. */
    detect(source, timestamp, { faces = true, poses = true } = {}) {
      const time = Math.max(Math.round(timestamp), lastTimestamp + 1);
      lastTimestamp = time;
      const result = { faces: null, poses: null };
      if (faces) result.faces = normaliseFaces(face.detectForVideo(source, time));
      if (poses) result.poses = normalisePoses(pose.detectForVideo(source, time));
      return result;
    },
    close() { face.close(); pose.close(); },
  };
}

export function normaliseFaces(result) {
  return (result?.faceLandmarks || []).map((landmarks, index) => {
    const shapes = {};
    for (const { categoryName, score } of result.faceBlendshapes?.[index]?.categories || []) shapes[categoryName] = score;
    return { landmarks, blendshapes: shapes };
  });
}

export function normalisePoses(result) {
  return (result?.landmarks || []).map((landmarks) => ({ landmarks }));
}

/**
 * The same trackers in a Web Worker, so tracking never blocks the camera UI.
 * detect() returns a promise. Resolves to null where the worker could not use the GPU
 * (the main thread usually can, and is faster than the CPU there).
 */
/**
 * A copy of the current video frame, scaled so its long side is at most `maxSide` pixels. The models work at a
 * few hundred pixels anyway, and landmarks are normalised, so this only saves copying full camera frames.
 */
export function frameBitmap(source, maxSide) {
  const width = source.videoWidth || source.width, height = source.videoHeight || source.height;
  const scale = Math.min(1, maxSide / Math.max(width, height));
  if (scale >= 1 || !width) return createImageBitmap(source);
  return createImageBitmap(source, { resizeWidth: Math.round(width * scale), resizeHeight: Math.round(height * scale), resizeQuality: 'medium' })
    .catch(() => createImageBitmap(source)); // Older browsers without resize options.
}

export async function loadVisionWorker({ quality = 'lite', maxPeople = 6, onProgress = () => {}, workerUrl = new URL('./vision-worker.js', import.meta.url) } = {}) {
  if (typeof Worker === 'undefined' || typeof createImageBitmap === 'undefined' || typeof OffscreenCanvas === 'undefined') return null;
  const poseUrl = quality === 'full' ? modelUrls.poseFull : modelUrls.poseLite;
  const sizes = { face: 3.8e6, pose: quality === 'full' ? 9.4e6 : 5.8e6 }, loaded = { face: 0, pose: 0 };
  const report = (key) => (bytes, total) => {
    if (total) sizes[key] = total;
    loaded[key] = bytes;
    onProgress(Math.min(1, (loaded.face + loaded.pose) / (sizes.face + sizes.pose)));
  };
  const [faceModel, poseModel] = await Promise.all([fetchWithProgress(modelUrls.face, report('face')), fetchWithProgress(poseUrl, report('pose'))]);
  const worker = new Worker(workerUrl);
  const ready = await new Promise((resolve) => {
    // A generous limit while the runtime downloads; a short one once it has loaded.
    let timeout = setTimeout(() => resolve({ type: 'error', message: 'timed out' }), 180000);
    worker.onmessage = ({ data }) => {
      if (data.type === 'loaded') { clearTimeout(timeout); timeout = setTimeout(() => resolve({ type: 'error', message: 'timed out' }), 45000); return; }
      clearTimeout(timeout);
      resolve(data);
    };
    worker.onerror = () => { clearTimeout(timeout); resolve({ type: 'error', message: 'worker failed' }); };
    worker.postMessage({ type: 'init', runtimeBase, maxPeople, delegate: 'GPU', faceModel: faceModel.buffer, poseModel: poseModel.buffer }, [faceModel.buffer, poseModel.buffer]);
  });
  if (ready.type !== 'ready' || ready.delegate !== 'GPU') { worker.terminate(); return null; }
  const pending = new Map();
  let nextId = 0, closed = false;
  const settle = (id, fn, value) => {
    const request = pending.get(id);
    if (!request) return;
    pending.delete(id);
    clearTimeout(request.timer);
    request[fn](value);
  };
  const failAll = (message) => { for (const id of [...pending.keys()]) settle(id, 'reject', new Error(message)); };
  worker.onmessage = ({ data }) => {
    if (data.type === 'result' || data.type === 'objects-ready') settle(data.id, 'resolve', data.result);
    else settle(data.id, 'reject', new Error(data.message));
  };
  // A crashed or killed worker sends nothing: reject everything so the app can fall back.
  worker.onerror = () => failAll('worker crashed');
  worker.onmessageerror = () => failAll('worker message error');
  // The first inference can be slow (GPU shader compilation), so it gets a generous limit; later ones 8 s.
  let warmedUp = false;
  const call = (message, transfer = [], ms = warmedUp ? 8000 : 30000) => new Promise((resolve, reject) => {
    if (closed) { transfer.forEach((item) => item.close?.()); reject(new Error('closed')); return; }
    const id = nextId++;
    pending.set(id, { resolve: (value) => { warmedUp = true; resolve(value); }, reject, timer: setTimeout(() => settle(id, 'reject', new Error('timed out')), ms) });
    worker.postMessage({ ...message, id }, transfer);
  });
  return {
    delegate: 'GPU',
    worker: true,
    async detect(source, timestamp, which = { faces: true, poses: true }) {
      const bitmap = await frameBitmap(source, 960);
      return call({ type: 'detect', bitmap, timestamp, faces: which.faces !== false, poses: which.poses !== false }, [bitmap]);
    },
    /** Live person segmentation for the blur preview. segment() resolves to { mask (Uint8Array), width, height }. */
    async loadSegmenter() {
      const model = await fetchWithProgress(segmenterModelUrl);
      await call({ type: 'init-segmenter', model: model.buffer }, [model.buffer], 30000);
      return {
        async segment(source, timestamp) {
          const bitmap = await frameBitmap(source, 512);
          return call({ type: 'segment', bitmap, timestamp }, [bitmap]);
        },
      };
    },
    /** The pet and food detector, in the same worker. Same interface as loadObjects(), but detect() returns a promise. */
    async loadObjects() {
      const model = await fetchWithProgress(objectModelUrl);
      await call({ type: 'init-objects', model: model.buffer, labels: [...PET_LABELS, ...FOOD_LABELS] }, [model.buffer], 30000);
      return {
        worker: true,
        async detect(source, timestamp) {
          const bitmap = await frameBitmap(source, 640);
          return call({ type: 'detect-objects', bitmap, timestamp }, [bitmap]);
        },
        close() {},
      };
    },
    close() {
      closed = true;
      failAll('closed');
      worker.postMessage({ type: 'close' });
      setTimeout(() => worker.terminate(), 500);
    },
  };
}
