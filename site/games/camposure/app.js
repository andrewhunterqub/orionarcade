import { scenes, analyseLight, quantize } from './coaching.js';
import { blurBackground } from './bokeh.js';
import { createBlurPreview } from './blurpreview.js';
import { findHorizon } from './horizon.js';
import { createSounds } from './sounds.js';
import { straighten, straightenAngle, straightenPoint } from './straighten.js';
import { SHOT_LISTS, shotsFor, summariseShot } from './shotlist.js';
import { nextPrompt } from './prompts.js';
import { lightScore, createLightFinder } from './lightfinder.js';
import { phoneGuidance } from './guidance.js';
import { findEdgeShadow } from './shadow.js';
import { flatteringChecklist } from './flattering.js';
import { reviewShot } from './review.js';
import { toLuma, backgroundClutter, headMerger } from './background.js';
import { createStack, blockMeans, blockDifference, nightGain } from './stack.js';
import { loadVision, loadVisionWorker, loadObjects, loadSegmenter, PET_LABELS, FOOD_LABELS } from './vision.js';
import { buildPeople, toFrame, cropRect, faceLight, mainSubject, P } from './analysis.js';
import { assess, createDirector, profiles, arrowSymbol, WHY, positionName, secondDirection } from './director.js';
import { createOverlay } from './overlay.js';
import { createSensors } from './sensors.js';
import { createPhotoStore } from './photos.js';
import { createGallery } from './gallery.js';
import { sharpness, toGray, bestShot } from './shots.js';
import { posesFor, matchPose, poseSkeleton, anchorFor, poseIcon, POSES, suggestPose } from './poses.js';
import { resources, sceneResources } from './resources.js';
import { loadSceneClassifier, chooseScene, stabilizeScene, frameBounds } from './scene-detection.js';

export const VERSION = '2.4.0';
// Recent warnings, for the diagnostics panel.
const recentErrors = [];
const warn = console.warn.bind(console);
console.warn = (...args) => { recentErrors.push(`${new Date().toLocaleTimeString()} ${args.map(String).join(' ').slice(0, 160)}`); recentErrors.splice(0, recentErrors.length - 5); warn(...args); };
const $ = (id) => document.getElementById(id);
const app = $('app'), video = $('preview'), stage = $('stage'), frameEl = $('frame');

// ---------- Settings ----------
const defaults = {
  mode: 'auto', facing: 'environment', aspect: 'full', timer: 0, autoCapture: false, handTrigger: true, blinkGuard: true,
  voice: false, haptics: true, showSkeleton: true, showLevel: true, mirrorSave: false, keepPhotos: false,
  cameraAssist: true, quality: 'lite', smartScenes: false, burst: true, portraitBlur: false, fullscreenStart: true, screenFlash: true, smileShutter: false, sounds: true, selfDirected: false, rearSelfie: false, gridType: 'thirds', nightMode: true, zebra: false, autoStraighten: true, timerSeries: true, trackingWorker: true, fullRes: false, motionArrows: true, autoPose: true,
};
const settings = { ...defaults };
try { Object.assign(settings, JSON.parse(localStorage.getItem('camposure.settings') || '{}')); } catch { /* storage unavailable */ }
if ('showGrid' in settings) {
  // Older versions stored an on/off grid; it became a grid type.
  if (settings.showGrid === false && settings.gridType === 'thirds') settings.gridType = 'off';
  delete settings.showGrid;
  try { localStorage.setItem('camposure.settings', JSON.stringify(settings)); } catch { /* ignore */ }
}
// Links and app shortcuts can pick a mode: ?mode=selfie
{
  const requested = new URLSearchParams(location.search).get('mode');
  if (requested === 'backselfie') {
    // Selfie with the better back camera, talked through by voice.
    Object.assign(settings, { mode: 'selfie', facing: 'environment', rearSelfie: true, selfDirected: false, voice: true });
  } else if (['auto', 'portrait', 'outfit', 'group', 'selfie', 'food', 'scenery', 'pet', 'concert'].includes(requested)) {
    settings.mode = requested;
    if (requested === 'selfie') { settings.facing = 'user'; settings.rearSelfie = false; }
    else if (['outfit', 'food', 'scenery', 'pet', 'concert'].includes(requested)) settings.facing = 'environment';
  }
}
const save = () => { try { localStorage.setItem('camposure.settings', JSON.stringify(settings)); } catch { /* ignore */ } };

export const MODES = [
  { id: 'auto', label: 'Auto' }, { id: 'portrait', label: 'Portrait' }, { id: 'outfit', label: 'Full body' },
  { id: 'group', label: 'Group' }, { id: 'selfie', label: 'Selfie' }, { id: 'food', label: 'Food' },
  { id: 'scenery', label: 'Scenery' }, { id: 'pet', label: 'Pet' }, { id: 'concert', label: 'Concert' },
];
const SCENE_NAMES = { portrait: 'Portrait', outfit: 'Full body', group: 'Group', groupSelfie: 'Group selfie', selfie: 'Selfie', food: 'Food', scenery: 'Scenery', pet: 'Pet', concert: 'Concert' };

// ---------- Runtime state ----------
let cameraGeneration = 0, pendingStart = null, resumeState = null;
let stream = null, track = null, capabilities = {}, cameraStarting = false, wakeLock = null, resumeOnVisible = false;
let vision = null, visionLoading = null, visionFailed = false;
let crop = { x: 0, y: 0, w: 1, h: 1 }, frameAspect = 0.75;
let lastAnalysis = null, lastView = null, lastRun = 0, interval = 80, loopHandle = 0, running = false;
let autoScene = 'portrait', autoCandidate = { scene: null, since: 0 };
let readySince = 0, lastCapture = 0, countdownTimer = null, handSince = 0, lastSpoken = { id: null, at: 0 }, lastPraise = 0, lastReady = false;
let classifier = null, classifierLoading = false, clipCandidate = { scene: null, count: 0 }, clipScene = null, clipBusy = false, lastClip = 0;
let lastAssist = 0, exposureBias = 0, lastPoi = null, manualExposure = false, torchOn = false;
let overlayState = null;
// Live blur preview: renderer, worker segmenter, latest mask.
let blurPreview = null, liveSegmenter = null, liveSegmenterLoading = null, livePreviewFailed = false, segmentBusy = false, lastSegment = 0, maskReady = false, maskAt = 0, segmentErrors = 0;
// Automatic pose suggestions: which pose was suggested, which were used, and whether the user turned them off for this mode.
let suggestedPose = null, usedSuggestions = [], suggestionsDismissed = false, framedSince = 0, suggestionsPausedUntil = 0;
let gallery = null, lightFinder = null, finderView = null;
const shotsDone = new Map(); // scene -> Set of shot ids taken this session
let lastLevelRoll = null;
let trayTimer = 0, lastChime = 0, focusLocked = false, handsDown = true;
let activePose = null, poseMatches = [], poseMatchedAt = 0, capturing = false;
// The next shot to try (after a capture), and the second direction shown under the main cue.
let nextIdea = null, secondCue = { id: null, at: 0 }, lastReview = null, presence = { seen: false, since: 0, said: 0 };
let segmenter = null, segmenterLoading = null;
let objectModel = null, objectLoading = null, objects = [], lastObjectRun = 0;
let workerBusy = false, lastPeopleAt = 0, analysedFrames = 0;
// Battery: track at ~15 fps while people are in view, ~5 fps after 5 s without anyone.
const trackingGap = (now) => (now - lastPeopleAt > 5000 ? 200 : 66);
let detectCost = 0, tickCount = 0, cachedRaw = { faces: [], poses: [] }, detectErrors = 0;
const director = createDirector();
const overlay = createOverlay($('overlay'));
const sensors = createSensors();
const sounds = createSounds();
const store = createPhotoStore();
const lightCanvas = document.createElement('canvas');
lightCanvas.width = 64; lightCanvas.height = 64;
const lightContext = lightCanvas.getContext('2d', { willReadFrequently: true });
// Background checks: a 128-px grey copy of the frame, twice a second, for one-person scenes.
const backdropCanvas = document.createElement('canvas');
const backdropContext = backdropCanvas.getContext('2d', { willReadFrequently: true });
let backdrop = { clutter: null, mergerSeen: 0, at: 0 };
let lightData = null, lastLight = 0, frameLight = null, horizon = null, horizonSeen = 0, shadow = null, shadowSeen = 0;

// Laptop and desktop webcams report no facing mode but face the user.
const coarse = matchMedia('(pointer: coarse)').matches || /Android|iPhone|iPad/.test(navigator.userAgent);
let currentFacing = settings.facing;
const isFront = () => currentFacing === 'user';
// A selfie with the back camera, phone in hand, screen facing away: directions are spoken.
const rearSelfie = () => settings.rearSelfie && !settings.selfDirected && !isFront();

function scene() {
  let mode = settings.mode === 'auto' ? autoScene : settings.mode;
  if (isFront()) mode = mode === 'portrait' || mode === 'outfit' ? 'selfie' : mode === 'group' ? 'groupSelfie' : mode;
  else if (rearSelfie()) mode = mode === 'portrait' || mode === 'outfit' ? 'selfie' : mode === 'group' ? 'groupSelfie' : mode;
  else mode = mode === 'selfie' ? 'portrait' : mode === 'groupSelfie' ? 'group' : mode;
  return mode;
}

// ---------- Small UI helpers ----------
let toastTimer;
function toast(message, ms = 2600, action = null) {
  const element = $('toast');
  element.textContent = message;
  if (action) {
    // An optional action button, e.g. Undo.
    const button = Object.assign(document.createElement('button'), { className: 'toast-action', textContent: action.label });
    button.addEventListener('click', () => { action.run(); clearTimeout(toastTimer); element.hidden = true; try { element.hidePopover?.(); } catch { /* ignore */ } app.classList.remove('toasting'); });
    element.append(' ', button);
  }
  element.hidden = false;
  // An open sheet makes everything outside it inert, so the toast moves inside it (to stay tappable).
  const host = document.querySelector('dialog[open]') || app;
  if (element.parentElement !== host) host.append(element);
  // Show above open sheets too: a popover joins the top layer after (so above) any open dialog.
  if (element.showPopover) { try { if (element.matches(':popover-open')) element.hidePopover(); element.showPopover(); } catch { /* not supported */ } }
  app.classList.add('toasting'); // The pose badge steps aside while a toast shows.
  clearTimeout(toastTimer);
  toastTimer = setTimeout(() => {
    element.hidden = true;
    try { element.hidePopover?.(); } catch { /* not open */ }
    app.classList.remove('toasting');
  }, ms);
}
function vibrate(pattern) { if (settings.haptics) navigator.vibrate?.(pattern); }
function speak(text, { force = false } = {}) {
  if (!settings.voice || !('speechSynthesis' in window)) return;
  if (!force && speechSynthesis.speaking) return;
  const utterance = new SpeechSynthesisUtterance(text.replace(/\s*\(.*?\)/g, ''));
  utterance.rate = 1.05;
  speechSynthesis.cancel();
  speechSynthesis.speak(utterance);
}
function setPressed(id, value) { $(id).setAttribute('aria-pressed', String(Boolean(value))); }

// ---------- Layout ----------
function parseAspect(value, landscape) {
  if (value === 'full' || !value) return null;
  const [a, b] = value.split(':').map(Number);
  return landscape ? b / a : a / b;
}
function layout() {
  const width = stage.clientWidth, height = stage.clientHeight;
  const landscape = width > height;
  const vw = video.videoWidth || (landscape ? 4 : 3), vh = video.videoHeight || (landscape ? 3 : 4);
  const ratio = parseAspect(settings.aspect, vw > vh);
  crop = cropRect(vw, vh, ratio);
  frameAspect = (crop.w * vw) / (crop.h * vh);
  const style = getComputedStyle(document.documentElement);
  const px = (name) => parseFloat(style.getPropertyValue(name)) || 0;
  // Prefer the area between the bars; overlap them only if the frame would otherwise be tiny.
  const reserved = landscape ? { top: 0, bottom: 0, left: 64, right: 112 } : { top: px('--bar') + 8, bottom: px('--controls') + px('--modes'), left: 0, right: 0 };
  const fit = (w, h) => (w / h > frameAspect ? { w: h * frameAspect, h } : { w, h: w / frameAspect });
  const inner = fit(width - reserved.left - reserved.right, height - reserved.top - reserved.bottom - 20);
  const full = fit(width, height);
  const useInner = inner.w * inner.h > full.w * full.h * 0.6;
  const size = useInner ? inner : full;
  frameEl.style.width = `${size.w}px`;
  frameEl.style.height = `${size.h}px`;
  frameEl.style.position = 'absolute';
  const left = useInner ? reserved.left + (width - reserved.left - reserved.right - size.w) / 2 : (width - size.w) / 2;
  const top = useInner ? reserved.top + (height - reserved.top - reserved.bottom - size.h) / 2 : (height - size.h) / 2;
  frameEl.style.left = `${left}px`;
  frameEl.style.top = `${top}px`;
  overlay.resize();
  $('toggle-aspect').textContent = settings.aspect === 'full' ? 'Full' : settings.aspect;
}

