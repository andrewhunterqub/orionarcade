import { scenes, analyseLight, lightAdvice, desiredZoom, exposureTarget, faceAdvice, quantize, guidanceSteps, guidanceObservation } from './coaching.js';
import { loadSceneClassifier, chooseScene, stabilizeScene, frameBounds } from './scene-detection.js';
import { resources, sceneResources } from './resources.js';

const $ = (id) => document.getElementById(id);
const video = $('preview');
const canvas = document.createElement('canvas');
canvas.width = 160;
canvas.height = 120;
const context = canvas.getContext('2d', { willReadFrequently: true });
let stream, track, capabilities = {}, timer, busy = false, starting = false;
let photoUrl, lastAdjustment = 0, detector, session = 0;
let cameraChosen = false;
let manualZoom = false, lastZoomAdjustment = 0;
let steps = [], stepIndex = 0, stepMatches = 0, guidanceGeneration = 0;
const unsupportedControls = new Set();
let currentScene = 'food', classifier, loadingClassifier = false, detectionTimer;
let detectionGeneration = 0, detectionBusy = false, detectionCandidate = { scene: null, count: 0 };
const detectionCanvas = document.createElement('canvas');
detectionCanvas.width = 224;
detectionCanvas.height = 224;

try {
  if ('FaceDetector' in window) detector = new window.FaceDetector({ fastMode: true, maxDetectedFaces: 12 });
} catch { /* Optional browser API; lighting coaching still works. */ }

