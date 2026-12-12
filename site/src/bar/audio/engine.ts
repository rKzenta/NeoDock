/**
 * The bar's one shared AudioContext. Graph:
 *
 *   music ┐
 *   rain  ├─> master (volume) ─> fade (on/off) ─> soft limiter ─> speakers
 *   neon  │
 *   room  ┘
 *
 * Everything is synthesized; nothing is downloaded. Browsers only allow sound after a user gesture, so the engine is
 * created lazily by `getEngine()` from inside one.
 */

export const CHANNELS = ["music", "rain", "neon", "room"] as const;
export type Channel = (typeof CHANNELS)[number];

export interface Engine {
  ctx: AudioContext;
  /** Volume set by the master slider. */
  master: GainNode;
  /** On/off fade, kept apart from the master volume. */
  fade: GainNode;
  buses: Record<Channel, GainNode>;
  /** 2 s of white noise and 4 s of pink noise, shared by every noisy voice. */
  white: AudioBuffer;
  pink: AudioBuffer;
}

let engine: Engine | null = null;

export function getEngine(): Engine {
  if (!engine) engine = createEngine();
  return engine;
}

/** The engine if it has been started, without starting it. */
export function peekEngine(): Engine | null {
  return engine;
}

/** Slider position (0..1) to gain: a squared taper, so the middle of a slider sounds like the middle. */
export const taper = (v: number) => Math.max(0, Math.min(1, v)) ** 2;

/** Glide an AudioParam to a value without clicks, cancelling whatever was scheduled on it. */
export function glide(param: AudioParam, value: number, ctx: BaseAudioContext, timeConstant = 0.05) {
  const t = ctx.currentTime;
  param.cancelScheduledValues(t);
  param.setValueAtTime(param.value, t);
  param.setTargetAtTime(value, t, timeConstant);
}

export const mtof = (midi: number) => 440 * 2 ** ((midi - 69) / 12);

/** A looping buffer source on a shared buffer, started at a random offset so two uses never line up. */
export function loopSource(ctx: BaseAudioContext, buffer: AudioBuffer) {
  const src = ctx.createBufferSource();
  src.buffer = buffer;
  src.loop = true;
  src.start(0, Math.random() * buffer.duration);
  return src;
}

/** A constant-ish oscillator (LFO or drone). */
export function osc(ctx: BaseAudioContext, frequency: number, type: OscillatorType = "sine") {
  const o = ctx.createOscillator();
  o.type = type;
  o.frequency.value = frequency;
  o.start();
  return o;
}

export function gain(ctx: BaseAudioContext, value: number) {
  const g = ctx.createGain();
  g.gain.value = value;
  return g;
}

export function filter(ctx: BaseAudioContext, type: BiquadFilterType, frequency: number, Q = 0.7) {
  const f = ctx.createBiquadFilter();
  f.type = type;
  f.frequency.value = frequency;
  f.Q.value = Q;
  return f;
}

function createEngine(): Engine {
  const ctx = new AudioContext({ latencyHint: "playback" });
  const limiter = ctx.createDynamicsCompressor();
  limiter.threshold.value = -10;
  limiter.knee.value = 8;
  limiter.ratio.value = 4;
  limiter.attack.value = 0.01;
  limiter.release.value = 0.3;
  limiter.connect(ctx.destination);

  const fade = gain(ctx, 0);
  fade.connect(limiter);
  const master = gain(ctx, 0);
  master.connect(fade);

  const buses = {} as Record<Channel, GainNode>;
  for (const ch of CHANNELS) {
    buses[ch] = gain(ctx, 0);
    buses[ch].connect(master);
  }
  return { ctx, master, fade, buses, white: whiteNoise(ctx, 2), pink: pinkNoise(ctx, 4) };
}

function whiteNoise(ctx: BaseAudioContext, seconds: number) {
  const buf = ctx.createBuffer(1, Math.floor(ctx.sampleRate * seconds), ctx.sampleRate);
  const d = buf.getChannelData(0);
  for (let i = 0; i < d.length; i++) d[i] = Math.random() * 2 - 1;
  return buf;
}

/** Pink noise with Paul Kellet's filter. */
function pinkNoise(ctx: BaseAudioContext, seconds: number) {
  const buf = ctx.createBuffer(1, Math.floor(ctx.sampleRate * seconds), ctx.sampleRate);
  const d = buf.getChannelData(0);
  let b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
  for (let i = 0; i < d.length; i++) {
    const w = Math.random() * 2 - 1;
    b0 = 0.99886 * b0 + w * 0.0555179;
    b1 = 0.99332 * b1 + w * 0.0750759;
    b2 = 0.969 * b2 + w * 0.153852;
    b3 = 0.8665 * b3 + w * 0.3104856;
    b4 = 0.55 * b4 + w * 0.5329522;
    b5 = -0.7616 * b5 - w * 0.016898;
    d[i] = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362) * 0.11;
    b6 = w * 0.115926;
  }
  return buf;
}

/** Close the context and forget it (Vite HMR: a reloaded module must not leave the old graph playing). */
export function closeEngine() {
  void engine?.ctx.close();
  engine = null;
}

if (import.meta.hot) import.meta.hot.dispose(closeEngine);
