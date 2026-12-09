// Live portrait-blur preview: draws the camera picture with the background blurred, using a person mask
// from segmentation. WebGL, so it costs little; if WebGL is missing, the preview is simply not shown.
const VERTEX = `
attribute vec2 position;
varying vec2 uv;
void main() { uv = position * 0.5 + 0.5; gl_Position = vec4(position, 0.0, 1.0); }`;

const FRAGMENT = `
precision mediump float;
varying vec2 uv;
uniform sampler2D frame;
uniform sampler2D mask;
uniform vec4 crop;       // x, y, w, h of the visible part of the video (0..1)
uniform float mirrored;  // 1.0 when the preview is mirrored
uniform vec2 radius;     // blur radius in texture units
void main() {
  vec2 view = vec2(mirrored > 0.5 ? 1.0 - uv.x : uv.x, 1.0 - uv.y);
  vec2 p = crop.xy + view * crop.zw;
  vec4 sharp = texture2D(frame, p);
  // A 16-tap disc blur: cheap and smooth enough for a preview.
  vec4 blurred = vec4(0.0);
  for (int i = 0; i < 16; i++) {
    float a = float(i) * 2.39996;           // Golden-angle spiral.
    float r = sqrt(float(i) + 0.5) / 4.0;
    blurred += texture2D(frame, p + vec2(cos(a), sin(a)) * r * radius);
  }
  blurred /= 16.0;
  float person = smoothstep(0.25, 0.75, texture2D(mask, p).r);
  gl_FragColor = vec4(mix(blurred.rgb, sharp.rgb, person), 1.0);
}`;

export function createBlurPreview(canvas) {
  const gl = canvas.getContext('webgl', { premultipliedAlpha: false, preserveDrawingBuffer: false });
  if (!gl) return null;
  const compile = (type, source) => {
    const shader = gl.createShader(type);
    gl.shaderSource(shader, source);
    gl.compileShader(shader);
    if (!gl.getShaderParameter(shader, gl.COMPILE_STATUS)) throw new Error(gl.getShaderInfoLog(shader));
    return shader;
  };
  const program = gl.createProgram();
  gl.attachShader(program, compile(gl.VERTEX_SHADER, VERTEX));
  gl.attachShader(program, compile(gl.FRAGMENT_SHADER, FRAGMENT));
  gl.linkProgram(program);
  if (!gl.getProgramParameter(program, gl.LINK_STATUS)) throw new Error(gl.getProgramInfoLog(program));
  gl.useProgram(program);
  const buffer = gl.createBuffer();
  gl.bindBuffer(gl.ARRAY_BUFFER, buffer);
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), gl.STATIC_DRAW);
  const position = gl.getAttribLocation(program, 'position');
  gl.enableVertexAttribArray(position);
  gl.vertexAttribPointer(position, 2, gl.FLOAT, false, 0, 0);
  const texture = (unit) => {
    const t = gl.createTexture();
    gl.activeTexture(gl.TEXTURE0 + unit);
    gl.bindTexture(gl.TEXTURE_2D, t);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MAG_FILTER, gl.LINEAR);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE);
    gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE);
    return t;
  };
  const frameTexture = texture(0), maskTexture = texture(1);
  gl.uniform1i(gl.getUniformLocation(program, 'frame'), 0);
  gl.uniform1i(gl.getUniformLocation(program, 'mask'), 1);
  const uCrop = gl.getUniformLocation(program, 'crop'), uMirror = gl.getUniformLocation(program, 'mirrored'), uRadius = gl.getUniformLocation(program, 'radius');
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  return {
    /** Upload a new mask (Uint8Array, one byte per pixel, 255 = person). */
    setMask(mask, width, height) {
      gl.activeTexture(gl.TEXTURE1);
      gl.bindTexture(gl.TEXTURE_2D, maskTexture);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.LUMINANCE, width, height, 0, gl.LUMINANCE, gl.UNSIGNED_BYTE, mask);
    },
    /** Draw the current video frame. crop: visible part of the video; mirrored: selfie preview. */
    draw(video, crop, mirrored) {
      const ratio = Math.min(window.devicePixelRatio || 1, 2);
      const width = Math.round(canvas.clientWidth * ratio), height = Math.round(canvas.clientHeight * ratio);
      if (canvas.width !== width || canvas.height !== height) { canvas.width = width; canvas.height = height; }
      gl.viewport(0, 0, width, height);
      gl.activeTexture(gl.TEXTURE0);
      gl.bindTexture(gl.TEXTURE_2D, frameTexture);
      gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGB, gl.RGB, gl.UNSIGNED_BYTE, video);
      gl.uniform4f(uCrop, crop.x, crop.y, crop.w, crop.h);
      gl.uniform1f(uMirror, mirrored ? 1 : 0);
      // About 1.8% of the short side, like the saved photo's blur.
      const short = Math.min(video.videoWidth, video.videoHeight) || 1;
      gl.uniform2f(uRadius, (short * 0.018) / (video.videoWidth || 1), (short * 0.018) / (video.videoHeight || 1));
      gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    },
  };
}