function status(message) { $('status').textContent = message; }
function immersiveActive() {
  return document.fullscreenElement === $('camera-panel') || $('camera-panel').classList.contains('immersive');
}
function updateFullscreenControl() {
  const active = immersiveActive();
  $('fullscreen').textContent = active ? 'Exit full screen' : 'Full screen';
  $('fullscreen').setAttribute('aria-pressed', String(active));
  document.body.classList.toggle('immersive-active', active && document.fullscreenElement !== $('camera-panel'));
}
function useImmersiveFallback() {
  $('camera-panel').classList.add('immersive');
  updateFullscreenControl();
  status('Immersive camera view is active. Tap Exit full screen or press Escape to return.');
}
function list(id, items) {
  $(id).replaceChildren(...items.map((text) => {
    const item = document.createElement('li');
    item.textContent = text;
    return item;
  }));
}
function supportsRange(name) {
  const range = capabilities[name];
  return range && Number.isFinite(range.min) && Number.isFinite(range.max) && range.max > range.min;
}
function updateZoom() {
  const value = track?.getSettings().zoom;
  if (Number.isFinite(value)) {
    $('zoom').value = value;
    $('zoom-value').textContent = `${Number(value.toFixed(1))}×`;
  } else $('zoom-value').textContent = '—';
}
function showArrow(direction) {
  const arrow = $('guidance-arrow');
  const symbols = { left: '←', right: '→', up: '↑', down: '↓' };
  arrow.textContent = symbols[direction] || '';
  arrow.hidden = !direction || !$('show-arrows').checked;
}
function renderGuidance() {
  $('guidance-steps').replaceChildren(...steps.slice(0, stepIndex + 1).map((step) => {
    const item = document.createElement('li');
    item.className = step.result || '';
    item.textContent = `${step.result === 'complete' ? '✓' : step.result === 'skipped' ? '–' : '○'} ${step.text}${step.result === 'skipped' ? ' (skipped)' : ''}`;
    return item;
  }));
  const finished = stepIndex >= steps.length;
  $('tip-done').disabled = $('tip-skip').disabled = finished;
  $('tip-undo').disabled = stepIndex === 0;
  $('guidance-progress').textContent = finished ? `${steps.length} of ${steps.length} reviewed` : `Step ${stepIndex + 1} of ${steps.length}`;
  $('guidance-progress-bar').max = steps.length;
  $('guidance-progress-bar').value = stepIndex;
  $('prompt-kind').textContent = finished ? 'READY WHEN YOU ARE' :
    steps[stepIndex].id === 'manual' ? 'TRY THIS' : 'LIVE CHECK';
  $('current-prompt').textContent = finished ? 'Suggestions reviewed. Take your photo whenever you are ready.' : steps[stepIndex].text;
  updateGuidanceStatus();
}
function updateGuidanceStatus() {
  const finished = stepIndex >= steps.length;
  $('guidance-status').textContent = finished ? 'All suggestions reviewed.' :
    steps[stepIndex].id === 'faces' && !detector ?
      'Face detection is unavailable. You can check this yourself or skip it.' :
      steps[stepIndex].id === 'manual' ? 'Check this suggestion yourself, or skip it.' :
        'Live checks are estimates; you can also mark this done or skip it.';
}
function resetGuidance() {
  guidanceGeneration++;
  steps = [...guidanceSteps(currentScene), ...scenes[currentScene].tips.map((text) => ({ id: 'manual', text }))];
  stepIndex = stepMatches = 0;
  showArrow();
  renderGuidance();
}
function advanceGuidance(result) {
  if (stepIndex >= steps.length) return;
  guidanceGeneration++;
  steps[stepIndex++].result = result;
  stepMatches = 0;
  showArrow();
  renderGuidance();
}
function showScene() {
  const scene = scenes[currentScene];
  $('active-scene').textContent = `${$('scene').value === 'auto' ? 'Current guide' : 'Manual guide'}: ${$('scene').querySelector(`option[value="${currentScene}"]`).textContent}`;
  $('scene-tip').textContent = scene.frame;
  $('live-tip').textContent = scene.frame;
  $('subject-guide').className = `subject-guide ${scene.guide}`;
  $('subject-guide').hidden = scene.guide === 'none';
  manualZoom = false;
  resetGuidance();
  $('scene-resources').replaceChildren(...sceneResources[currentScene].map((key) => {
    const item = document.createElement('li');
    const link = document.createElement('a');
    link.textContent = `${resources[key].label} (${resources[key].unverified ? 'reading-list only; unverified' : 'indexed excerpts reviewed'})`;
    link.href = resources[key].url;
    link.target = '_blank';
    link.rel = 'noopener noreferrer';
    item.append(link);
    return item;
  }));
}
function releaseCamera() {
  session++;
  resetDetection();
  clearTimeout(timer);
  stream?.getTracks().forEach((item) => item.stop());
  stream = track = undefined;
  video.srcObject = null;
  capabilities = {};
  $('capture').disabled = $('stop').disabled = $('zoom').disabled = $('camera').disabled = true;
  $('welcome').hidden = false;
  $('camera-badge').textContent = 'CAMERA OFF';
  $('zoom-value').textContent = '—';
  $('face-status').textContent = '';
  resetGuidance();
  list('feedback', ['Open your camera for live lighting feedback.']);
}
async function applyControl(name, value, activeTrack = track) {
  if (!activeTrack || unsupportedControls.has(name)) return false;
  try {
    await activeTrack.applyConstraints({ advanced: [{ [name]: value }] });
    return true;
  } catch {
    if (activeTrack === track) {
      unsupportedControls.add(name);
      $('adjustments').textContent = `This browser rejected ${name}. Other supported controls remain available.`;
    }
    return false;
  }
}
async function configureCamera() {
  const activeTrack = track;
  if (!$('auto').checked || !activeTrack) return;
  for (const name of ['focusMode', 'whiteBalanceMode', 'exposureMode']) {
    if (capabilities[name]?.includes('continuous')) await applyControl(name, 'continuous', activeTrack);
    if (activeTrack !== track || !$('auto').checked) return;
  }
  if (supportsRange('zoom')) {
    await applyControl('zoom', desiredZoom(currentScene, capabilities.zoom), activeTrack);
    if (activeTrack === track) updateZoom();
  }
}
async function discoverCameras() {
  const devices = await navigator.mediaDevices.enumerateDevices();
  const cameras = devices.filter((device) => device.kind === 'videoinput');
  $('camera').replaceChildren(...cameras.map((device, index) => {
    const option = document.createElement('option');
    option.value = device.deviceId;
    option.textContent = device.label || `Camera ${index + 1}`;
    return option;
  }));
  $('camera').value = track?.getSettings().deviceId || '';
  $('camera').disabled = !track || !cameras.length;
}
async function startCamera(deviceId) {
  if (starting) return;
  if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
    status('Camera access is unavailable. Open this site in a supported browser over HTTPS (or localhost).');
    return;
  }
  starting = true;
  releaseCamera();
  const request = session;
  $('start').disabled = true;
  $('scene').disabled = true;
  status('Requesting camera access…');
  try {
    const nextStream = await navigator.mediaDevices.getUserMedia({
      audio: false,
      video: {
        ...(deviceId ? { deviceId: { exact: deviceId } } : { facingMode: { ideal: scenes[currentScene].facing } }),
        width: { ideal: 1920 }, height: { ideal: 1440 },
      },
    });
    if (request !== session) {
      nextStream.getTracks().forEach((item) => item.stop());
      return;
    }
    stream = nextStream;
    track = stream.getVideoTracks()[0];
    const activeTrack = track;
    capabilities = track.getCapabilities?.() || {};
    unsupportedControls.clear();
    video.srcObject = stream;
    await video.play();
    if (request !== session) return;
    const settings = track.getSettings();
    video.classList.toggle('mirror', settings.facingMode === 'user');
    $('viewfinder').style.aspectRatio = `${video.videoWidth} / ${video.videoHeight}`;
    $('preview-stage').style.setProperty('--preview-ratio', video.videoWidth / video.videoHeight);
    $('welcome').hidden = true;
    $('capture').disabled = $('stop').disabled = false;
    $('camera-badge').textContent = 'LIVE · ON DEVICE';
    const controls = ['zoom', 'exposureCompensation', 'focusMode', 'whiteBalanceMode', 'pointsOfInterest']
      .filter((name) => name in capabilities);
    $('capabilities').textContent = `${track.label || 'Camera'} · ${settings.width || video.videoWidth} × ${settings.height || video.videoHeight}. Exposed controls: ${controls.join(', ') || 'browser-managed only'}.`;
    $('adjustments').textContent = 'Automatic assistance uses exposed controls only. Camera labels identify lenses; zoom may be digital. Manual camera and zoom choices override scene defaults until you change the scene.';
    $('zoom').disabled = !supportsRange('zoom');
    if (supportsRange('zoom')) {
      Object.assign($('zoom'), { min: capabilities.zoom.min, max: capabilities.zoom.max, step: capabilities.zoom.step || .1 });
    }
    updateZoom();
    await configureCamera();
    if (request !== session) return;
    try { await discoverCameras(); } catch { status('Camera is active; camera listing is unavailable.'); }
    if (request !== session) return;
    activeTrack.addEventListener('ended', () => {
      if (track === activeTrack) { releaseCamera(); status('Camera disconnected. Open the camera to reconnect.'); }
    });
    status('Camera ready. Choose a scene, follow the guide, and take your photo.');
    lastAdjustment = 0;
    analyseFrame(request);
    scheduleDetection();
  } catch (error) {
    if (request !== session) return;
    releaseCamera();
    const messages = {
      NotAllowedError: 'Camera permission was denied. Allow camera access in your browser’s site settings, then try again.',
      NotFoundError: 'No camera was found. Connect a camera or try another device.',
      NotReadableError: 'The camera is busy or unavailable. Close other camera apps and try again.',
      OverconstrainedError: 'That camera is no longer available. Open the camera again or choose another device.',
    };
    status(messages[error.name] || 'Unable to start the camera. Try reopening this page in your device’s main browser.');
  } finally {
    starting = false;
    $('start').disabled = false;
    $('scene').disabled = false;
  }
}
async function analyseFrame(request) {
  if (request !== session || !track) return;
  if (busy) { timer = setTimeout(() => analyseFrame(request), 750); return; }
  busy = true;
  const activeTrack = track;
  const scene = currentScene, generation = guidanceGeneration;
  try {
    if (video.readyState >= 2 && context) {
      context.drawImage(video, 0, 0, canvas.width, canvas.height);
      const light = analyseLight(context.getImageData(0, 0, canvas.width, canvas.height).data);
      list('feedback', lightAdvice(light, scene));
      let faces;
      if (detector && scenes[scene].faceFraming !== false) {
        try {
          faces = await detector.detect(canvas);
          if (request !== session || generation !== guidanceGeneration) return;
          $('live-tip').textContent = faceAdvice(faces, canvas.width, canvas.height, scene);
          $('face-status').textContent = 'Native face framing active. No identity recognition or image uploads.';
        } catch {
          if (request !== session || generation !== guidanceGeneration) return;
          detector = undefined;
          $('face-status').textContent = 'Face detection unavailable; use the scene guide.';
          updateGuidanceStatus();
        }
      } else {
        $('face-status').textContent = scenes[scene].faceFraming === false ?
          'Use the scene guide; human face framing is disabled for this photo type.' :
          'Face detection unavailable; framing and pose tips are scene guides, not detected poses.';
      }
      if (generation !== guidanceGeneration) return;
      const step = steps[stepIndex];
      if (step && step.id !== 'manual') {
        const observation = guidanceObservation(step.id, light, faces, canvas.width, canvas.height, scene, video.classList.contains('mirror'));
        showArrow(observation.arrow);
        if (observation.arrow) $('guidance-status').textContent = `Move the detected face ${observation.arrow} in the preview, or step back.`;
        else updateGuidanceStatus();
        stepMatches = observation.complete ? stepMatches + 1 : 0;
        if (stepMatches >= 2) advanceGuidance('complete');
        if (step.id === 'faces' && observation.arrow && $('auto').checked && !manualZoom &&
            supportsRange('zoom') && Date.now() - lastZoomAdjustment > 4000) {
          const zoom = activeTrack.getSettings().zoom;
          if (Number.isFinite(zoom) && zoom > capabilities.zoom.min) {
            lastZoomAdjustment = Date.now();
            await applyControl('zoom', quantize(zoom - (capabilities.zoom.step || .1), capabilities.zoom), activeTrack);
            if (request !== session || generation !== guidanceGeneration) return;
            updateZoom();
          }
        }
      }
      if ($('auto').checked && light && supportsRange('exposureCompensation') && Date.now() - lastAdjustment > 4000) {
        lastAdjustment = Date.now();
        await applyControl('exposureCompensation', exposureTarget(light, capabilities.exposureCompensation, currentScene), activeTrack);
      }
    }
  } catch {
    if (request === session) list('feedback', ['Live analysis is unavailable. Scene guidance and photo capture are still available.']);
  } finally {
    busy = false;
    if (request === session) timer = setTimeout(() => analyseFrame(request), 1000);
  }
}