// ---------- Modes ----------
function renderModes() {
  $('modes').replaceChildren(...MODES.map(({ id, label }) => {
    const button = document.createElement('button');
    button.dataset.mode = id;
    button.textContent = label;
    button.setAttribute('aria-pressed', String(settings.mode === id));
    if (id === 'auto') {
      const sub = document.createElement('span');
      sub.className = 'auto-label';
      sub.id = 'auto-label';
      button.append(sub);
    }
    button.addEventListener('click', () => selectMode(id));
    return button;
  }));
  updateAutoLabel();
  requestAnimationFrame(() => $('modes').querySelector('[aria-pressed="true"]')?.scrollIntoView({ inline: 'center', block: 'center', behavior: 'smooth' }));
}
function updateAutoLabel() {
  const label = $('auto-label');
  if (label) label.textContent = settings.mode === 'auto' && track ? SCENE_NAMES[scene()] : '';
}
async function selectMode(id) {
  if (settings.mode === id || capturing) return;
  settings.mode = id;
  save();
  director.reset();
  if (suggestedPose) { if (activePose === suggestedPose) activePose = null; suggestedPose = null; }
  suggestionsDismissed = false;
  usedSuggestions = [];
  renderModes();
  renderTips();
  renderPoseTray();
  // Selfie needs the front camera; object and full-length modes need the rear one. Others keep the current camera.
  const wantFacing = id === 'selfie' ? (settings.rearSelfie ? 'environment' : 'user') : ['outfit', 'food', 'scenery', 'pet', 'concert'].includes(id) ? 'environment' : null;
  if (wantFacing && wantFacing !== settings.facing && track) {
    settings.facing = wantFacing;
    save();
    await startCamera();
  }
  toast(id === 'auto' ? 'Auto: picks the photo type from what it sees' : `${MODES.find((mode) => mode.id === id).label}: ${scenes[scene()]?.frame || ''}`, 2200);
}

// ---------- Camera ----------
function stopCamera() {
  cameraGeneration++;
  hideBlurPreview();
  lightFinder = null;
  finderView = null;
  lastLevelRoll = null;
  focusLocked = false;
  $('lock-badge').hidden = true;
  cancelCountdown();
  cachedRaw = { faces: [], poses: [] };
  tickCount = 0;
  objects = [];
  stream?.getTracks().forEach((item) => item.stop());
  stream = track = null;
  video.srcObject = null;
  capabilities = {};
  running = false;
  overlayState = null;
  cancelLoop();
  wakeLock?.release?.().catch(() => {});
  wakeLock = null;
  $('shutter').disabled = $('flip').disabled = true;
  overlay.clear();
  $('cue').hidden = true;
}
async function startCamera(deviceId) {
  // A start requested while another is running (e.g. returning to the tab) runs once that one finishes.
  if (cameraStarting) { pendingStart = { deviceId }; return false; }
  if (!window.isSecureContext || !navigator.mediaDevices?.getUserMedia) {
    $('start-status').textContent = 'The camera needs a secure (https) page in a current browser.';
    return false;
  }
  cameraStarting = true;
  stopCamera();
  const generation = ++cameraGeneration;
  const cancelled = () => generation !== cameraGeneration;
  try {
    const constraints = {
      audio: false,
      video: {
        ...(deviceId ? { deviceId: { exact: deviceId } } : { facingMode: { ideal: settings.facing } }),
        width: { ideal: 1920 }, height: { ideal: 1440 }, frameRate: { ideal: 30 },
      },
    };
    const nextStream = await navigator.mediaDevices.getUserMedia(constraints);
    if (cancelled()) { nextStream.getTracks().forEach((item) => item.stop()); return false; }
    stream = nextStream;
    track = stream.getVideoTracks()[0];
    capabilities = track.getCapabilities?.() || {};
    video.srcObject = stream;
    await video.play().catch(() => {});
    if (!video.videoWidth && !cancelled()) {
      await Promise.race([new Promise((resolve) => video.addEventListener('loadedmetadata', resolve, { once: true })), wait(3000)]);
    }
    if (cancelled()) return false;
    if (!video.videoWidth) throw new Error('The camera sent no picture');
    const actual = track.getSettings();
    currentFacing = actual.facingMode || (coarse ? settings.facing : 'user');
    if (actual.facingMode) settings.facing = actual.facingMode;
    video.classList.toggle('mirror', isFront());
    app.dataset.state = 'live';
    $('welcome').hidden = true;
    $('shutter').disabled = false;
    layout();
    setupZoom();
    setupExposure();
    await listCameras();
    if (cancelled() || !track) return false;
    const activeTrack = track;
    activeTrack.addEventListener('ended', () => {
      if (track !== activeTrack) return;
      toast('The camera stopped. Tap the screen to restart.');
      stopCamera();
      app.dataset.state = 'stopped';
    });
    describeCapabilities();
    requestWakeLock();
    director.reset();
    running = true;
    scheduleLoop();
    if (settings.cameraAssist) applyContinuousModes();
    updateAutoLabel();
    renderTips();
    renderPoseTray();
    return true;
  } catch (error) {
    if (cancelled()) return false;
    stopCamera();
    const messages = {
      NotAllowedError: /iPhone|iPad|iPod/.test(navigator.userAgent) ?
        'Camera access is blocked. Tap “aA” in the address bar › Website Settings › Camera › Allow (or Settings › Safari › Camera), then try again.' :
        'Camera access is blocked. Tap the icon next to the web address › Permissions › Camera › Allow, then try again.',
      NotFoundError: 'No camera was found on this device.',
      NotReadableError: 'The camera is in use by another app. Close it and try again.',
      OverconstrainedError: 'That camera is not available. Try again.',
    };
    const message = messages[error?.name] || 'The camera could not start. Try reloading the page.';
    $('start-status').textContent = message;
    $('welcome').hidden = false;
    app.dataset.state = 'idle';
    return false;
  } finally {
    cameraStarting = false;
    if (pendingStart && !document.hidden) {
      const next = pendingStart;
      pendingStart = null;
      setTimeout(() => startCamera(next.deviceId));
    }
  }
}
async function listCameras() {
  try {
    const cameras = (await navigator.mediaDevices.enumerateDevices()).filter((device) => device.kind === 'videoinput');
    const select = $('camera-select');
    select.replaceChildren(...cameras.map((device, index) => {
      const option = document.createElement('option');
      option.value = device.deviceId;
      option.textContent = device.label || `Camera ${index + 1}`;
      return option;
    }));
    select.value = track?.getSettings().deviceId || '';
    $('flip').disabled = cameras.length < 2 && !('facingMode' in capabilities);
  } catch { /* listing is optional */ }
}
function describeCapabilities() {
  const s = track.getSettings();
  const controls = ['zoom', 'focusMode', 'exposureMode', 'exposureCompensation', 'pointsOfInterest', 'whiteBalanceMode', 'torch'].filter((name) => name in capabilities);
  $('capabilities').textContent = `${track.label || 'Camera'}: ${s.width || video.videoWidth}×${s.height || video.videoHeight}. Browser camera controls: ${controls.join(', ') || 'none (the camera manages itself)'}.`;
}
async function applyConstraint(values) {
  if (!track) return false;
  try { await track.applyConstraints({ advanced: [values] }); return true; } catch { return false; }
}
async function applyContinuousModes() {
  for (const name of ['focusMode', 'exposureMode', 'whiteBalanceMode']) {
    if (capabilities[name]?.includes?.('continuous')) await applyConstraint({ [name]: 'continuous' });
  }
}
async function requestWakeLock() {
  try { wakeLock = await navigator.wakeLock?.request('screen'); } catch { /* optional */ }
}

// ---------- Zoom ----------
function zoomRange() {
  const range = capabilities.zoom;
  return range && Number.isFinite(range.min) && Number.isFinite(range.max) && range.max > range.min ? range : null;
}
function setupZoom() {
  const range = zoomRange();
  const pills = $('zoom-pills');
  const slider = $('zoom-range');
  slider.disabled = !range;
  if (!range) { pills.hidden = true; $('zoom-value').textContent = '—'; return; }
  Object.assign(slider, { min: range.min, max: range.max, step: range.step || 0.1 });
  const stops = [...new Set([range.min, 1, 2, 3, 5].filter((value) => value >= range.min && value <= range.max).map((value) => Math.round(value * 10) / 10))].slice(0, 5);
  pills.replaceChildren(...stops.map((value) => {
    const button = document.createElement('button');
    button.textContent = `${value < 1 ? value.toFixed(1).replace(/^0/, '') : value}×`;
    button.dataset.zoom = value;
    button.addEventListener('click', () => setZoom(value));
    return button;
  }));
  pills.hidden = stops.length < 2;
  showZoom();
}
function showZoom() {
  const value = track?.getSettings().zoom;
  if (!Number.isFinite(value)) return;
  $('zoom-range').value = value;
  $('zoom-value').textContent = `${value.toFixed(1)}×`;
  for (const button of $('zoom-pills').children) button.setAttribute('aria-pressed', String(Math.abs(Number(button.dataset.zoom) - value) < 0.05));
}
let zoomPending = false;
async function setZoom(value) {
  const range = zoomRange();
  if (!range || zoomPending) return;
  zoomPending = true;
  await applyConstraint({ zoom: quantize(value, range) });
  zoomPending = false;
  showZoom();
}

// ---------- Exposure and torch ----------
function exposureRange() {
  const range = capabilities.exposureCompensation;
  return range && Number.isFinite(range.min) && Number.isFinite(range.max) && range.max > range.min ? range : null;
}
function setupExposure() {
  const range = exposureRange();
  manualExposure = false;
  exposureBias = 0;
  $('exposure-row').hidden = !range;
  if (range) Object.assign($('exposure-range'), { min: Math.max(range.min, -2), max: Math.min(range.max, 2), step: range.step || 0.1, value: 0 });
  torchOn = false;
  $('toggle-torch').hidden = !capabilities.torch;
  setPressed('toggle-torch', false);
}

// ---------- Tracking ----------
async function ensureVision(delegate = 'GPU', { worker = settings.trackingWorker } = {}) {
  if (vision || visionLoading) return visionLoading;
  visionLoading = (async () => {
    try {
      let shown = -1;
      const onProgress = (fraction) => {
        const percent = Math.floor(fraction * 100);
        if (percent === shown || percent >= 100) return;
        shown = percent;
        toast(`Loading face and body tracking… ${percent}%`, 20000);
      };
      // Prefer a worker (smoother UI); it declines where it can't use the GPU, and the main thread takes over.
      if (worker && delegate === 'GPU') vision = await loadVisionWorker({ quality: settings.quality, onProgress }).catch(() => null);
      vision ??= await loadVision({ quality: settings.quality, delegate, onProgress });
      visionFailed = false;
      detectErrors = 0;
      livePreviewFailed = false; segmentErrors = 0;
      toast(delegate === 'CPU' ? 'Tracking ready (compatibility mode)' : 'Face and body tracking ready', 1600);
    } catch (error) {
      console.warn('Tracking unavailable', error);
      visionFailed = true;
      toast('Tracking could not load (offline or unsupported). Light and level guidance still work.', 4200);
    } finally {
      visionLoading = null;
    }
  })();
  return visionLoading;
}

function cancelLoop() {
  if (loopHandle && video.cancelVideoFrameCallback) video.cancelVideoFrameCallback(loopHandle);
  cancelAnimationFrame(loopHandle);
  loopHandle = 0;
}
function scheduleLoop() {
  if (!running) return;
  loopHandle = video.requestVideoFrameCallback ? video.requestVideoFrameCallback(tick) : requestAnimationFrame(tick);
}
function mapLandmarks(list) { return list.map((point) => toFrame(point, crop)); }

function tick() {
  if (!running) return;
  const now = performance.now();
  try {
    if (vision?.worker) {
      // Worker: send the next frame when the previous result is back; analyse when it arrives.
      if (!workerBusy && now - lastRun >= trackingGap(now) && video.readyState >= 2) {
        lastRun = now;
        workerBusy = true;
        const which = detectCost > 60 ? { faces: tickCount % 2 === 0, poses: tickCount % 2 === 1 } : { faces: true, poses: true };
        const active = vision, generation = cameraGeneration;
        active.detect(video, now, which).then((result) => {
          detectErrors = 0;
          // Running one model on this frame takes about half as long: count it as a full frame's cost.
          const cost = (performance.now() - now) * (which.faces && which.poses ? 1 : 2);
          detectCost = detectCost ? detectCost * 0.8 + cost * 0.2 : cost;
          if (vision !== active || generation !== cameraGeneration || !running) return;
          storeRaw(result);
          analyse(performance.now(), cachedRaw);
        }).catch((error) => trackingError(error, active)).finally(() => { workerBusy = false; });
      }
    } else if (now - lastRun >= Math.max(interval, trackingGap(now)) && video.readyState >= 2) {
      lastRun = now;
      analyse(now, detectNow(now));
      interval = Math.max(66, Math.min(250, (performance.now() - now) * 1.6));
    }
    drawLevel();
    updateBlurPreview(now);
    // Redraw the overlay every frame so the movement arrows animate smoothly between tracking results.
    if (overlayState?.motion || overlayState?.headCue || overlayState?.guides?.some((guide) => guide.move)) overlay.draw({ ...overlayState, time: now });
  } catch (error) {
    console.warn(error);
  }
  scheduleLoop();
}

function measureBackground(now, people, subject, currentScene) {
  const profile = profiles[currentScene];
  if (!profile?.people || profile.group || !subject?.head || !video.videoWidth) { backdrop = { clutter: null, mergerSeen: 0, at: now }; return; }
  if (now - backdrop.at < 500) return;
  backdrop.at = now;
  const vw = video.videoWidth, vh = video.videoHeight;
  const w = 128, h = Math.max(32, Math.round(128 / frameAspect));
  if (backdropCanvas.width !== w) backdropCanvas.width = w;
  if (backdropCanvas.height !== h) backdropCanvas.height = h;
  backdropContext.drawImage(video, crop.x * vw, crop.y * vh, crop.w * vw, crop.h * vh, 0, 0, w, h);
  const gray = toLuma(backdropContext.getImageData(0, 0, w, h).data);
  // The picture is unmirrored here, like the landmarks.
  const clutter = backgroundClutter(gray, w, h, people);
  backdrop.clutter = clutter === null ? null : backdrop.clutter === null ? clutter : backdrop.clutter * 0.7 + clutter * 0.3;
  backdrop.mergerSeen = headMerger(gray, w, h, subject.head) ? backdrop.mergerSeen + 1 : 0;
}

