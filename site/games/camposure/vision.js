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

async function create(Task, fileset, options) {
  // GPU (WebGL) is much faster on phones; fall back to CPU where it is unavailable.
  try {
    return await Task.createFromOptions(fileset, { ...options, baseOptions: { ...options.baseOptions, delegate: 'GPU' } });
  } catch {
    return Task.createFromOptions(fileset, { ...options, baseOptions: { ...options.baseOptions, delegate: 'CPU' } });
  }
}

/**
 * Load face and pose trackers. Returns { detect(video, timestamp, which), close() }.
 * `quality` is 'lite' (faster) or 'full' (more accurate pose).
 */
export async function loadVision({ quality = 'lite', maxPeople = 6, importer = (url) => import(url) } = {}) {
  const vision = await importer(`${runtimeBase}/vision_bundle.mjs`);
  const fileset = await vision.FilesetResolver.forVisionTasks(`${runtimeBase}/wasm`);
  const [face, pose] = await Promise.all([
    create(vision.FaceLandmarker, fileset, {
      baseOptions: { modelAssetPath: modelUrls.face },
      runningMode: 'VIDEO',
      numFaces: maxPeople,
      outputFaceBlendshapes: true,
      outputFacialTransformationMatrixes: true,
      minFaceDetectionConfidence: 0.5,
      minFacePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    }),
    create(vision.PoseLandmarker, fileset, {
      baseOptions: { modelAssetPath: quality === 'full' ? modelUrls.poseFull : modelUrls.poseLite },
      runningMode: 'VIDEO',
      numPoses: maxPeople,
      minPoseDetectionConfidence: 0.5,
      minPosePresenceConfidence: 0.5,
      minTrackingConfidence: 0.5,
    }),
  ]);
  let lastTimestamp = 0;
  return {
    /** Run the trackers on one frame. Timestamps must increase, so they are nudged forward if needed. */
    detect(source, timestamp, { faces = true, poses = true } = {}) {
      const time = Math.max(timestamp, lastTimestamp + 1);
      lastTimestamp = time;
      const result = { faces: null, poses: null };
      if (faces) result.faces = normaliseFaces(face.detectForVideo(source, time));
      if (poses) result.poses = normalisePoses(pose.detectForVideo(source, time + 0.5));
      return result;
    },
    close() { face.close(); pose.close(); },
  };
}

export function normaliseFaces(result) {
  return (result?.faceLandmarks || []).map((landmarks, index) => {
    const shapes = {};
    for (const { categoryName, score } of result.faceBlendshapes?.[index]?.categories || []) shapes[categoryName] = score;
    return { landmarks, blendshapes: shapes, matrix: result.facialTransformationMatrixes?.[index]?.data || null };
  });
}

export function normalisePoses(result) {
  return (result?.landmarks || []).map((landmarks, index) => ({ landmarks, world: result.worldLandmarks?.[index] || null }));
}