function resetDetection() {
  detectionGeneration++;
  clearTimeout(detectionTimer);
  detectionCandidate = { scene: null, count: 0 };
}
function scheduleDetection() {
  clearTimeout(detectionTimer);
  if (classifier && track && $('scene').value === 'auto') {
    const generation = detectionGeneration;
    detectionTimer = setTimeout(() => detectScene(generation), 1500);
  }
}
async function detectScene(generation) {
  if (generation !== detectionGeneration || !track || $('scene').value !== 'auto') return;
  if (detectionBusy || video.readyState < 2) { scheduleDetection(); return; }
  detectionBusy = true;
  try {
    const detectionContext = detectionCanvas.getContext('2d');
    const bounds = frameBounds(video.videoWidth, video.videoHeight);
    detectionContext.fillStyle = '#808080';
    detectionContext.fillRect(0, 0, 224, 224);
    detectionContext.drawImage(video, bounds.x, bounds.y, bounds.width, bounds.height);
    const results = await classifier(detectionCanvas);
    if (generation !== detectionGeneration || !track || $('scene').value !== 'auto') return;
    const scene = chooseScene(results, track.getSettings().facingMode);
    detectionCandidate = stabilizeScene(detectionCandidate, scene);
    if (detectionCandidate.count >= 2) {
      if (currentScene !== scene) {
        currentScene = scene;
        lastAdjustment = 0;
        showScene();
        await configureCamera();
      }
      if (generation !== detectionGeneration || $('scene').value !== 'auto') return;
      $('detection-status').textContent = 'Automatic photo type active. Estimates can be wrong; choose a photo type above to override. Automatic detection never switches cameras.';
    } else {
      $('detection-status').textContent = scene ?
        'Confirming photo type across frames… The current guide stays active until confirmed.' :
        'Photo type uncertain. Keeping the current guide; choose a type manually if needed.';
    }
  } catch {
    if (generation === detectionGeneration) {
      $('detection-status').textContent = 'Automatic detection failed on this device. Select a photo type manually or enable automatic detection to retry.';
      return;
    }
  } finally {
    detectionBusy = false;
  }
  if (generation === detectionGeneration && track && $('scene').value === 'auto') {
    detectionTimer = setTimeout(() => detectScene(generation), detectionCandidate.count === 1 ? 1500 : 8000);
  }
}
async function enableDetection() {
  if (loadingClassifier) return;
  resetDetection();
  $('scene').value = 'auto';
  showScene();
  if (!classifier) {
    loadingClassifier = true;
    $('enable-detection').disabled = true;
    $('detection-status').textContent = 'Downloading the on-device model and runtime. This may take several minutes; manual photo types remain available.';
    try {
      classifier = await loadSceneClassifier((progress) => {
        if ($('scene').value === 'auto' && progress.status === 'progress') {
          $('detection-status').textContent = `Downloading model files: ${Math.round(progress.progress || 0)}% of current file. Images stay on-device.`;
        }
      });
    } catch {
      if ($('scene').value === 'auto') $('detection-status').textContent = 'Model download failed or this device cannot run it. Choose a manual photo type, or retry on a suitable connection.';
      return;
    } finally {
      loadingClassifier = false;
      $('enable-detection').disabled = false;
    }
  }
  if ($('scene').value !== 'auto') return;
  $('detection-status').textContent = track ? 'Model ready. Checking photo type…' : 'Model ready. Open the camera to detect the photo type.';
  scheduleDetection();
}
$('enable-detection').addEventListener('click', enableDetection);
$('start').addEventListener('click', () => { cameraChosen = false; startCamera(); });
$('stop').addEventListener('click', () => { releaseCamera(); status('Camera stopped. Your photos stay on this device.'); });
$('camera').addEventListener('change', () => { cameraChosen = true; startCamera($('camera').value); });
$('scene').addEventListener('change', async () => {
  resetDetection();
  if ($('scene').value === 'auto') { await enableDetection(); return; }
  currentScene = $('scene').value;
  $('detection-status').textContent = 'Manual override active. Automatic photo-type detection is paused.';
  showScene();
  if (!track || !$('auto').checked) return;
  const facing = track.getSettings().facingMode;
  if (!cameraChosen && facing !== scenes[currentScene].facing) await startCamera();
  else await configureCamera();
});
$('auto').addEventListener('change', () => {
  if ($('auto').checked) configureCamera();
  else $('adjustments').textContent = 'Automatic assistance off. The last settings are retained; your camera may still use its own autofocus and auto-exposure.';
});
$('show-grid').addEventListener('change', () => { $('grid').hidden = !$('show-grid').checked; });
$('show-arrows').addEventListener('change', () => {
  $('guidance-arrow').hidden = !$('show-arrows').checked || !$('guidance-arrow').textContent;
});
$('tip-done').addEventListener('click', () => advanceGuidance('complete'));
$('tip-skip').addEventListener('click', () => advanceGuidance('skipped'));
$('tip-undo').addEventListener('click', () => {
  if (!stepIndex) return;
  guidanceGeneration++;
  delete steps[--stepIndex].result;
  stepMatches = 0;
  showArrow();
  renderGuidance();
});
$('tips-restart').addEventListener('click', resetGuidance);
$('fullscreen').addEventListener('click', async () => {
  const panel = $('camera-panel');
  try {
    if (panel.classList.contains('immersive')) {
      panel.classList.remove('immersive');
      updateFullscreenControl();
      status('Camera view returned to the page.');
    } else if (document.fullscreenElement === panel) {
      await document.exitFullscreen();
    } else if (panel.requestFullscreen) {
      await panel.requestFullscreen();
      if (document.fullscreenElement !== panel) useImmersiveFallback();
    } else useImmersiveFallback();
  } catch {
    useImmersiveFallback();
  }
});
document.addEventListener('fullscreenchange', () => {
  if (document.fullscreenElement !== $('camera-panel')) $('camera-panel').classList.remove('immersive');
  updateFullscreenControl();
});
document.addEventListener('keydown', (event) => {
  if (event.key === 'Escape' && $('camera-panel').classList.contains('immersive')) {
    $('camera-panel').classList.remove('immersive');
    updateFullscreenControl();
    status('Camera view returned to the page.');
  }
});
$('zoom').addEventListener('change', async () => {
  manualZoom = true;
  if (await applyControl('zoom', Number($('zoom').value))) updateZoom();
});
video.addEventListener('click', async (event) => {
  if (!track) return;
  if (!capabilities.pointsOfInterest) {
    status('Tap-to-focus is not exposed by this browser. The camera manages focus automatically.');
    return;
  }
  const rect = video.getBoundingClientRect();
  let x = (event.clientX - rect.left) / rect.width;
  const y = (event.clientY - rect.top) / rect.height;
  if (video.classList.contains('mirror')) x = 1 - x;
  const ok = await applyControl('pointsOfInterest', [{ x, y }]);
  status(ok ? 'Focus point requested. Your device decides how to apply it.' : 'This camera did not accept a focus point.');
});
$('capture').addEventListener('click', () => {
  if (!track || video.readyState < 2) return;
  const capture = document.createElement('canvas');
  capture.width = video.videoWidth;
  capture.height = video.videoHeight;
  capture.getContext('2d').drawImage(video, 0, 0);
  capture.toBlob((blob) => {
    if (!blob) { status('Unable to capture this frame. Please try again.'); return; }
    if (photoUrl) URL.revokeObjectURL(photoUrl);
    photoUrl = URL.createObjectURL(blob);
    $('photo').src = $('download').href = photoUrl;
    $('download').download = `camposure-${new Date().toISOString().replaceAll(':', '-')}.jpg`;
    $('photo').hidden = $('download').hidden = false;
    status('Photo ready. Tap Save photo to keep it (or open it and use Save Image on mobile). Selfies are saved unmirrored, without guides.');
  }, 'image/jpeg', .95);
});
document.addEventListener('visibilitychange', () => {
  if (document.hidden && (stream || starting)) {
    releaseCamera();
    status('Camera paused for privacy. Tap Open camera to resume.');
  }
});
window.addEventListener('pagehide', (event) => {
  releaseCamera();
  if (photoUrl && !event.persisted) URL.revokeObjectURL(photoUrl);
});
navigator.mediaDevices?.addEventListener?.('devicechange', () => {
  if (track) discoverCameras().catch(() => status('Camera list could not be refreshed.'));
});
async function showDevice() {
  let model = '';
  try {
    const details = await navigator.userAgentData?.getHighEntropyValues(['model']);
    model = details?.model || '';
  } catch { /* Device model is optional and may be restricted for privacy. */ }
  const ua = navigator.userAgent;
  const family = /iPad/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1) ? 'iPad' :
    /iPhone/.test(ua) ? 'iPhone' : /Android/.test(ua) ? 'Android device' : 'Browser device';
  $('device').textContent = `${model || family} · ${model ? 'reported model' : 'exact model not exposed by this browser'}.`;
}
showScene();
showDevice();