function measureLight(now, subject) {
  if (now - lastLight < 250 && lightData) return;
  lastLight = now;
  const vw = video.videoWidth, vh = video.videoHeight;
  const w = 64, h = Math.max(16, Math.round(64 / frameAspect));
  if (lightCanvas.height !== h) lightCanvas.height = h;
  lightContext.drawImage(video, crop.x * vw, crop.y * vh, crop.w * vw, crop.h * vh, 0, 0, w, h);
  lightData = lightContext.getImageData(0, 0, w, h).data;
  frameLight = analyseLight(lightData);
  // Overhead (phone flat, rear camera facing down): look for a shadow coming in from an edge.
  if (isOverhead()) {
    const found = findEdgeShadow(lightData, w, h);
    shadowSeen = found ? shadowSeen + 1 : 0;
    shadow = found;
  } else { shadow = null; shadowSeen = 0; }
  // Horizon: smoothed, and only trusted after a few consistent readings.
  const found = findHorizon(lightData, w, h);
  if (found && (!horizon || Math.abs(found.y - horizon.y) < 0.08)) {
    horizonSeen++;
    horizon = horizon ? { y: horizon.y * 0.6 + found.y * 0.4, tilt: horizon.tilt * 0.6 + found.tilt * 0.4, strength: found.strength } : found;
  } else {
    horizonSeen = 0;
    horizon = found;
  }
}

function storeRaw(result) {
  if (result.faces) cachedRaw.faces = result.faces;
  if (result.poses) cachedRaw.poses = result.poses;
  tickCount++;
}
// Some GPUs fail at run time rather than at load: after repeated errors fall back (worker → main thread → CPU),
// then carry on without tracking.
function trackingError(error, failed) {
  console.warn(error);
  if (vision !== failed || ++detectErrors < 3) return;
  vision = null;
  if (objectModel?.worker) objectModel = null; // It lived in the same worker.
  liveSegmenter = null; hideBlurPreview();
  try { failed.close(); } catch { /* ignore */ }
  if (failed.worker) ensureVision('GPU', { worker: false });
  else if (failed.delegate !== 'CPU') ensureVision('CPU', { worker: false });
  else { visionFailed = true; toast('Tracking stopped working on this device. Light and level guidance still work.', 4000); }
}
// Main-thread tracking. On slower devices run the face and pose models on alternate frames.
function detectNow(now) {
  if (!vision) return { faces: [], poses: [] };
  const alternate = detectCost > 45;
  const which = alternate ? { faces: tickCount % 2 === 0, poses: tickCount % 2 === 1 } : { faces: true, poses: true };
  const started = performance.now();
  try {
    storeRaw(vision.detect(video, now, which));
    detectErrors = 0;
  } catch (error) {
    trackingError(error, vision);
  }
  const cost = performance.now() - started;
  detectCost = detectCost ? detectCost * 0.8 + (alternate ? cost * 2 : cost) * 0.2 : cost;
  return cachedRaw;
}

function analyse(now, raw = { faces: [], poses: [] }) {
  const faces = (raw.faces || []).map((face) => ({ ...face, landmarks: mapLandmarks(face.landmarks) }));
  const poses = (raw.poses || []).map((pose) => ({ ...pose, landmarks: mapLandmarks(pose.landmarks) }));
  let people = vision ? buildPeople({ faces, poses }, frameAspect) : [];
  // Ignore people almost entirely outside the frame (possible with a cropped photo shape).
  people = people.filter((person) => person.center.x > -0.05 && person.center.x < 1.05);
  measureLight(now);
  analysedFrames++;
  if (people.length) lastPeopleAt = now;
  const subject = mainSubject(people);
  const faceBox = subject?.face?.box || (subject?.head ? { x: subject.head.x - subject.head.size / 3, y: subject.head.top, w: subject.head.size * 0.66, h: subject.head.size } : null);
  const light = { frame: frameLight, face: faceBox && lightData ? faceLight(lightData, lightCanvas.width, lightCanvas.height, faceBox) : null };
  if (wantsObjects(people)) detectObjects(now); else objects = [];
  if (settings.mode === 'auto') updateAutoScene(people, now);
  const currentScene = scene();
  measureBackground(now, people, subject, currentScene);
  announcePresence(people, now);
  const device = { ...sensors.state, pitch: isFront() ? -sensors.state.pitch : sensors.state.pitch };
  const range = zoomRange();
  const zoom = range && Number.isFinite(track?.getSettings().zoom) ? { value: track.getSettings().zoom, min: range.min, max: range.max } : null;
  const assessment = assess({ scene: currentScene, people, frontCamera: isFront(), rearSelfie: rearSelfie(), light, device, motion: sensors.state.shake, zoom, selfDirected: settings.selfDirected, aspect: frameAspect, autoStraighten: settings.autoStraighten, overhead: isOverhead() ? { shadow: shadowSeen >= 6 ? shadow : null } : null, objects: objectModel ? objects : null, horizon: horizonSeen >= 3 ? horizon : null,
    background: { clutter: backdrop.clutter, merger: backdrop.mergerSeen >= 3 }, blur: settings.portraitBlur });
  if (!vision && profiles[currentScene]?.people) {
    assessment.issues = assessment.issues.filter((issue) => !['find', 'back'].includes(issue.id));
    if (visionFailed) assessment.score = Math.min(assessment.score, 70);
  }
  applyPose(assessment, subject, now, people);
  if (lightFinder) {
    const previous = finderView?.phase;
    finderView = lightFinder.update(lightScore(subject?.face ? light.face : null), now);
    if (finderView.phase !== previous) {
      speak(finderView.text, { force: true });
      if (finderView.phase === 'found') { vibrate([10, 40, 10]); if (settings.sounds) sounds.ready(); }
      if (finderView.phase === 'none') toast(finderView.text, 3000);
    }
    if (finderView.done) { lightFinder = null; setTimeout(() => { finderView = null; }, 0); }
  }
  const view = director.update(assessment, now);
  lastAnalysis = { people, subject, assessment, now };
  lastView = view;
  render(view, people, assessment, currentScene, now);
  cameraAssist(assessment, subject, now);
  // Nothing fires by itself while a sheet (settings, photos, tips) is open.
  if (document.querySelector('dialog[open]')) { handSince = readySince = smileSince = 0; return; }
  handTrigger(people, now);
  autoCapture(view, now);
  smileShutter(people, now);
}

// ---------- Pets and food ----------
function wantsObjects(people) {
  const current = scene();
  if (current === 'pet' || current === 'food') return true;
  // In Auto, look for pets and food only when nobody is in the picture.
  return settings.mode === 'auto' && !people.some((person) => person.head && person.head.size > 0.03);
}
function ensureObjects() {
  // Wait for tracking to load first, so pet/food detection can share its worker.
  if (objectModel || objectLoading || visionLoading) return;
  objectLoading = (vision?.worker ? vision.loadObjects() : loadObjects())
    .then((model) => { objectModel = model; })
    .catch((error) => { console.warn('Object detection unavailable', error); })
    .finally(() => { objectLoading = null; });
}
let objectsBusy = false;
function detectObjects(now) {
  if (!objectModel) { ensureObjects(); return; }
  // Pet/Food modes check often; Auto with nobody around checks about once a second.
  const gap = ['pet', 'food'].includes(settings.mode) ? 350 : 1200;
  if (now - lastObjectRun < gap || objectsBusy) return;
  lastObjectRun = now;
  const toFrameObjects = (found) => found.map((object) => {
      const kind = PET_LABELS.includes(object.label) ? 'pet' : FOOD_LABELS.includes(object.label) ? 'food' : null;
      const box = { x: (object.box.x - crop.x) / crop.w, y: (object.box.y - crop.y) / crop.h, w: object.box.w / crop.w, h: object.box.h / crop.h };
      return { ...object, kind, box };
    }).filter((object) => object.kind);
  if (objectModel.worker) {
    // In the worker the result arrives later; it is used from the next frame on.
    const model = objectModel, generation = cameraGeneration;
    objectsBusy = true;
    model.detect(video, now).then((found) => { if (objectModel === model && generation === cameraGeneration) objects = toFrameObjects(found); })
      .catch((error) => { console.warn(error); objects = []; })
      .finally(() => { objectsBusy = false; });
    return;
  }
  try {
    objects = toFrameObjects(objectModel.detect(video, now));
  } catch (error) {
    console.warn(error);
    objects = [];
  }
}

// ---------- Pose ideas ----------
// Once the framing is right, suggest a flattering pose (then a different one after each matched shot).
function maybeSuggestPose(assessment, subject, now) {
  const currentScene = scene();
  if (now < suggestionsPausedUntil || countdownTimer || capturing || lightFinder || document.querySelector('dialog[open]')) { framedSince = 0; return; }
  // Only for one person: group poses are for fun (pick them from the tray), and the director already
  // handles flattering group shape (closer, staggered heads, tallest in the middle).
  if (!settings.autoPose || suggestionsDismissed || activePose || !profiles[currentScene]?.people || profiles[currentScene].group || !subject?.landmarks || !anchorFor(subject.landmarks)) { framedSince = 0; return; }
  const framed = !assessment.issues.some((issue) => issue.weight >= 12 || issue.who === 'camera');
  if (!framed) { framedSince = 0; return; }
  if (!framedSince) { framedSince = now; return; }
  if (now - framedSince < 1500) return;
  const pose = suggestPose(currentScene, subject.landmarks, frameAspect, { exclude: usedSuggestions, issues: assessment.issues.map((issue) => issue.id) });
  if (!pose) return;
  suggestedPose = pose.id;
  activePose = pose.id;
  poseMatchedAt = 0;
  renderPoseTray();
  setPressed('toggle-poses', true);
  toast(`Suggested pose: ${pose.name}`, 2500);
  speak(`Try this pose. ${pose.steps.join('. ')}.`, { force: true });
}
function applyPose(assessment, subject, now, people = []) {
  // A suggestion that no longer fits (Auto switched scene) is dropped, so new ones can follow.
  if (suggestedPose && activePose === suggestedPose && !posesFor(scene()).some((pose) => pose.id === suggestedPose)) {
    activePose = null;
    suggestedPose = null;
    renderPoseTray();
  }
  maybeSuggestPose(assessment, subject, now);
  poseMatches = [];
  const pose = activePose && posesFor(scene()).find((item) => item.id === activePose);
  const badge = $('pose-badge');
  if (!pose) { badge.hidden = true; return; }
  // In group shots everyone does the pose; otherwise just the main subject.
  const group = profiles[scene()]?.group;
  const candidates = (group ? people : [subject]).filter((person) => person?.landmarks && anchorFor(person.landmarks));
  if (!candidates.length) {
    badge.hidden = false;
    badge.textContent = `${pose.name} · waiting`;
    badge.classList.remove('matched');
    return;
  }
  // Screen order (left to right as the user sees it) for naming people.
  // Name positions from the viewer's side: the mirrored preview, or the group's own view when they hear directions on a tripod.
  const reverse = isFront() || settings.selfDirected;
  const ordered = [...candidates].sort((a, b) => (reverse ? b.center.x - a.center.x : a.center.x - b.center.x));
  poseMatches = candidates.map((person) => ({ ...matchPose(pose, person.landmarks, frameAspect), anchor: anchorFor(person.landmarks), person }));
  const done = poseMatches.filter((match) => match.score >= 80).length;
  const weakest = poseMatches.reduce((a, b) => (b.score < a.score ? b : a));
  const score = weakest.score;
  badge.hidden = false;
  const name = suggestedPose === pose.id ? `Suggested: ${pose.name}` : pose.name;
  badge.textContent = `${candidates.length > 1 ? `${name} · ${done}/${candidates.length} matched` : `${name} · ${score}%`}${suggestedPose === pose.id ? ' ✕' : ''}`;
  const matched = done === candidates.length;
  badge.classList.toggle('matched', matched);
  if (matched && !poseMatchedAt) { poseMatchedAt = now; vibrate([8, 30, 8]); }
  if (!matched) poseMatchedAt = 0;
  if (!matched) {
    const { worst } = weakest;
    const side = worst?.group?.startsWith('left') ? 'left' : 'right';
    const whose = youAreSubject() && candidates.length === 1 ? 'your' : 'their';
    const who = candidates.length > 1 ? `Person ${positionName(ordered.indexOf(weakest.person), ordered.length)}: ` : '';
    const generic = `Match the outline: move ${whose} ${side} ${worst?.group?.endsWith('Leg') ? 'leg' : 'arm'}`;
    const weight = Math.min(30, Math.round((80 - score) / 2));
    // Name the side only for one-sided poses (hand on hip); symmetric ones (arms up) don't need it.
    const hint = worst?.hint ? (pose.mirror ? `${worst.hint} (${whose} ${side})` : worst.hint) : generic;
    // A pose you chose must be matched; a suggested one is only advice and never holds the shot back.
    const suggested = suggestedPose === pose.id;
    const used = suggested ? Math.min(weight, 6) : weight;
    assessment.issues.push({ id: 'pose', priority: suggested ? 30 : 52, weight: used, who: 'subject', blocking: !suggested && score < 60, text: who + (who ? hint.charAt(0).toLowerCase() + hint.slice(1) : hint) });
    assessment.issues.sort((a, b) => b.priority - a.priority);
    assessment.score = Math.max(0, assessment.score - used);
    if (!suggested) assessment.ready = assessment.ready && score >= 60;
  }
}
// The joint at the end of each limb: where the "move this" arrow starts (live) and ends (outline).
const LIMB_END = { leftUpper: 'leftElbow', leftFore: 'leftWrist', rightUpper: 'rightElbow', rightFore: 'rightWrist', leftThigh: 'leftKnee', leftShin: 'leftAnkle', rightThigh: 'rightKnee', rightShin: 'rightAnkle' };
function poseGuides() {
  return poseMatches.map((match) => {
    const points = poseSkeleton(match.pose, match.anchor.anchor, match.anchor.torso, frameAspect);
    const end = match.worst && LIMB_END[match.worst.limb];
    const live = end && match.person?.landmarks?.[P[end]];
    return {
      points,
      diffs: Object.fromEntries(Object.entries(match.pose.limbs).map(([limb, target]) => [limb, limb in match.angles ? Math.abs(((match.angles[limb] - target + 540) % 360) - 180) : null])),
      score: match.score,
      // Arrow from where the hand (or knee, foot…) is to where the outline wants it.
      move: live && (live.visibility ?? 1) > 0.5 && match.score < 80 && lastView?.current?.id === 'pose' ? { from: { x: live.x, y: live.y }, to: points[end] } : null,
    };
  });
}
function renderPoseTray() {
  const tray = $('pose-tray');
  const list = posesFor(scene());
  $('pose-tray-title').textContent = `Pose ideas · ${SCENE_NAMES[scene()]}`;
  $('pose-list').replaceChildren(...(list.length ? list.map((pose) => {
    const button = document.createElement('button');
    button.innerHTML = poseIcon(pose);
    button.append(pose.name);
    button.setAttribute('aria-pressed', String(activePose === pose.id));
    button.addEventListener('click', () => selectPose(activePose === pose.id ? null : pose.id));
    return button;
  }) : [Object.assign(document.createElement('p'), { className: 'none', textContent: 'Pose ideas are for people. Switch to Portrait, Full body, Group or Selfie.' })]));
  const pose = POSES.find((item) => item.id === activePose);
  $('pose-steps').textContent = pose ? pose.steps.map((step, index) => `${index + 1}. ${step}`).join('  ') : 'Pick a pose: an outline appears on your subject and the director coaches each limb.';
  if (!tray.hidden) document.documentElement.style.setProperty('--tray', `${tray.offsetHeight}px`);
}
function selectPose(id) {
  // Turning off a suggested pose means "no more suggestions here"; clearing a chosen one pauses them.
  if (id === null && suggestedPose && activePose === suggestedPose) suggestionsDismissed = true;
  else if (id === null && activePose) suggestionsPausedUntil = performance.now() + 30000;
  if (suggestedPose && id !== suggestedPose) suggestedPose = null;
  activePose = id;
  poseMatchedAt = 0;
  director.reset();
  setPressed('toggle-poses', Boolean(id) || !$('pose-tray').hidden);
  renderPoseTray();
  const pose = POSES.find((item) => item.id === id);
  if (pose) speak(`${pose.name}. ${pose.steps.join('. ')}.`, { force: true });
  // On short screens the tray hides too much of the picture: show the steps briefly, then close it.
  if (pose && innerHeight < 760 && innerHeight > innerWidth) {
    toast(pose.steps.join(' · '), 3500);
    clearTimeout(trayTimer);
    trayTimer = setTimeout(() => { if (activePose === pose.id) togglePoseTray(false); }, 1600);
  }
  if (!pose) $('pose-badge').hidden = true;
}
// The pose badge sits just above the tray while it is open (landscape), so it needs the tray's height.
if ('ResizeObserver' in window) {
  new ResizeObserver(([entry]) => app.style.setProperty('--tray-h', `${Math.ceil(entry.target.offsetHeight)}px`)).observe($('pose-tray'));
}
function togglePoseTray(open = $('pose-tray').hidden) {
  $('pose-tray').hidden = !open;
  app.classList.toggle('posing', open);
  setPressed('toggle-poses', open || Boolean(activePose));
  renderPoseTray();
}

