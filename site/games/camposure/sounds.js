// Short synthesised sounds: shutter click and countdown beeps. No audio files.
export function createSounds() {
  let context = null;
  const ensure = () => {
    if (!context) {
      const Audio = window.AudioContext || window.webkitAudioContext;
      if (!Audio) return null;
      context = new Audio();
    }
    // 'suspended' or WebKit's 'interrupted' (after a call or switching apps).
    if (context.state !== 'running') context.resume().catch(() => {});
    return context;
  };
  function tone({ frequency = 880, duration = 0.08, type = 'sine', volume = 0.18, slide = 0 }) {
    const audio = ensure();
    if (!audio) return;
    const now = audio.currentTime;
    const oscillator = audio.createOscillator();
    const gain = audio.createGain();
    oscillator.type = type;
    oscillator.frequency.setValueAtTime(frequency, now);
    if (slide) oscillator.frequency.exponentialRampToValueAtTime(frequency * slide, now + duration);
    gain.gain.setValueAtTime(volume, now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + duration);
    oscillator.connect(gain).connect(audio.destination);
    oscillator.start(now);
    oscillator.stop(now + duration + 0.02);
  }
  function noise(duration = 0.05, volume = 0.25) {
    const audio = ensure();
    if (!audio) return;
    const buffer = audio.createBuffer(1, Math.ceil(audio.sampleRate * duration), audio.sampleRate);
    const data = buffer.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / data.length) ** 3;
    const source = audio.createBufferSource();
    const gain = audio.createGain();
    gain.gain.value = volume;
    source.buffer = buffer;
    source.connect(gain).connect(audio.destination);
    source.start();
  }
  return {
    /** Call from a tap so browsers allow audio later. */
    unlock() { ensure(); },
    shutter() { noise(0.045, 0.3); setTimeout(() => noise(0.035, 0.18), 70); },
    tick() { tone({ frequency: 880, duration: 0.07 }); },
    go() { tone({ frequency: 1320, duration: 0.18 }); },
    ready() { tone({ frequency: 660, duration: 0.08, volume: 0.1 }); setTimeout(() => tone({ frequency: 990, duration: 0.1, volume: 0.1 }), 90); },
  };
}
