// Runs MediaPipe face and pose tracking off the main thread so the camera UI stays smooth.
// A classic worker: the MediaPipe CommonJS bundle is loaded with importScripts.
/* global importScripts */
let face = null, pose = null, lastTimestamp = 0, fileset = null, objects = null, lastObjectTime = 0, segmenter = null, lastSegmentTime = 0;

self.onmessage = async ({ data }) => {
  if (data.type === 'init') {
    try {
      // jsDelivr serves .cjs with a non-JavaScript type, which importScripts refuses: load it via a typed Blob URL.
      const source = await (await fetch(`${data.runtimeBase}/vision_bundle.cjs`)).text();
      const url = URL.createObjectURL(new Blob([source], { type: 'text/javascript' }));
      self.exports = {};
      importScripts(url);
      URL.revokeObjectURL(url);
      self.postMessage({ type: 'loaded' });
      const { FilesetResolver, FaceLandmarker, PoseLandmarker } = self.exports;
      fileset = await FilesetResolver.forVisionTasks(`${data.runtimeBase}/wasm`);
      let used = 'GPU';
      const make = async (Task, options) => {
        const attempt = (delegate) => Task.createFromOptions(fileset, { ...options, baseOptions: { ...options.baseOptions, delegate } });
        if (data.delegate === 'CPU') { used = 'CPU'; return attempt('CPU'); }
        try { return await attempt('GPU'); } catch { used = 'CPU'; return attempt('CPU'); }
      };
      [face, pose] = await Promise.all([
        make(FaceLandmarker, { baseOptions: { modelAssetBuffer: new Uint8Array(data.faceModel) }, runningMode: 'VIDEO', numFaces: data.maxPeople, outputFaceBlendshapes: true, minFaceDetectionConfidence: 0.5, minFacePresenceConfidence: 0.5, minTrackingConfidence: 0.5 }),
        make(PoseLandmarker, { baseOptions: { modelAssetBuffer: new Uint8Array(data.poseModel) }, runningMode: 'VIDEO', numPoses: data.maxPeople, minPoseDetectionConfidence: 0.5, minPosePresenceConfidence: 0.5, minTrackingConfidence: 0.5 }),
      ]);
      self.postMessage({ type: 'ready', delegate: used });
    } catch (error) {
      self.postMessage({ type: 'error', message: String(error?.message || error) });
    }
    return;
  }
  if (data.type === 'detect') {
    const { bitmap, id } = data;
    try {
      const time = Math.max(Math.round(data.timestamp), lastTimestamp + 1);
      lastTimestamp = time;
      const result = { faces: null, poses: null };
      if (data.faces) {
        const found = face.detectForVideo(bitmap, time);
        result.faces = (found.faceLandmarks || []).map((landmarks, index) => {
          const blendshapes = {};
          for (const { categoryName, score } of found.faceBlendshapes?.[index]?.categories || []) blendshapes[categoryName] = score;
          return { landmarks: landmarks.map(({ x, y, z }) => ({ x, y, z })), blendshapes };
        });
      }
      if (data.poses) {
        const found = pose.detectForVideo(bitmap, time);
        result.poses = (found.landmarks || []).map((landmarks) => ({ landmarks: landmarks.map(({ x, y, z, visibility }) => ({ x, y, z, visibility })) }));
      }
      self.postMessage({ type: 'result', id, result });
    } catch (error) {
      self.postMessage({ type: 'detect-error', id, message: String(error?.message || error) });
    } finally {
      bitmap.close();
    }
    return;
  }
  if (data.type === 'init-objects') {
    try {
      // CPU: the quantised detector finds nothing on some GPU delegates, and it runs only a few times a second.
      objects = await self.exports.ObjectDetector.createFromOptions(fileset, {
        baseOptions: { modelAssetBuffer: new Uint8Array(data.model), delegate: 'CPU' },
        runningMode: 'VIDEO', scoreThreshold: 0.35, maxResults: 8, categoryAllowlist: data.labels,
      });
      self.postMessage({ type: 'objects-ready', id: data.id });
    } catch (error) {
      self.postMessage({ type: 'objects-error', id: data.id, message: String(error?.message || error) });
    }
    return;
  }
  if (data.type === 'detect-objects') {
    const { bitmap, id } = data;
    try {
      const time = Math.max(Math.round(data.timestamp), lastObjectTime + 1);
      lastObjectTime = time;
      const found = objects.detectForVideo(bitmap, time);
      const detections = (found.detections || []).map(({ categories, boundingBox: b }) => ({
        label: categories?.[0]?.categoryName || '', score: categories?.[0]?.score || 0,
        box: { x: b.originX / bitmap.width, y: b.originY / bitmap.height, w: b.width / bitmap.width, h: b.height / bitmap.height },
      })).filter(({ label }) => label);
      self.postMessage({ type: 'result', id, result: detections });
    } catch (error) {
      self.postMessage({ type: 'detect-error', id, message: String(error?.message || error) });
    } finally {
      bitmap.close();
    }
    return;
  }
  if (data.type === 'init-segmenter') {
    try {
      const make = (delegate) => self.exports.ImageSegmenter.createFromOptions(fileset, {
        baseOptions: { modelAssetBuffer: new Uint8Array(data.model), delegate },
        runningMode: 'VIDEO', outputConfidenceMasks: true, outputCategoryMask: false,
      });
      try { segmenter = await make('GPU'); } catch { segmenter = await make('CPU'); }
      self.postMessage({ type: 'objects-ready', id: data.id });
    } catch (error) {
      self.postMessage({ type: 'objects-error', id: data.id, message: String(error?.message || error) });
    }
    return;
  }
  if (data.type === 'segment') {
    const { bitmap, id } = data;
    try {
      const time = Math.max(Math.round(data.timestamp), lastSegmentTime + 1);
      lastSegmentTime = time;
      const result = segmenter.segmentForVideo(bitmap, time);
      const confidence = result.confidenceMasks[0];
      const values = confidence.getAsFloat32Array();
      const mask = new Uint8Array(values.length);
      for (let i = 0; i < values.length; i++) mask[i] = values[i] * 255;
      const out = { mask, width: confidence.width, height: confidence.height };
      result.close?.();
      self.postMessage({ type: 'result', id, result: out }, [mask.buffer]);
    } catch (error) {
      self.postMessage({ type: 'detect-error', id, message: String(error?.message || error) });
    } finally {
      bitmap.close();
    }
    return;
  }
  if (data.type === 'close') { face?.close(); pose?.close(); objects?.close(); segmenter?.close(); self.close(); }
};