function updateAutoScene(people, now) {
  // Don't decide anything until tracking has actually produced results (slow devices take a few seconds).
  if (visionLoading || (vision && tickCount < 3)) return;
  const front = isFront();
  // Count people of a similar size to the main subject, so distant bystanders don't make it a group.
  const main = mainSubject(people.filter((person) => person.head));
  const relevant = people.filter((person) => person.head && person.head.size > 0.03 && person.head.size >= (main?.head.size || 0) * 0.45);
  let candidate;
  if (relevant.length >= 2) candidate = 'group';
  else if (relevant.length === 1) candidate = !front && relevant[0].extent === 'full' ? 'outfit' : 'portrait';
  else if (objects.some((object) => object.kind === 'pet')) candidate = 'pet';
  else if (objects.some((object) => object.kind === 'food')) candidate = 'food';
  else candidate = (settings.smartScenes && clipScene) || 'scenery';
  if (!relevant.length && settings.smartScenes) runClip(now);
  if (candidate === autoScene) { autoCandidate = { scene: null, since: 0 }; return; }
  if (autoCandidate.scene !== candidate) autoCandidate = { scene: candidate, since: now };
  else if (now - autoCandidate.since > (relevant.length ? 700 : profiles[autoScene]?.people ? 3000 : 1500)) {
    autoScene = candidate;
    autoCandidate = { scene: null, since: 0 };
    director.reset();
    updateAutoLabel();
    renderTips();
    renderPoseTray();
  }
}

function isOverhead() {
  return !isFront() && sensors.state.flat && sensors.state.pitch < -60;
}

// ---------- Live blur preview ----------
// iOS can drop the WebGL context (backgrounding, memory): rebuild the renderer on the next frame.
document.getElementById('blur-preview').addEventListener('webglcontextlost', (event) => {
  event.preventDefault();
  blurPreview = null;
  hideBlurPreview();
});
function hideBlurPreview() {
  maskReady = false;
  $('blur-preview').hidden = true;
}
function updateBlurPreview(now) {
  const wanted = settings.portraitBlur && profiles[scene()]?.people && vision?.worker && !livePreviewFailed && track;
  if (!wanted) { if (!$('blur-preview').hidden) hideBlurPreview(); return; }
  if (!liveSegmenter) {
    const owner = vision;
    liveSegmenterLoading ??= owner.loadSegmenter().then((model) => { if (vision === owner) liveSegmenter = model; })
      .catch((error) => {
        // Tracking was replaced mid-load: not a failure, the next worker will try again.
        if (vision !== owner || /closed/.test(error?.message)) return;
        console.warn('Live blur preview unavailable', error);
        livePreviewFailed = true;
      })
      .finally(() => { liveSegmenterLoading = null; });
    return;
  }
  try {
    blurPreview ??= createBlurPreview($('blur-preview'));
    if (!blurPreview) { livePreviewFailed = true; return; }
  } catch (error) { console.warn(error); livePreviewFailed = true; return; }
  // A new mask about 8 times a second; the picture itself is redrawn every frame.
  // Also respects the battery-saving slow-down when nobody is in view.
  if (!segmentBusy && now - lastSegment > Math.max(120, trackingGap(now)) && video.readyState >= 2) {
    segmentBusy = true;
    lastSegment = now;
    const model = liveSegmenter, generation = cameraGeneration;
    model.segment(video, now).then(({ mask, width, height }) => {
      if (liveSegmenter !== model || generation !== cameraGeneration || !settings.portraitBlur || !blurPreview) return;
      blurPreview.setMask(mask, width, height);
      maskReady = true;
      maskAt = performance.now();
      segmentErrors = 0;
    }).catch((error) => {
      if (++segmentErrors === 5) { console.warn('Live blur preview stopped', error); livePreviewFailed = true; hideBlurPreview(); }
    }).finally(() => { segmentBusy = false; });
  }
  // A stale mask would blur a subject who has moved: hide the preview until a fresh one arrives.
  if (maskReady && now - maskAt > 1000) { $('blur-preview').hidden = true; return; }
  if (maskReady) {
    blurPreview.draw(video, crop, isFront());
    $('blur-preview').hidden = false;
  }
}

// ---------- Diagnostics ----------
let diagnosticsFrames = 0, diagnosticsAt = 0;
function renderDiagnostics() {
  if (!$('settings').open || !$('diagnostics').open) return;
  const now = performance.now();
  const fps = diagnosticsAt ? ((analysedFrames - diagnosticsFrames) * 1000) / (now - diagnosticsAt) : 0;
  diagnosticsFrames = analysedFrames;
  diagnosticsAt = now;
  const s = track?.getSettings?.() || {};
  const lines = [
    `Camposure ${VERSION}`,
    `Tracking: ${vision ? `${vision.worker ? 'background worker' : 'main thread'}, ${vision.delegate}` : visionLoading ? 'loading…' : visionFailed ? 'failed (light and level only)' : 'not loaded'}`,
    `Analysis: ${fps.toFixed(1)} frames/s, about ${Math.round(detectCost)} ms per frame`,
    `People: ${lastAnalysis?.people?.length ?? 0} · scene ${scene()} (${settings.mode})`,
    `Pet/food detector: ${objectModel ? (objectModel.worker ? 'worker' : 'main thread') : objectLoading ? 'loading…' : 'off'}`,
    `Camera: ${track ? `${track.label || 'camera'} ${s.width || video.videoWidth}×${s.height || video.videoHeight} @${Math.round(s.frameRate || 0)} fps, ${currentFacing}` : 'off'}`,
    `Zoom: ${zoomRange() ? `${(s.zoom ?? 1).toFixed(1)}× (${capabilities.zoom.min}–${capabilities.zoom.max})` : 'not available'} · torch ${capabilities.torch ? 'yes' : 'no'}`,
    `Sensors: ${sensors.state.known ? `roll ${sensors.state.roll.toFixed(1)}°, pitch ${sensors.state.pitch.toFixed(1)}°` : sensors.state.flat ? `flat (pitch ${sensors.state.pitch.toFixed(0)}°)` : 'no readings'}`,
    `Screen: ${innerWidth}×${innerHeight} @${devicePixelRatio}x · ${isInstalled() ? 'installed app' : 'browser'}${document.fullscreenElement ? ', full screen' : ''}`,
    `Recent warnings:${recentErrors.length ? `\n  ${recentErrors.join('\n  ')}` : ' none'}`,
  ];
  $('diagnostics-text').textContent = lines.join('\n');
}
setInterval(renderDiagnostics, 1000);
document.getElementById('copy-diagnostics').addEventListener('click', async () => {
  // Feedback on the button itself: a toast would sit behind the open settings sheet.
  const button = $('copy-diagnostics');
  try { await navigator.clipboard.writeText($('diagnostics-text').textContent); button.textContent = 'Copied'; } catch { button.textContent = 'Select the text to copy'; }
  setTimeout(() => { button.textContent = 'Copy'; }, 2000);
});

// ---------- Movement arrows ----------
function headCueFor(view, subject) {
  const id = view.current?.id, face = subject?.face, head = subject?.head;
  if (!face || !head) return null;
  const base = { x: head.x, y: head.eyeY, top: head.top, size: head.size, chinY: face.chinY };
  if (id === 'chinUp') return { ...base, kind: 'chinDown' };
  if (id === 'chinDown') return { ...base, kind: 'chinUp' };
  if (id === 'roll') return { ...base, kind: 'roll', roll: face.roll };
  if (id === 'faceAway') return { ...base, kind: 'turn', yaw: face.yaw };
  if (id === 'threeQuarter') return { ...base, kind: 'turn', yaw: 0 };
  // Turn towards the light: the arrow points to the brighter side (a negative yaw turns towards frame right).
  if (id === 'sideLight') return { ...base, kind: 'turn', yaw: view.current.towards === 'right' ? -1 : 1 };
  return null;
}

// Arrows only for movements the director is actually asking for, so the two never disagree.
const MOVE_X = new Set(['centre', 'leadRoom', 'groupCentre', 'foodEdge']);
const MOVE_Y = new Set(['eyesHigh', 'eyesLow', 'groupHeadroom', 'bodyLow', 'bodyHigh', 'feet']);
const FURTHER = new Set(['back', 'wide', 'petCut', 'phoneShadow']), CLOSER = new Set(['closer-camera', 'fill', 'petSmall', 'foodSmall']), ROTATE = new Set(['level', 'horizonTilt']);
function motionFor(currentScene, people, view) {
  // Only the direction on the card drives the arrows, so they never compete with it.
  const asked = new Set([view.current].filter(Boolean).map((issue) => issue.id));
  // Only show "Raise the phone" when the shadow direction actually suggests it (camera can zoom back in).
  if (!(view.current?.id === 'phoneShadow' && view.current.raise)) asked.delete('phoneShadow');
  const has = (set) => [...asked].some((id) => set.has(id));
  const device = { ...sensors.state };
  const kind = currentScene === 'pet' ? 'pet' : currentScene === 'food' ? 'food' : null;
  const guidance = phoneGuidance({ profile: profiles[currentScene], people, mirrored: isFront(), device, horizon: horizonSeen >= 3 && currentScene === 'scenery' ? horizon : null, objects, kind });
  if (guidance.move) {
    const move = { x: has(MOVE_X) ? guidance.move.x : 0, y: has(MOVE_Y) ? guidance.move.y : 0 };
    guidance.move = Math.hypot(move.x, move.y) >= 0.04 ? move : null;
  }
  if (!has(ROTATE)) guidance.rotate = 0;
  // On a tripod with you in the shot, you move, not the phone.
  if (settings.selfDirected && !isFront()) guidance.move = null;
  if (guidance.distance > 0 && !has(FURTHER)) guidance.distance = 0;
  if (guidance.distance < 0 && !has(CLOSER)) guidance.distance = 0;
  if (has(FURTHER) && !guidance.distance) guidance.distance = 1;
  if (has(CLOSER) && !guidance.distance) guidance.distance = -1;
  // Orientation advice gets its own turning-phone animation instead of the other arrows.
  if (asked.has('goLandscape') || asked.has('goPortrait')) return { orient: asked.has('goLandscape') ? 'landscape' : 'portrait' };
  if (!guidance.move && !guidance.rotate && !guidance.distance) return null;
  const holding = isFront() || rearSelfie(); // In a selfie you move the phone itself; otherwise you (or the subject) step.
  // Held flat over the subject, the phone slides rather than tilts, and 'further' means higher.
  if (isOverhead()) return { ...guidance, slide: true, furtherText: 'Raise the phone', closerText: 'Lower the phone' };
  if (kind) return { ...guidance, furtherText: 'Step back', closerText: 'Move closer' };
  return {
    ...guidance,
    furtherText: holding ? 'Hold the phone further away' : settings.selfDirected ? 'Step back from the camera' : 'Step back',
    closerText: holding ? 'Bring the phone closer' : settings.selfDirected ? 'Step closer to the camera' : 'Step closer',
  };
}

// ---------- Rendering ----------
const youAreSubject = () => isFront() || settings.selfDirected || rearSelfie();
const WHO = { camera: () => (youAreSubject() ? 'You' : 'Camera'), subject: () => (youAreSubject() ? 'You' : 'Direct them'), light: () => 'Light', next: () => 'Next shot idea', ready: () => 'Ready', optional: () => 'Ready · optional', finder: () => 'Light finder', tip: () => 'Tip' };
function render(view, people, assessment, currentScene, now) {
  const profile = profiles[currentScene];
  overlayState = { people, mirrored: isFront(), showTracking: settings.showSkeleton, profile, ready: view.ready && view.score >= 80, subject: assessment.subject, guides: poseGuides(), objects: ['pet', 'food'].includes(currentScene) ? objects.map((object) => ({ ...object, label: object.kind })) : [], horizon: currentScene === 'scenery' && horizonSeen >= 3 ? horizon : null, zebra: settings.zebra && lightData ? { data: lightData, width: lightCanvas.width, height: lightCanvas.height } : null };
  overlayState.headCue = settings.motionArrows ? headCueFor(view, assessment.subject) : null;
  overlayState.shadowEdge = isOverhead() && shadowSeen >= 6 ? shadow?.edge : null;
  overlayState.motion = settings.motionArrows && !finderView && !countdownTimer ? motionFor(currentScene, people, view) : null;
  overlay.draw({ ...overlayState, time: now });
  const cue = $('cue');
  let who, text, arrow = '';
  const readyNow = view.ready && view.score >= 80;
  $('cue-progress').hidden = !finderView;
  if (finderView) {
    who = 'finder';
    text = finderView.text;
    $('cue-progress').style.setProperty('--progress', `${Math.round(finderView.progress * 100)}%`);
  } else if (readyNow && nextIdea?.scene === currentScene && nextIdea.you === youAreSubject() && nextIdea.front === isFront() && now < nextIdea.until) {
    // Just took a good one: suggest a different shot, with a part for each person.
    who = 'next';
    text = `${nextIdea.label}: ${nextIdea.camera}`;
  } else if (view.current && readyNow && view.current.weight < 12) {
    // Good enough to shoot: present small refinements as optional.
    who = 'optional';
    text = view.current.text;
    arrow = arrowSymbol(view.current.arrow);
  } else if (view.current) {
    who = view.current.who;
    text = view.current.text;
    arrow = arrowSymbol(view.current.arrow);
  } else if (view.ready && view.score >= 80) {
    who = 'ready';
    text = profile?.people ? 'Looks great. Take the shot!' : 'Looks good. Take the shot.';
  } else {
    who = 'tip';
    text = scenes[currentScene]?.frame || 'Compose your shot';
  }
  renderSecondCue(who, view, profile, now);
  if (cue.dataset.text !== text || cue.dataset.who !== who) {
    cue.dataset.text = text;
    cue.dataset.who = who;
    $('cue-text').textContent = text;
    $('cue-who').textContent = WHO[who]?.() || '';
    $('cue-arrow').textContent = arrow;
    cue.style.animation = 'none';
    void cue.offsetWidth;
    cue.style.animation = '';
  }
  cue.hidden = false;
  // Voice: say the next-shot idea once, for both people.
  if (who === 'next' && lastSpoken.id !== `next-${nextIdea.id}` && now - lastSpoken.at > 2600) {
    lastSpoken = { id: `next-${nextIdea.id}`, at: now };
    speak(`Next idea: ${nextIdea.label}. ${nextIdea.camera}.${nextIdea.subject ? ` ${nextIdea.subject}.` : ''}`);
  }
  // Voice: say a new direction once it has settled, and celebrate when ready.
  // (A back-camera selfie has its own, fuller "I can't see you" prompt instead of 'find'.)
  if (view.current && who !== 'optional' && who !== 'next' && !(rearSelfie() && view.current.id === 'find') && view.current.id !== lastSpoken.id && now - lastSpoken.at > 2600) {
    lastSpoken = { id: view.current.id, at: now };
    speak(view.current.text);
    vibrate(12);
  }
  const ready = view.ready && view.score >= 80;
  if (ready && !lastReady && now - lastSpoken.at > 1500) {
    lastSpoken = { id: 'ready', at: now };
    if (settings.sounds && !settings.voice && profile?.people && now - lastChime > 8000) { lastChime = now; sounds.ready(); }
    // (A back-camera selfie says "Perfect. Hold it." as its countdown starts.)
    if (!rearSelfie()) speak(profile?.people ? 'Looks great. Hold it.' : 'Looks good.');
    vibrate([10, 40, 10]);
  }
  lastReady = ready;
  if (view.fixed && now - lastPraise > 1800 && !view.current) {
    lastPraise = now;
    const praise = $('praise');
    praise.textContent = ['Nice', 'Better', 'That’s it', 'Good'][Math.floor(now / 1000) % 4];
    praise.hidden = false;
    praise.style.animation = 'none';
    void praise.offsetWidth;
    praise.style.animation = '';
    setTimeout(() => { praise.hidden = true; }, 1000);
  }
  const ring = $('ready-ring');
  ring.style.strokeDashoffset = String(289 * (1 - view.score / 100));
  ring.style.stroke = view.score >= 80 ? '#9be37a' : view.score >= 55 ? '#ffcf70' : '#ff8a7a';
  $('shutter').classList.toggle('ready', ready);
  const score = $('score');
  score.hidden = false;
  $('score-value').textContent = view.score;
  score.className = `score ${view.score >= 80 ? 'good' : view.score >= 55 ? 'ok' : ''}`;
  if (!$('tips').open) return;
  renderLiveIssues(assessment);
}

// A second line for the other person: when the photographer must act, what the subject can do at the
// same time, and the other way round. Not when one person is both (selfie, tripod).
function renderSecondCue(who, view, profile, now) {
  const line = $('cue-second');
  let issue = null, label = '', text = '';
  if (who === 'next' && nextIdea?.subject) {
    issue = { id: `next-${nextIdea.id}`, who: 'subject' };
    // Pets: the photographer does it too (a treat by the lens); food and scenery ideas need a helper.
    label = youAreSubject() ? 'And' : profile?.people ? 'Them' : scene() === 'pet' ? 'Also' : 'Helper';
    text = nextIdea.subject;
  } else if (['camera', 'light', 'subject', 'optional'].includes(who) && !youAreSubject() && profile?.people && view.current) {
    issue = secondDirection(view, secondCue, now);
    if (issue) { label = issue.who === 'subject' ? 'Them' : 'You'; text = issue.text; }
  }
  if (!issue) {
    if (!line.hidden) { line.hidden = true; secondCue = { id: null, at: 0 }; }
    return;
  }
  if (issue.id !== secondCue.id) secondCue = { id: issue.id, at: now };
  const key = `${label}|${text}`;
  if (line.dataset.key !== key) {
    line.dataset.key = key;
    line.dataset.who = issue.who === 'subject' ? 'subject' : 'camera';
    line.replaceChildren(Object.assign(document.createElement('b'), { textContent: `${label} ` }), text);
  }
  line.hidden = false;
}

function drawLevel() {
  const level = $('level');
  const state = sensors.state;
  const show = Boolean(settings.showLevel && state.known && Math.abs(state.roll) < 30 && track);
  if (level.hidden === show) level.hidden = !show;
  if (!show) return;
  // Write styles only when the reading changes visibly (this runs every frame).
  const roll = Math.round(state.roll * 4) / 4;
  if (roll === lastLevelRoll) return;
  lastLevelRoll = roll;
  level.style.setProperty('--roll', `${-roll}deg`);
  level.classList.toggle('flat', Math.abs(roll) <= 1.5);
}

// ---------- Camera assist ----------
async function cameraAssist(assessment, subject, now) {
  if (!settings.cameraAssist || focusLocked || !track || now - lastAssist < 1500) return;
  lastAssist = now;
  const face = subject?.face?.box;
  if (face && capabilities.pointsOfInterest) {
    // Meter and focus on the main face. Points are in sensor coordinates (unmirrored).
    // Only re-aim when the face has moved, to avoid the lens hunting.
    const x = crop.x + (face.x + face.w / 2) * crop.w, y = crop.y + (face.y + face.h / 2) * crop.h;
    if (!lastPoi || Math.hypot(x - lastPoi.x, y - lastPoi.y) > 0.06 || now - lastPoi.at > 6000) {
      lastPoi = { x, y, at: now };
      await applyConstraint({ pointsOfInterest: [{ x, y }] });
    }
  }
  const range = capabilities.exposureCompensation;
  // Keep exposure fixed during a light-finder sweep so every direction is scored alike.
  if (!manualExposure && !lightFinder && range && Number.isFinite(range.min) && range.max > range.min) {
    const ids = new Set(assessment.issues.map((issue) => issue.id));
    const target = ids.has('backlit') || ids.has('faceDark') ? 1 : ids.has('faceBright') || ids.has('bright') || ids.has('stageBright') ? -0.7 : 0;
    const next = exposureBias + Math.sign(target - exposureBias) * Math.min(0.35, Math.abs(target - exposureBias));
    if (Math.abs(next - exposureBias) > 0.01) {
      exposureBias = next;
      await applyConstraint({ exposureCompensation: quantize(next, range) });
    }
  }
}

// ---------- Capture ----------
function handTrigger(people, now) {
  // Poses with a raised hand (hair, wave, arms up) would trigger it by accident.
  const raisedPose = activePose && POSES.find((pose) => pose.id === activePose)?.raisesHand;
  // Only when you are in the picture yourself (selfie, or "I'm in the shot" on a tripod), and never for concerts.
  const youInShot = youAreSubject() && profiles[scene()]?.people;
  const raised = people.some((person) => person.landmarks && person.head && [15, 16].some((index) => {
    const wrist = person.landmarks[index];
    return (wrist.visibility ?? 1) > 0.6 && wrist.y < person.head.top && wrist.y > -0.05;
  }));
  if (!raised) handsDown = true;
  if (!settings.handTrigger || !youInShot || raisedPose || !handsDown || countdownTimer || now - lastCapture < 3000) { handSince = 0; return; }
  if (!raised) { handSince = 0; return; }
  if (!handSince) handSince = now;
  else if (now - handSince > 800) {
    handSince = 0;
    handsDown = false; // Hands must come down before another raise counts.
    toast('Hand raised: self-timer started. Put your hand down and pose!', 2500);
    startCountdown(Math.max(3, Number(settings.timer) || 3));
  }
}
let smileSince = 0, smileReset = true;
function smileShutter(people, now) {
  // Everyone the body tracker sees must have a detected, smiling face with open eyes.
  const visible = people.filter((person) => person.head);
  const smiling = visible.length > 0 && visible.every((person) => person.face?.hasBlendshapes && person.face.smile > 0.6 && person.face.blink < 0.45);
  if (!smiling) smileReset = true;
  if (!settings.smileShutter || !smiling || !smileReset || countdownTimer || capturing || now - lastCapture < 3000) { smileSince = 0; return; }
  if (!smileSince) smileSince = now;
  else if (now - smileSince > 350) {
    smileSince = 0;
    smileReset = false; // One photo per smile: wait for the smile to drop before firing again.
    capture('smile');
  }
}
function autoCapture(view, now) {
  // Back-camera selfie: you can't reach the shutter, so a good frame starts a spoken countdown.
  if (rearSelfie() && profiles[scene()]?.people) {
    if (countdownTimer || capturing || seriesToken || now - lastCapture < 6000 || !(view.ready && view.score >= 85)) { readySince = 0; return; }
    if (!readySince) readySince = now;
    else if (now - readySince > 1200) {
      readySince = 0;
      speak('Perfect. Hold it.', { force: true });
      startCountdown(3);
    }
    return;
  }
  if (!settings.autoCapture || countdownTimer || now - lastCapture < 3500) { readySince = 0; return; }
  const ready = view.ready && view.score >= 85;
  if (!ready) { readySince = 0; return; }
  if (!readySince) readySince = now;
  else if (now - readySince > 900) {
    readySince = 0;
    capture('auto');
  }
}
/** Turn the back-camera selfie on or off (from settings, the flip prompt or ?mode=backselfie). */
async function setRearSelfie(on) {
  settings.rearSelfie = on;
  if (on) Object.assign(settings, { selfDirected: false, voice: true, mode: settings.mode === 'group' ? 'group' : 'selfie', facing: 'environment' });
  save();
  $('rear-selfie').checked = on;
  $('self-directed').checked = settings.selfDirected;
  syncQuick();
  director.reset();
  renderModes();
  renderTips();
  if (on && isFront()) await startCamera();
  if (on) {
    toast('Back-camera selfie: I’ll talk you through it and count down when it looks good', 3500);
    speak('Back camera selfie. Hold the phone at arm’s length with the back camera facing you. I’ll tell you how to move, then count down.', { force: true });
  } else toast('Back-camera selfie off', 1800);
}
// Back-camera selfie: say whether you are in view, since you can't see the screen.
function announcePresence(people, now) {
  if (!rearSelfie() || !vision || !profiles[scene()]?.people) { presence = { seen: true, since: now, said: 0 }; return; }
  const seen = people.some((person) => person.head);
  if (seen !== presence.seen) { presence.seen = seen; presence.since = now; }
  if (!seen && now - presence.since > 2500 && now - presence.said > 7000 && !countdownTimer && !capturing) {
    presence.said = now;
    speak('I can’t see you. Point the back camera at your face, at arm’s length.', { force: true });
  } else if (seen && presence.said && now - presence.since > 600) {
    presence.said = 0;
    speak('Got you.', { force: true });
  }
}
// Back-camera selfie: say how it went and one thing to try, since the screen is out of sight.
function speakReview() {
  const review = lastReview;
  if (!review) { speak('Got it.', { force: true }); return; }
  // Short: after a strong shot, the next idea; otherwise the one most useful fix.
  const tip = review.subject[0] || review.camera[0];
  const idea = review.next && `Next, try ${review.next.label.toLowerCase()}: ${(review.next.subject || review.next.camera).toLowerCase()}.`;
  speak(`Got it. ${review.verdict}. ${review.verdict === 'Strong shot' && idea ? idea : tip ? `${tip}.` : ''}`, { force: true });
  // Don't repeat the idea on the live card straight away.
  if (nextIdea) lastSpoken = { id: `next-${nextIdea.id}`, at: performance.now() };
}
// After a countdown: one photo, or a short series so at least one has everyone's eyes open.
async function timerSeries(generation) {
  const shots = settings.timerSeries ? 3 : 1;
  const token = seriesToken = {};
  for (let index = 0; index < shots; index++) {
    if (index) {
      await wait(1100);
      if (seriesToken !== token || countdownTimer || generation !== cameraGeneration || document.querySelector('dialog[open]')) return;
    }
    while (capturing) await wait(50);
    await capture('timer');
  }
  if (seriesToken === token) seriesToken = null;
  if (shots > 1) toast(`Took ${shots} shots: pick the best in Photos`, 2200);
  if (rearSelfie()) speakReview();
}
function startCountdown(seconds) {
  if (countdownTimer) { cancelCountdown(); return; }
  const generation = cameraGeneration;
  let remaining = seconds;
  const element = $('countdown');
  $('shutter').classList.add('timing');
  const step = () => {
    if (document.querySelector('dialog[open]')) { cancelCountdown(); return; }
    if (remaining <= 0) {
      cancelCountdown();
      timerSeries(generation);
      return;
    }
    element.textContent = remaining;
    element.hidden = false;
    if (remaining <= 3) { speak(remaining === 1 && profiles[scene()]?.people ? 'Big smiles!' : String(remaining), { force: true }); vibrate(8); }
    if (settings.sounds && !settings.voice) sounds.tick();
    remaining--;
    countdownTimer = setTimeout(step, 1000);
  };
  step();
}
let seriesToken = null;
function cancelCountdown() {
  seriesToken = null;
  clearTimeout(countdownTimer);
  countdownTimer = null;
  $('countdown').hidden = true;
  $('shutter').classList.remove('timing');
}
function someoneBlinking() {
  const people = lastAnalysis?.people || [];
  return people.some((person) => person.face?.hasBlendshapes && person.face.blink > 0.55 && person.face.blinkMax > 0.6);
}
const sharpCanvas = document.createElement('canvas');
// Two reusable full-size canvases (best so far and the latest candidate) keep memory low on phones.
const frameCanvases = [document.createElement('canvas'), document.createElement('canvas')];
function grabFrame(canvas) {
  const vw = video.videoWidth, vh = video.videoHeight;
  if (!vw || !vh) return null;
  canvas.width = Math.round(crop.w * vw);
  canvas.height = Math.round(crop.h * vh);
  const context = canvas.getContext('2d');
  if (!context) return null;
  context.setTransform(1, 0, 0, 1, 0, 0);
  if (isFront() && settings.mirrorSave) { context.translate(canvas.width, 0); context.scale(-1, 1); }
  context.drawImage(video, crop.x * vw, crop.y * vh, canvas.width, canvas.height, 0, 0, canvas.width, canvas.height);
  // Sharpness on a small copy of the middle of the frame, where the subject usually is.
  const size = 192;
  sharpCanvas.width = sharpCanvas.height = size;
  const small = sharpCanvas.getContext('2d', { willReadFrequently: true });
  const side = Math.min(canvas.width, canvas.height) * 0.6;
  small.drawImage(canvas, (canvas.width - side) / 2, (canvas.height - side) / 2, side, side, 0, 0, size, size);
  const sharp = sharpness(toGray(small.getImageData(0, 0, size, size).data), size, size);
  return { canvas, sharp, people: lastAnalysis?.people || [], shake: sensors.state.shake, view: lastView };
}
function ensureSegmenter() {
  if (segmenter) return Promise.resolve(segmenter);
  segmenterLoading ??= loadSegmenter().then((model) => { segmenter = model; return model; })
    .catch((error) => { console.warn('Segmentation unavailable', error); toast('Portrait blur is unavailable on this device.'); return null; })
    .finally(() => { segmenterLoading = null; });
  return segmenterLoading;
}
// A full-sensor photo via ImageCapture (Chrome on Android), cropped to the photo shape. Null where unavailable.
async function fullResCapture(generation) {
  if (typeof ImageCapture === 'undefined' || !track) return null;
  try {
    const blob = await new ImageCapture(track).takePhoto();
    if (generation !== cameraGeneration) return null;
    const bitmap = await createImageBitmap(blob);
    // The video can be a centred crop of the sensor (16:9 from 4:3), and the photo may come back in sensor
    // orientation. Match the video's view first, then the photo shape; if orientations differ, use the video.
    const videoAspect = video.videoWidth / video.videoHeight, photoAspect = bitmap.width / bitmap.height;
    if ((videoAspect > 1) !== (photoAspect > 1)) { bitmap.close?.(); return null; }
    const view = cropRect(bitmap.width, bitmap.height, videoAspect);
    const area = { x: view.x + crop.x * view.w, y: view.y + crop.y * view.h, w: crop.w * view.w, h: crop.h * view.h };
    const canvas = frameCanvases[0];
    canvas.width = Math.round(area.w * bitmap.width);
    canvas.height = Math.round(area.h * bitmap.height);
    const context = canvas.getContext('2d');
    context.setTransform(1, 0, 0, 1, 0, 0);
    if (isFront() && settings.mirrorSave) { context.translate(canvas.width, 0); context.scale(-1, 1); }
    context.drawImage(bitmap, area.x * bitmap.width, area.y * bitmap.height, canvas.width, canvas.height, 0, 0, canvas.width, canvas.height);
    bitmap.close?.();
    return { canvas, sharp: 0, people: lastAnalysis?.people || [], shake: sensors.state.shake, view: lastView, fullRes: true };
  } catch (error) {
    console.warn('Full-resolution capture failed; using the video frame', error);
    return null;
  }
}
// Night mode: average up to 8 frames while nothing moves. Capped at 1600 px to keep memory reasonable on phones.
async function nightCapture(generation) {
  const vw = video.videoWidth, vh = video.videoHeight;
  const fullW = Math.round(crop.w * vw), fullH = Math.round(crop.h * vh);
  const scale = Math.min(1, 1600 / Math.max(fullW, fullH));
  const canvas = frameCanvases[0];
  canvas.width = Math.round(fullW * scale);
  canvas.height = Math.round(fullH * scale);
  const context = canvas.getContext('2d', { willReadFrequently: true });
  if (!context) return null;
  const mirror = isFront() && settings.mirrorSave;
  const stack = createStack(canvas.width * canvas.height * 4);
  let reference = null;
  for (let index = 0; index < 8; index++) {
    if (index) await wait(80);
    if (!track || generation !== cameraGeneration) break;
    context.setTransform(mirror ? -1 : 1, 0, 0, 1, mirror ? canvas.width : 0, 0);
    context.drawImage(video, crop.x * vw, crop.y * vh, fullW, fullH, 0, 0, canvas.width, canvas.height);
    const pixels = context.getImageData(0, 0, canvas.width, canvas.height).data;
    // Movement is judged on block averages, which ignore sensor noise.
    const summary = blockMeans(pixels, canvas.width, canvas.height);
    if (!reference) reference = summary;
    else if (blockDifference(reference, summary) > 5) break; // Something moved: stop before it smears.
    stack.add(pixels);
  }
  if (!stack.count) return null;
  context.setTransform(1, 0, 0, 1, 0, 0);
  context.putImageData(new ImageData(stack.result(nightGain(stack.mean(), stack.count)), canvas.width, canvas.height), 0, 0);
  return { canvas, sharp: 0, people: lastAnalysis?.people || [], shake: sensors.state.shake, view: lastView, stacked: stack.count };
}
const wait = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
async function capture(reason = 'manual') {
  if (!track || video.readyState < 2 || capturing || document.querySelector('dialog[open]')) return;
  capturing = true;
  handsDown = false; // Arms up in the photo shouldn't immediately start the raised-hand timer.
  const generation = cameraGeneration;
  const sceneAtCapture = scene();
  // How far to rotate the saved photo to level it, measured as the shutter is pressed.
  let levelBy = 0;
  if (settings.autoStraighten && sceneAtCapture !== 'concert') {
    if (sensors.state.known) levelBy = straightenAngle(sensors.state.roll, { rawFront: isFront() && !settings.mirrorSave });
    else if (sceneAtCapture === 'scenery' && horizon && horizonSeen >= 3) levelBy = straightenAngle(-horizon.tilt, { rawFront: isFront() && settings.mirrorSave });
  }
  lastCapture = performance.now();
  try {
    if (settings.blinkGuard && someoneBlinking()) {
      const started = performance.now();
      while (someoneBlinking() && performance.now() - started < 900) await wait(60);
    }
    // Front camera in low light: light the face with a white screen while the burst is taken.
    const faceLevel = lastAnalysis?.assessment?.issues?.some((issue) => ['faceDark', 'backlit', 'dark'].includes(issue.id));
    const useScreenFlash = isFront() && settings.screenFlash && (faceLevel || (frameLight && frameLight.mean < 70));
    if (useScreenFlash) {
      $('screen-flash').hidden = false;
      await wait(450); // Give auto-exposure time to adjust to the extra light.
    } else {
      const flash = $('flash');
      flash.classList.remove('on');
      void flash.offsetWidth;
      flash.classList.add('on');
    }
    vibrate(30);
    if (settings.sounds) sounds.shutter();
    // Dark and steady: stack frames to cut noise. Otherwise best of burst, keeping only the best frame so far.
    // Full resolution (Android): one photo from the whole sensor instead of video frames.
    let best = settings.fullRes ? await fullResCapture(generation) : null, kept = best ? 1 : 0;
    const night = !best && settings.nightMode && sceneAtCapture !== 'concert' && frameLight && frameLight.mean < 55 && sensors.state.shake < 0.35;
    const frames = best ? 0 : night ? 0 : settings.burst ? 4 : 1;
    if (night) { best = await nightCapture(generation); kept = best?.stacked || 0; }
    // Too much movement to stack: fall back to a normal burst at full size.
    if (best && best.stacked < 3) { best = null; kept = 0; }
    const burstFrames = night && !best ? (settings.burst ? 4 : 1) : frames;
    for (let index = 0; index < burstFrames; index++) {
      if (index) await wait(170);
      // Stop if the camera changed (flip, lens, tab hidden): never mix frames from two cameras.
      if (!track || generation !== cameraGeneration) break;
      const spare = frameCanvases.find((canvas) => canvas !== best?.canvas);
      const candidate = grabFrame(spare);
      if (!candidate) break;
      kept++;
      if (!best || bestShot([best, candidate]) === 1) best = candidate;
    }
    $('screen-flash').hidden = true;
    if (!best) { toast('The camera changed before the photo was taken. Try again.'); return; }
    let output = best.canvas, blurred = false;
    if (settings.portraitBlur && profiles[sceneAtCapture]?.people && best.people.length) {
      try {
        const model = await ensureSegmenter();
        if (model) { output = blurBackground(best.canvas, model.segment); blurred = true; }
      } catch (error) { console.warn('Background blur failed', error); }
    }
    if (levelBy) {
      const level = straighten(output, levelBy);
      if (output !== best.canvas) output.width = output.height = 0;
      output = level;
    }
    const blob = await new Promise((resolve) => output.toBlob(resolve, 'image/jpeg', 0.92));
    if (!blob) { if (output !== best.canvas) output.width = output.height = 0; toast('Could not capture that frame. Try again.'); return; }
    const view = best.view;
    const notes = view?.current ? [view.current.text, ...view.others.slice(0, 2).map((issue) => issue.text)] : [];
    const blinked = best.people.some((person) => person.face?.hasBlendshapes && person.face.blink > 0.55 && person.face.blinkMax > 0.6);
    if (blinked) notes.unshift('Someone may have blinked');
    if (best.shake > 0.8) notes.unshift('The phone was moving: this may be blurred');
    if (best.stacked > 1) notes.unshift(`Night mode: ${best.stacked} frames combined`);
    if (best.fullRes) notes.unshift(`Full resolution: ${best.canvas.width}×${best.canvas.height}`);
    if (output !== best.canvas) output.width = output.height = 0;
    if (levelBy) notes.unshift(`Straightened by ${Math.abs(levelBy).toFixed(1)}°`);
    // Remember where the main face was (in saved-photo coordinates) for Reframe later.
    const head = mainSubject(best.people)?.head, flip = isFront() && settings.mirrorSave;
    const yaw = mainSubject(best.people)?.face?.yaw || 0;
    const subject = head ? { eyeY: head.eyeY, top: head.top, x: flip ? 1 - head.x : head.x, yaw: flip ? -yaw : yaw } : null;
    // After straightening, move the face position the same way so Reframe still lines up.
    let stored = subject;
    if (subject && levelBy) {
      const w = best.canvas.width, h = best.canvas.height;
      const eye = straightenPoint({ x: subject.x, y: subject.eyeY }, levelBy, w, h), top = straightenPoint({ x: subject.x, y: subject.top }, levelBy, w, h);
      stored = { ...subject, x: eye.x, eyeY: eye.y, top: top.y };
    }
    // Shot list: tick off what this capture covers.
    const captured = mainSubject(best.people);
    const matchedPose = poseMatches.length > 0 && poseMatches.every((match) => match.score >= 80);
    const summary = summariseShot({ subject: captured, people: best.people, device: sensors.state, objects, horizon: horizonSeen >= 3 ? horizon : null, poseMatched: matchedPose });
    const done = shotsDone.get(sceneAtCapture) || new Set();
    const fresh = shotsFor(sceneAtCapture, summary).filter((id) => !done.has(id));
    fresh.forEach((id) => done.add(id));
    shotsDone.set(sceneAtCapture, done);
    // A review for the viewer, and the next shot to suggest live.
    const withPeople = Boolean(profiles[sceneAtCapture]?.people);
    const review = reviewShot({
      scene: sceneAtCapture, issues: view ? [view.current, ...view.others].filter(Boolean) : [], score: view?.score ?? null,
      checklist: withPeople ? flatteringChecklist({ subject: captured, device: sensors.state, frontCamera: isFront() }) : [],
      shake: best.shake, blinked, people: withPeople, light: withPeople ? captured?.face : true, you: youAreSubject(), done, count: store.photos.length,
    });
    lastReview = review;
    nextIdea = review.next && !blinked && best.shake <= 0.8 ? { ...review.next, scene: sceneAtCapture, you: youAreSubject(), front: isFront(), until: performance.now() + 15000 } : null;
    await store.add(blob, { scene: sceneAtCapture, score: view?.score ?? null, notes, reason, width: best.canvas.width, height: best.canvas.height, burst: kept, blurred, subject: stored, review });
    // A suggested pose that was matched for this shot: suggest a different one next time.
    if (suggestedPose && matchedPose) {
      usedSuggestions.push(suggestedPose);
      if (activePose === suggestedPose) activePose = null;
      suggestedPose = null;
      framedSince = 0;
      renderPoseTray();
    }
    const list = SHOT_LISTS[sceneAtCapture] || [];
    if (blinked) toast('Someone may have blinked. Take another?', 2200);
    else if (fresh.length && list.length) toast(`Shot list ✓ ${list.find((item) => item.id === fresh[0]).label} (${done.size}/${list.length})`, 2200);
    else if (best.shake > 0.8) toast('The phone was moving. Hold still and take another?', 2200);
    else if (reason === 'auto') toast('Auto-captured', 1200);
    else if (reason === 'smile') toast('Smile!', 1000);
    else if (best.stacked > 1) toast(`Night mode: combined ${best.stacked} frames`, 1400);
    else if (kept > 1) toast(`Kept the best of ${kept}`, 1100);
  } catch (error) {
    console.warn(error);
    toast('Could not save that photo. Try again.');
  } finally {
    capturing = false;
    $('screen-flash').hidden = true;
    for (const canvas of frameCanvases) canvas.width = canvas.height = 0;
  }
}

// ---------- Tips sheet ----------
function renderTips() {
  const current = scene();
  const info = scenes[current];
  if (!info) return;
  $('find-light').hidden = !profiles[current]?.people;
  $('tips-title').textContent = `${SCENE_NAMES[current]} tips`;
  $('scene-frame').textContent = info.frame;
  $('scene-tips').replaceChildren(...info.tips.map((text) => Object.assign(document.createElement('li'), { textContent: text })));
  $('scene-resources').replaceChildren(...(sceneResources[current] || []).map((key) => {
    const item = document.createElement('li');
    const link = Object.assign(document.createElement('a'), { href: resources[key].url, target: '_blank', rel: 'noopener noreferrer', textContent: resources[key].label });
    item.append(link);
    return item;
  }));
  renderLiveIssues(lastAnalysis?.assessment);
  const done = shotsDone.get(current) || new Set();
  const list = SHOT_LISTS[current] || [];
  $('shot-list').replaceChildren(...(list.length ? list.map((item) => Object.assign(document.createElement('li'), {
    className: done.has(item.id) ? 'done' : '', textContent: `${done.has(item.id) ? '✓' : '○'} ${item.label}`,
  })) : [Object.assign(document.createElement('li'), { textContent: 'No shot list for this mode.' })]));
}
function renderFlattering() {
  const people = profiles[scene()]?.people && !profiles[scene()]?.group;
  $('flattering-section').hidden = !people;
  if (!people) return;
  const device = { ...sensors.state, pitch: isFront() ? -sensors.state.pitch : sensors.state.pitch };
  const list = flatteringChecklist({ subject: lastAnalysis?.subject, device, frontCamera: isFront() });
  $('flattering-list').replaceChildren(...list.map((item) => Object.assign(document.createElement('li'), {
    className: item.state === true ? 'done' : item.state === null ? 'unknown' : '',
    textContent: `${item.state === true ? '✓' : item.state === null ? '·' : '○'} ${item.label}`,
  })));
}
function renderLiveIssues(assessment) {
  renderFlattering();
  const issues = assessment?.issues || [];
  $('live-issues').replaceChildren(...(issues.length ? issues.map((issue) => {
    const item = document.createElement('li');
    const text = document.createElement('b');
    text.textContent = issue.text;
    item.append(text);
    if (WHY[issue.id]) item.append(document.createElement('br'), WHY[issue.id]);
    return item;
  }) :
    [Object.assign(document.createElement('li'), { textContent: track ? 'Nothing to fix right now.' : 'Start the camera for live checks.' })]));
}

// ---------- Optional photo-type model (food, pets, concerts) ----------
async function enableSmartScenes() {
  if (classifier || classifierLoading) return;
  classifierLoading = true;
  $('smart-status').textContent = 'Downloading the photo-type model… You can keep shooting.';
  try {
    classifier = await loadSceneClassifier((progress) => {
      if (progress.status === 'progress') $('smart-status').textContent = `Downloading photo-type model: ${Math.round(progress.progress || 0)}%`;
    });
    $('smart-status').textContent = 'Photo-type model ready. In Auto, scenes without people are recognised as food, pets, concerts or scenery.';
  } catch {
    settings.smartScenes = false;
    save();
    $('smart-scenes').checked = false;
    $('smart-status').textContent = 'The photo-type model could not load on this device or connection.';
  } finally {
    classifierLoading = false;
  }
}
async function runClip(now) {
  if (!classifier || clipBusy || now - lastClip < 2500 || !track) return;
  clipBusy = true;
  lastClip = now;
  try {
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = 224;
    const context = canvas.getContext('2d');
    const bounds = frameBounds(video.videoWidth, video.videoHeight);
    context.fillStyle = '#808080';
    context.fillRect(0, 0, 224, 224);
    context.drawImage(video, bounds.x, bounds.y, bounds.width, bounds.height);
    const result = chooseScene(await classifier(canvas), isFront() ? 'user' : 'environment');
    const people = ['portrait', 'outfit', 'group', 'selfie', 'groupSelfie'];
    clipCandidate = stabilizeScene(clipCandidate, result && !people.includes(result) ? result : null);
    if (clipCandidate.count >= 2) clipScene = clipCandidate.scene;
  } catch { /* keep the previous estimate */ } finally {
    clipBusy = false;
  }
}

// ---------- Events ----------
const bound = {}; // setting key -> checkbox id
function bindToggle(id, key, onChange) {
  bound[key] = id;
  const input = $(id);
  input.checked = Boolean(settings[key]);
  input.addEventListener('change', () => { settings[key] = input.checked; save(); syncQuick(); onChange?.(input.checked); });
}
function syncQuick() {
  setPressed('toggle-guides', settings.showSkeleton);
  setPressed('toggle-blur', settings.portraitBlur);
  $('portrait-blur').checked = settings.portraitBlur;
  setPressed('toggle-voice', settings.voice);
  setPressed('toggle-auto', settings.autoCapture);
  $('toggle-timer').textContent = Number(settings.timer) ? `Timer ${settings.timer}s` : 'Timer off';
  setPressed('toggle-timer', Number(settings.timer) > 0);
  $('grid').hidden = settings.gridType === 'off';
  $('grid').dataset.type = settings.gridType;
  $('grid-select').value = settings.gridType;
  $('show-skeleton').checked = settings.showSkeleton;
  $('voice').checked = settings.voice;
  $('auto-capture').checked = settings.autoCapture;
  $('timer-select').value = String(settings.timer);
  $('aspect-select').value = settings.aspect;
  $('quality-select').value = settings.quality;
}

// Running as an installed app? (Fullscreen API also makes display-mode: fullscreen match, so exclude that.)
function isInstalled() {
  return matchMedia('(display-mode: standalone)').matches || navigator.standalone === true ||
    (matchMedia('(display-mode: fullscreen)').matches && !document.fullscreenElement);
}
// Hide the browser's bars where the Fullscreen API allows it (not on iPhone; installing as an app does that there).
function enterFullscreen() {
  const standalone = isInstalled();
  if (!settings.fullscreenStart || standalone || document.fullscreenElement) return;
  document.documentElement.requestFullscreen?.({ navigationUI: 'hide' }).catch(() => {});
}
let installEvent = null;
function setupInstall() {
  const standalone = isInstalled();
  const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1);
  $('install-help').textContent = standalone ? 'Running as an installed app.' :
    ios ? 'To use it like an app, full screen: tap Share, then Add to Home Screen.' : '';
  window.addEventListener('beforeinstallprompt', (event) => {
    event.preventDefault();
    installEvent = event;
    $('install-app').hidden = false;
  });
  $('install-app').addEventListener('click', async () => {
    if (!installEvent) return;
    installEvent.prompt();
    await installEvent.userChoice.catch(() => {});
    installEvent = null;
    $('install-app').hidden = true;
  });
  window.addEventListener('appinstalled', () => { $('install-app').hidden = true; $('install-help').textContent = 'Installed. Open Camposure from your home screen.'; });
}

async function start() {
  enterFullscreen();
  sounds.unlock();
  $('start').disabled = true;
  $('start-status').textContent = 'Starting the camera…';
  sensors.start();
  const ok = await startCamera();
  $('start').disabled = false;
  if (!ok) return;
  ensureVision();
  if (settings.smartScenes) enableSmartScenes();
  let seen = false;
  try { seen = localStorage.getItem('camposure.onboarded') === '1'; localStorage.setItem('camposure.onboarded', '1'); } catch { /* ignore */ }
  if (!seen) {
    const standalone = isInstalled();
    $('coach-ios').hidden = standalone || !/iPhone|iPod/.test(navigator.userAgent);
    $('coach').showModal();
  }
}

function init() {
  $('version').textContent = `Version ${VERSION}. Tracking by MediaPipe (Apache 2.0).`;
  renderModes();
  renderTips();
  syncQuick();
  $('start').addEventListener('click', start);
  // Taps keep audio allowed (iOS can interrupt it after switching apps).
  for (const element of [$('shutter'), frameEl]) element.addEventListener('pointerdown', () => sounds.unlock());
  $('shutter').addEventListener('click', () => {
    // The shutter stops a running countdown or timer series rather than starting another.
    if (countdownTimer || seriesToken) { cancelCountdown(); toast('Self-timer cancelled', 1200); return; }
    const seconds = Number(settings.timer) || 0;
    if (seconds) startCountdown(seconds); else capture('manual');
  });
  $('flip').addEventListener('click', async () => {
    if (capturing) return;
    cancelCountdown();
    settings.facing = isFront() ? 'environment' : 'user';
    save();
    const offerRear = settings.mode === 'selfie' && settings.facing === 'environment' && !settings.rearSelfie;
    if (settings.mode === 'selfie' && settings.facing === 'environment' && !settings.rearSelfie) settings.mode = 'portrait';
    renderModes();
    await startCamera();
    if (offerRear) toast('Selfie with the back camera?', 5000, { label: 'Talk me through it', run: () => setRearSelfie(true) });
  });
  $('camera-select').addEventListener('change', () => { if (!capturing) startCamera($('camera-select').value); });
  $('open-settings').addEventListener('click', () => $('settings').showModal());
  $('cue').addEventListener('click', () => { renderTips(); $('tips').showModal(); });
  $('reset-settings').addEventListener('click', () => {
    if (!confirm('Reset all settings to their defaults? Your photos are not affected.')) return;
    // Reset in place (no reload, so unsaved photos stay) and keep the photo-storage choice.
    const { keepPhotos, mode, facing } = settings;
    Object.assign(settings, defaults, { keepPhotos, mode, facing });
    save();
    for (const input of document.querySelectorAll('#settings input[type=checkbox]')) {
      const key = Object.keys(bound).find((name) => bound[name] === input.id);
      if (key) input.checked = Boolean(settings[key]);
    }
    syncQuick();
    layout();
    director.reset();
    window.speechSynthesis?.cancel();
    $('quality-select').dispatchEvent(new Event('change')); // Reload tracking to match the reset quality.
    toast('Settings reset', 1500);
  });
  $('find-light').addEventListener('click', () => {
    $('tips').close();
    if (!track) { toast('Start the camera first.'); return; }
    lightFinder = createLightFinder();
    finderView = null;
    toast('Hold the phone at face height and turn slowly on the spot', 3000);
  });
  $('reset-shots').addEventListener('click', () => { shotsDone.delete(scene()); renderTips(); });
  $('score').addEventListener('click', () => { renderTips(); $('tips').showModal(); });
  for (const id of ['open-about', 'open-about-welcome']) $(id).addEventListener('click', () => { $('settings').close(); $('about').showModal(); });
  for (const dialog of document.querySelectorAll('dialog')) {
    dialog.addEventListener('click', (event) => { if (event.target === dialog || event.target.closest('[data-close]')) dialog.close(); });
  }
  gallery = createGallery({ store, settings, toast, sceneNames: SCENE_NAMES });
  if (settings.keepPhotos) store.load();

  let lastPrompt = null;
  $('show-prompt').addEventListener('click', () => {
    // Pick for the moment: a laugh for a serious face, movement for a stiff pose.
    const face = lastAnalysis?.subject?.face, ids = new Set((lastAnalysis?.assessment?.issues || []).map((issue) => issue.id));
    const need = face?.hasBlendshapes && face.smile < 0.2 ? 'laugh' : ['square', 'arms', 'shoulders', 'weight'].some((id) => ids.has(id)) ? 'loosen' : null;
    lastPrompt = nextPrompt(scene(), lastPrompt, Math.random, need);
    const self = youAreSubject();
    toast(`${self ? 'Try' : 'Say'}: “${lastPrompt}”`, 6000);
    speak(lastPrompt, { force: true });
  });
  $('toggle-poses').addEventListener('click', () => togglePoseTray());
  $('close-poses').addEventListener('click', () => togglePoseTray(false));
  $('toggle-blur').addEventListener('click', () => {
    settings.portraitBlur = !settings.portraitBlur; save(); syncQuick();
    if (settings.portraitBlur) { ensureSegmenter(); toast('Portrait blur on: backgrounds behind people are softened in saved photos', 2400); }
  });
  $('toggle-guides').addEventListener('click', () => { settings.showSkeleton = !settings.showSkeleton; save(); syncQuick(); });
  $('toggle-voice').addEventListener('click', () => {
    settings.voice = !settings.voice; save(); syncQuick();
    if (settings.voice) speak('Voice directions on.', { force: true }); else window.speechSynthesis?.cancel();
  });
  $('toggle-auto').addEventListener('click', () => {
    settings.autoCapture = !settings.autoCapture; save(); syncQuick();
    toast(settings.autoCapture ? 'Auto-capture on: the photo is taken when the ring is full' : 'Auto-capture off', 2000);
  });
  $('toggle-timer').addEventListener('click', () => {
    settings.timer = { 0: 3, 3: 10, 10: 0 }[Number(settings.timer)] ?? 0; save(); syncQuick();
  });
  $('toggle-aspect').addEventListener('click', () => {
    const order = ['full', '3:4', '4:5', '1:1', '9:16'];
    settings.aspect = order[(order.indexOf(settings.aspect) + 1) % order.length]; save(); syncQuick(); layout(); director.reset();
  });
  $('aspect-select').addEventListener('change', () => { settings.aspect = $('aspect-select').value; save(); syncQuick(); layout(); director.reset(); });
  $('timer-select').addEventListener('change', () => { settings.timer = Number($('timer-select').value); save(); syncQuick(); });
  $('quality-select').addEventListener('change', async () => {
    settings.quality = $('quality-select').value; save();
    if (visionLoading) await visionLoading;
    if (vision) { const old = vision; vision = null; if (objectModel?.worker) objectModel = null; liveSegmenter = null; hideBlurPreview(); old.close(); }
    if (track) await ensureVision();
  });
  bindToggle('auto-capture', 'autoCapture');
  bindToggle('hand-trigger', 'handTrigger');
  bindToggle('blink-guard', 'blinkGuard');
  bindToggle('burst', 'burst');
  bindToggle('night-mode', 'nightMode');
  bindToggle('full-res', 'fullRes');
  $('full-res-row').hidden = typeof ImageCapture === 'undefined';
  bindToggle('zebra', 'zebra');
  bindToggle('timer-series', 'timerSeries');
  bindToggle('motion-arrows', 'motionArrows');
  bindToggle('auto-pose', 'autoPose', (on) => { suggestionsDismissed = false; if (!on && suggestedPose) { if (activePose === suggestedPose) selectPose(null); suggestedPose = null; } });
  // Tap the pose badge to dismiss a suggestion (no more suggestions in this mode) or clear a chosen pose.
  $('pose-badge').addEventListener('click', () => {
    if (suggestedPose) { suggestionsDismissed = true; toast('No more pose suggestions in this mode. Poses has them all.', 2200); }
    suggestedPose = null;
    selectPose(null);
    setPressed('toggle-poses', !$('pose-tray').hidden);
  });
  bindToggle('tracking-worker', 'trackingWorker');
  bindToggle('auto-straighten', 'autoStraighten');
  bindToggle('rear-selfie', 'rearSelfie', (on) => setRearSelfie(on));
  bindToggle('self-directed', 'selfDirected', (on) => {
    if (on && settings.rearSelfie) { settings.rearSelfie = false; $('rear-selfie').checked = false; save(); }
    director.reset();
    if (on && !settings.voice) { settings.voice = true; save(); syncQuick(); }
    toast(on ? 'In the shot: directions are spoken to you. Raise a hand to start the timer.' : 'Directing someone else', 2600);
  });
  bindToggle('sounds', 'sounds', (on) => { if (on) { sounds.unlock(); sounds.ready(); } });
  bindToggle('smile-shutter', 'smileShutter', (on) => toast(on ? 'Smile shutter on: the photo is taken when everyone smiles' : 'Smile shutter off', 2000));
  bindToggle('screen-flash-toggle', 'screenFlash');
  bindToggle('fullscreen-start', 'fullscreenStart', (on) => { if (on) enterFullscreen(); else if (document.fullscreenElement) document.exitFullscreen().catch(() => {}); });
  setupInstall();
  bindToggle('portrait-blur', 'portraitBlur', (on) => { if (on) ensureSegmenter(); });
  bindToggle('voice', 'voice');
  bindToggle('haptics', 'haptics');
  bindToggle('show-skeleton', 'showSkeleton');
  $('grid-select').addEventListener('change', () => { settings.gridType = $('grid-select').value; save(); syncQuick(); });
  bindToggle('show-level', 'showLevel');
  bindToggle('mirror-save', 'mirrorSave');
  bindToggle('camera-assist', 'cameraAssist', (on) => { if (on) { if (focusLocked) unlockFocus(); else applyContinuousModes(); } });
  bindToggle('keep-photos', 'keepPhotos', (on) => { store.setPersist(on); gallery.render(); });
  bindToggle('smart-scenes', 'smartScenes', (on) => { if (on) enableSmartScenes(); });
  if (settings.smartScenes) $('smart-status').textContent = 'The photo-type model loads when you start the camera.';
  $('exposure-range').addEventListener('input', () => {
    const range = exposureRange();
    if (!range) return;
    manualExposure = true;
    applyConstraint({ exposureCompensation: quantize(Number($('exposure-range').value), range) });
  });
  $('exposure-auto').addEventListener('click', () => {
    manualExposure = false;
    exposureBias = 0;
    $('exposure-range').value = 0;
    if (exposureRange()) applyConstraint({ exposureCompensation: quantize(0, exposureRange()) });
  });
  $('toggle-torch').addEventListener('click', async () => {
    torchOn = !torchOn;
    if (!(await applyConstraint({ torch: torchOn }))) { torchOn = false; toast('This camera could not turn on the torch.'); }
    setPressed('toggle-torch', torchOn);
  });
  $('zoom-range').addEventListener('input', () => setZoom(Number($('zoom-range').value)));

  // Tap to focus, pinch to zoom.
  const pointers = new Map();
  let pinchStart = null;
  let pressTimer = 0, pressStart = null, longPressed = false, swipeOrigin = null, lastTap = null;
  frameEl.addEventListener('pointerdown', (event) => {
    pointers.set(event.pointerId, event);
    swipeOrigin = pointers.size === 1 ? { x: event.clientX, y: event.clientY, at: performance.now() } : null;
    clearTimeout(pressTimer);
    longPressed = false;
    if (pointers.size === 1) {
      pressStart = { x: event.clientX, y: event.clientY };
      pressTimer = setTimeout(() => { longPressed = true; lockFocus(event); }, 600);
    } else pressStart = null;
    if (pointers.size === 2 && zoomRange()) {
      const [a, b] = [...pointers.values()];
      pinchStart = { distance: Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY), zoom: track.getSettings().zoom || 1 };
    }
  });
  frameEl.addEventListener('pointermove', (event) => {
    if (!pointers.has(event.pointerId)) return;
    pointers.set(event.pointerId, event);
    if (pressStart && Math.hypot(event.clientX - pressStart.x, event.clientY - pressStart.y) > 12) { clearTimeout(pressTimer); pressStart = null; }
    if (pinchStart && pointers.size === 2) {
      const [a, b] = [...pointers.values()];
      const distance = Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY);
      setZoom(pinchStart.zoom * distance / pinchStart.distance);
    }
  });
  const release = (event) => {
    const wasPinch = Boolean(pinchStart);
    pointers.delete(event.pointerId);
    if (pointers.size < 2) pinchStart = null;
    clearTimeout(pressTimer);
    // Swipe left/right across the picture: next/previous mode, like a camera app.
    if (!wasPinch && !longPressed && swipeOrigin && event.type === 'pointerup' && pointers.size === 0) {
      const dx = event.clientX - swipeOrigin.x, dy = event.clientY - swipeOrigin.y;
      if (Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy) * 1.5 && performance.now() - swipeOrigin.at < 700) {
        const index = MODES.findIndex((mode) => mode.id === settings.mode) + (dx < 0 ? 1 : -1);
        if (index >= 0 && index < MODES.length) selectMode(MODES[index].id);
        swipeOrigin = pressStart = null;
        return;
      }
    }
    if (!wasPinch && !longPressed && pressStart && event.type === 'pointerup' && pointers.size === 0) {
      // Double tap switches cameras; a single tap focuses (or releases a focus lock).
      const now = performance.now();
      if (lastTap && now - lastTap.at < 250 && Math.hypot(event.clientX - lastTap.x, event.clientY - lastTap.y) < 40 && !$('flip').disabled) {
        lastTap = null;
        $('flip').click();
      } else if (focusLocked) {
        lastTap = null; // A tap that releases the lock never starts a double-tap.
        unlockFocus();
      } else {
        lastTap = { x: event.clientX, y: event.clientY, at: now };
        tapFocus(event);
      }
    }
    pressStart = null;
    swipeOrigin = null;
  };
  frameEl.addEventListener('pointerup', release);
  frameEl.addEventListener('pointercancel', release);
  stage.addEventListener('click', (event) => { if (app.dataset.state === 'stopped' && event.target !== $('cue')) start(); });

  document.addEventListener('keydown', (event) => {
    if (document.querySelector('dialog[open]') || app.dataset.state === 'idle') return;
    // Let focused controls handle their own keys; shortcuts only apply to the camera view itself.
    if (event.target.closest?.('button, a, select, input, summary') || event.repeat) return;
    if (event.key === ' ' || event.key === 'Enter') { event.preventDefault(); $('shutter').click(); }
    // Single-letter shortcuts for keyboards: Poses, Timer, Auto, Voice, Guides, Help (tips).
    const shortcut = { s: 'show-prompt', p: 'toggle-poses', t: 'toggle-timer', a: 'toggle-auto', v: 'toggle-voice', g: 'toggle-guides', h: 'cue' }[event.key.toLowerCase()];
    if (shortcut && !event.metaKey && !event.ctrlKey && !event.altKey) $(shortcut).click();
    if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
      const index = MODES.findIndex((mode) => mode.id === settings.mode) + (event.key === 'ArrowRight' ? 1 : -1);
      selectMode(MODES[(index + MODES.length) % MODES.length].id);
    }
  });
  window.addEventListener('resize', layout);
  screen.orientation?.addEventListener?.('change', () => setTimeout(layout, 200));
  video.addEventListener('resize', layout);
  document.addEventListener('visibilitychange', async () => {
    if (document.hidden) {
      if (track || cameraStarting) {
        // Remember zoom and torch so the camera comes back as it was.
        resumeState = { zoom: track?.getSettings().zoom, torch: torchOn, facing: currentFacing };
        resumeOnVisible = true; pendingStart = null; stopCamera();
      }
    } else if (resumeOnVisible) {
      resumeOnVisible = false;
      const restore = resumeState;
      resumeState = null;
      if (await startCamera() && restore && restore.facing === currentFacing) {
        if (Number.isFinite(restore.zoom) && zoomRange()) await setZoom(restore.zoom);
        if (restore.torch && capabilities.torch && await applyConstraint({ torch: true })) { torchOn = true; setPressed('toggle-torch', true); }
      }
    }
  });
  if ('serviceWorker' in navigator && location.protocol === 'https:') navigator.serviceWorker.register('./sw.js').catch(() => {});
  layout();
}

// Long press: meter and focus on a point, then hold focus and exposure there.
async function lockFocus(event) {
  if (!track) return;
  const generation = cameraGeneration;
  vibrate(20);
  // Moving an existing lock: let the camera meter and focus again first.
  if (focusLocked) { focusLocked = false; $('lock-badge').hidden = true; await applyContinuousModes(); }
  await tapFocus(event);
  await wait(700);
  if (generation !== cameraGeneration || !track) return;
  const locked = [];
  for (const name of ['focusMode', 'exposureMode', 'whiteBalanceMode']) {
    if (capabilities[name]?.includes?.('manual') && await applyConstraint({ [name]: 'manual' })) locked.push(name);
  }
  if (generation !== cameraGeneration) return;
  if (!locked.length) { toast('This camera can’t lock focus and exposure from the browser.'); return; }
  focusLocked = true;
  $('lock-badge').hidden = false;
  toast(`${locked.includes('exposureMode') ? 'Exposure and focus' : 'Focus'} locked. Tap the picture to unlock.`, 2200);
}
async function unlockFocus() {
  focusLocked = false;
  $('lock-badge').hidden = true;
  await applyContinuousModes();
  toast('Focus and exposure unlocked', 1200);
}

async function tapFocus(event) {
  if (!track) return;
  const rect = frameEl.getBoundingClientRect();
  let x = (event.clientX - rect.left) / rect.width;
  const y = (event.clientY - rect.top) / rect.height;
  const ring = $('focus-ring');
  ring.style.left = `${x * 100}%`;
  ring.style.top = `${y * 100}%`;
  ring.hidden = false;
  ring.style.animation = 'none';
  void ring.offsetWidth;
  ring.style.animation = '';
  setTimeout(() => { ring.hidden = true; }, 800);
  if (isFront()) x = 1 - x;
  if (capabilities.pointsOfInterest) {
    lastAssist = performance.now() + 4000; // Hold the user's point for a few seconds.
    await applyConstraint({ pointsOfInterest: [{ x: crop.x + x * crop.w, y: crop.y + y * crop.h }] });
  }
}

init();
