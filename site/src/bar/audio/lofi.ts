import { seeded } from "../random";
import { filter, gain, loopSource, mtof, osc, type Engine } from "./engine";

/**
 * Procedural lofi for the jukebox: an original tune made up on the spot, never a recording.
 *
 * 76 BPM, swung 16ths. Every 8 bars a seeded PRNG picks a jazzy progression (2 bars a chord) and maybe a new key.
 * Rhodes-like keys (FM sine, lowpass, slow tremolo) with voice leading, a sparse top line, a soft sine bass and
 * boom-bap drums (pitched sine kick, noise + body snare, highpassed noise hats) with velocity jitter, all through a
 * dark lowpass, a short synthetic room reverb, vinyl crackle and tape wow.
 * Timing uses the classic look-ahead scheduler: a setTimeout tick queues every note due in the next window at
 * exact `ctx.currentTime` positions.
 */

const BPM = 76;
const STEP = 60 / BPM / 4; // one 16th
const SWING = 0.2; // off 16ths land this share of a 16th late
const TICK_MS = 25;
const PHRASE_BARS = 8;

type Quality = "maj9" | "m9" | "m11" | "m7" | "9" | "13" | "m7b5" | "7b9" | "6/9";

/** Intervals above the root for the keys (rootless voicings: the bass has the root). */
const VOICING: Record<Quality, number[]> = {
  maj9: [4, 7, 11, 14],
  m9: [3, 7, 10, 14],
  m11: [3, 10, 14, 17],
  m7: [3, 7, 10, 15],
  "9": [4, 10, 14, 19],
  "13": [4, 10, 14, 21],
  m7b5: [3, 6, 10, 14],
  "7b9": [4, 10, 13, 19],
  "6/9": [4, 9, 14, 19],
};

/** Progressions as [semitones above the key, quality]; each chord lasts 2 bars, so 4 chords fill a phrase. */
const BANK: { name: string; chords: [number, Quality][] }[] = [
  { name: "ii-V-I-vi", chords: [[2, "m9"], [7, "13"], [0, "maj9"], [9, "m9"]] },
  { name: "I-vi-ii-V", chords: [[0, "maj9"], [9, "m9"], [2, "m9"], [7, "13"]] },
  { name: "IV-iii-ii-V", chords: [[5, "maj9"], [4, "m7"], [2, "m9"], [7, "9"]] },
  { name: "minor ii-V-i", chords: [[11, "m7b5"], [4, "7b9"], [9, "m9"], [9, "m11"]] },
  { name: "iii-VI-ii-V", chords: [[4, "m7"], [9, "9"], [2, "m11"], [7, "13"]] },
  { name: "vi-ii vamp", chords: [[9, "m9"], [2, "m11"], [9, "m9"], [5, "maj9"]] },
  { name: "IV-I lift", chords: [[5, "maj9"], [0, "6/9"], [5, "maj9"], [7, "13"]] },
];

const KEYS = [0, 2, 3, 5, 7, 8, 10]; // C D Eb F G Ab Bb
const NOTE = ["C", "Db", "D", "Eb", "E", "F", "Gb", "G", "Ab", "A", "Bb", "B"];

const KICKS = [[0, 10], [0, 7, 10], [0, 10, 11], [0, 3, 10]];

interface Chord {
  name: string;
  bass: number; // midi
  keys: number[]; // midi
  tones: number[]; // pitch classes, for the top line
}

export interface LofiStats {
  /** Notes and drum hits scheduled since the page loaded. */
  notes: number;
  bars: number;
  key: string;
  progression: string;
  chord: string;
  seed: number;
}

export interface Lofi {
  start(): void;
  stop(): void;
  /** New seed: a new progression (and maybe key) from the next bar. */
  next(): void;
  stats: LofiStats;
}

export function createLofi(engine: Engine): Lofi {
  const { ctx } = engine;
  const out = engine.buses.music;

  // --- Shared chain: instruments -> sum -> dark lowpass (+ a reverb send) -> music bus.
  const tone = filter(ctx, "lowpass", 5200, 0.5);
  tone.connect(out);
  const sum = gain(ctx, 1);
  sum.connect(tone);
  const verb = ctx.createConvolver();
  verb.buffer = impulse(ctx, 2.2);
  const verbSend = gain(ctx, 0.22);
  sum.connect(verbSend).connect(verb).connect(tone);

  // Keys: lowpass, then a slow tremolo.
  const keysIn = gain(ctx, 1);
  const keysLp = filter(ctx, "lowpass", 2100, 0.6);
  const trem = gain(ctx, 0.85);
  const tremLfo = osc(ctx, 2.4);
  const tremDepth = gain(ctx, 0.13);
  tremLfo.connect(tremDepth).connect(trem.gain);
  keysIn.connect(keysLp).connect(trem).connect(sum);

  // Bass: a little lowpass so only the round part is left.
  const bassIn = filter(ctx, "lowpass", 420, 0.5);
  bassIn.connect(sum);

  // Drums: their own darker filter and less reverb.
  const drums = filter(ctx, "lowpass", 6500, 0.4);
  drums.connect(tone);
  drums.connect(gain(ctx, 0.08)).connect(verb);

  // Tape wow (slow) and flutter (fast), in cents, fed into every oscillator's detune.
  const wow = gain(ctx, 1);
  osc(ctx, 0.47).connect(gain(ctx, 8)).connect(wow);
  osc(ctx, 5.3).connect(gain(ctx, 1.6)).connect(wow);

  // Vinyl crackle and hiss, always running with the music bus.
  const crackle = loopSource(ctx, crackleBuffer(ctx, 5));
  crackle.connect(filter(ctx, "highpass", 900, 0.5)).connect(gain(ctx, 0.5)).connect(out);

  // --- State.
  const stats: LofiStats = { notes: 0, bars: 0, key: "", progression: "", chord: "", seed: 0 };
  let rng = seeded(0);
  let key = KEYS[0];
  let phrase: Chord[] = [];
  let barInPhrase = PHRASE_BARS; // forces a new phrase on the first bar
  let fresh = true;
  let step = 0; // 16ths since start, for the pattern position
  let nextTime = 0;
  let timer = 0;
  let running = false;
  let prevKeys: number[] = [];
  let kicks = KICKS[0];
  let melody = 74; // last top-line note

  const reseed = () => {
    stats.seed = (Math.random() * 2 ** 32) >>> 0;
    rng = seeded(stats.seed);
    fresh = true;
  };
  reseed();

  const newPhrase = () => {
    if (fresh || rng.next() < 0.3) key = rng.pick(KEYS);
    fresh = false;
    const prog = rng.pick(BANK);
    stats.progression = prog.name;
    stats.key = NOTE[key];
    kicks = rng.pick(KICKS);
    phrase = prog.chords.map(([off, q]) => {
      const pc = (key + off) % 12;
      const keys = voice(pc, VOICING[q], prevKeys);
      prevKeys = keys;
      return { name: NOTE[pc] + q, bass: 36 + pc, keys, tones: [pc, ...VOICING[q].map((i) => (pc + i) % 12)] };
    });
  };

  // --- Voices.
  const track = (node: AudioScheduledSourceNode, ...rest: AudioNode[]) => {
    stats.notes++;
    node.onended = () => {
      node.disconnect();
      for (const n of rest) n.disconnect();
    };
  };

  const detuned = (o: OscillatorNode) => {
    wow.connect(o.detune);
    return () => wow.disconnect(o.detune);
  };

  /** Rhodes-ish electric piano: a sine carrier, a sine modulator at the same ratio whose depth falls off fast. */
  const rhodes = (t: number, midi: number, vel: number, dur: number, dest: AudioNode = keysIn) => {
    const f = mtof(midi);
    const car = ctx.createOscillator();
    const mod = ctx.createOscillator();
    car.frequency.value = f;
    mod.frequency.value = f;
    const depth = ctx.createGain();
    depth.gain.setValueAtTime(f * (0.6 + 1.1 * vel), t);
    depth.gain.setTargetAtTime(f * 0.12, t, 0.25);
    mod.connect(depth).connect(car.frequency);
    const env = ctx.createGain();
    const peak = 0.075 * vel;
    env.gain.setValueAtTime(0, t);
    env.gain.linearRampToValueAtTime(peak, t + 0.006);
    env.gain.setTargetAtTime(peak * 0.3, t + 0.006, 0.9);
    env.gain.setTargetAtTime(0, t + dur, 0.18);
    car.connect(env).connect(dest);
    const undo = [detuned(car), detuned(mod)];
    const end = t + dur + 1.2;
    car.start(t);
    mod.start(t);
    car.stop(end);
    mod.stop(end);
    track(car, env, depth);
    mod.onended = () => {
      mod.disconnect();
      for (const u of undo) u();
    };
  };

  const bass = (t: number, midi: number, vel: number, dur: number) => {
    const f = mtof(midi);
    const env = ctx.createGain();
    const peak = 0.32 * vel;
    env.gain.setValueAtTime(0, t);
    env.gain.linearRampToValueAtTime(peak, t + 0.02);
    env.gain.setTargetAtTime(peak * 0.6, t + 0.02, 0.5);
    env.gain.setTargetAtTime(0, t + dur, 0.06);
    env.connect(bassIn);
    // The 2nd harmonic keeps it audible on small speakers.
    const h2 = gain(ctx, 0.22);
    h2.connect(env);
    const o1 = ctx.createOscillator();
    const o2 = ctx.createOscillator();
    o1.frequency.value = f;
    o2.frequency.value = f * 2;
    o1.connect(env);
    o2.connect(h2);
    const undo = [detuned(o1), detuned(o2)];
    const end = t + dur + 0.5;
    o1.start(t);
    o2.start(t);
    o1.stop(end);
    o2.stop(end);
    track(o1, env);
    o2.onended = () => {
      o2.disconnect();
      h2.disconnect();
      for (const u of undo) u();
    };
  };

  const kick = (t: number, vel: number) => {
    const o = ctx.createOscillator();
    o.frequency.setValueAtTime(115, t);
    o.frequency.exponentialRampToValueAtTime(44, t + 0.13);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(0.55 * vel, t + 0.005);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.42);
    o.connect(g).connect(drums);
    o.start(t);
    o.stop(t + 0.45);
    track(o, g);
  };

  const noise = (t: number, dur: number) => {
    const src = ctx.createBufferSource();
    src.buffer = engine.white;
    src.start(t, Math.random() * (engine.white.duration - dur - 0.1));
    src.stop(t + dur);
    return src;
  };

  const snare = (t: number, vel: number) => {
    const n = noise(t, 0.25);
    const bp = filter(ctx, "bandpass", 1700, 0.6);
    const hp = filter(ctx, "highpass", 500, 0.5);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.13 * vel, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.2);
    n.connect(bp).connect(hp).connect(g).connect(drums);
    track(n, bp, hp, g);
    const body = ctx.createOscillator();
    body.type = "triangle";
    body.frequency.setValueAtTime(195, t);
    body.frequency.exponentialRampToValueAtTime(150, t + 0.08);
    const bg = ctx.createGain();
    bg.gain.setValueAtTime(0.11 * vel, t);
    bg.gain.exponentialRampToValueAtTime(0.0001, t + 0.1);
    body.connect(bg).connect(drums);
    body.start(t);
    body.stop(t + 0.12);
    track(body, bg);
  };

  const hat = (t: number, vel: number, open = false) => {
    const len = open ? 0.22 : 0.05;
    const n = noise(t, len + 0.02);
    const hp = filter(ctx, "highpass", 7200, 0.7);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.045 * vel, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + len);
    n.connect(hp).connect(g).connect(drums);
    track(n, hp, g);
  };

  // --- Pattern.
  const jitter = (v: number) => v * (0.82 + Math.random() * 0.3);
  const human = () => (Math.random() - 0.5) * 0.008;

  const playStep = (s: number, t: number) => {
    const pos = s % 16;
    if (pos === 0) {
      if (barInPhrase >= PHRASE_BARS) {
        newPhrase();
        barInPhrase = 0;
      }
      barInPhrase++;
      stats.bars++;
    }
    const bar = barInPhrase - 1; // 0..7
    const chord = phrase[Math.floor(bar / 2)];
    const nextChord = phrase[Math.floor(bar / 2) + 1] ?? phrase[0];
    const secondBar = bar % 2 === 1;
    stats.chord = chord.name;

    // Keys: the chord on the one with a slight strum, sometimes a soft re-hit late in the second bar.
    if (pos === 0 && !secondBar) {
      chord.keys.forEach((m, i) => rhodes(t + i * 0.012 + human(), m, jitter(0.7), STEP * 30));
    }
    if (secondBar && pos === 10 && rng.next() < 0.45) {
      chord.keys.slice(1).forEach((m, i) => rhodes(t + i * 0.01, m, jitter(0.4), STEP * 5));
    }

    // Top line: sparse chord tones, a small random walk an octave above the keys.
    if (pos % 2 === 0 && pos !== 0 && rng.next() < (pos % 4 === 0 ? 0.16 : 0.07)) {
      const pool: number[] = [];
      for (let m = 67; m <= 86; m++) if (chord.tones.includes(m % 12)) pool.push(m);
      const near = pool.filter((m) => Math.abs(m - melody) <= 5 && m !== melody);
      melody = rng.pick(near.length ? near : pool);
      rhodes(t + human(), melody, jitter(0.42), STEP * rng.int(2, 5));
    }

    // Bass: root on the one, root or fifth before beat 4, a chromatic walk-in before a chord change.
    if (pos === 0) bass(t, chord.bass, jitter(0.9), STEP * 7);
    if (pos === 10) bass(t, chord.bass + (rng.next() < 0.35 ? 7 : 0), jitter(0.7), STEP * 3.5);
    if (secondBar && pos === 14 && rng.next() < 0.5) {
      const target = nextChord.bass;
      bass(t, target + (rng.next() < 0.5 ? -1 : 1), jitter(0.55), STEP * 1.6);
    }

    // Drums.
    const lastBar = bar === PHRASE_BARS - 1;
    if (kicks.includes(pos) && !(lastBar && pos === 10 && rng.next() < 0.5)) kick(t, jitter(pos === 0 ? 1 : 0.8));
    if (pos === 4 || pos === 12) snare(t + 0.004, jitter(0.9));
    if (pos === 15 && rng.next() < 0.18) snare(t, jitter(0.25));
    if (lastBar && pos === 14 && rng.next() < 0.6) snare(t, jitter(0.4));
    if (pos % 2 === 0) hat(t + human(), jitter(pos % 4 === 2 ? 0.75 : 0.55), lastBar && pos === 14);
    else if (rng.next() < 0.15) hat(t + human(), jitter(0.3));
  };

  const tick = () => {
    // Background tabs throttle timers to about once a second, so look further ahead there.
    const ahead = document.hidden ? 1.5 : 0.15;
    if (nextTime < ctx.currentTime) nextTime = ctx.currentTime + 0.05; // fell behind: skip, never cram
    while (nextTime < ctx.currentTime + ahead) {
      const late = step % 2 === 1 ? SWING * STEP : 0;
      playStep(step, nextTime + late);
      nextTime += STEP;
      step++;
    }
    timer = window.setTimeout(tick, TICK_MS);
  };

  return {
    stats,
    start() {
      if (running) return;
      running = true;
      nextTime = ctx.currentTime + 0.1;
      // Always resume on a bar line.
      if (step % 16 !== 0) step += 16 - (step % 16);
      tick();
    },
    stop() {
      running = false;
      clearTimeout(timer);
    },
    next() {
      reseed();
      barInPhrase = PHRASE_BARS; // the next bar starts the new phrase
    },
  };
}

/** Put the chord's intervals on the root octave that sits nearest the middle and the previous voicing. */
function voice(pc: number, intervals: number[], prev: number[]) {
  let best: number[] = [];
  let bestScore = Infinity;
  for (let root = 41 + ((pc - 41 + 120) % 12) - 12; root <= 62; root += 12) {
    if (root < 41) continue;
    const notes = intervals.map((i) => root + i);
    const mean = notes.reduce((a, b) => a + b, 0) / notes.length;
    let score = Math.abs(mean - 62);
    if (prev.length) score += 0.4 * notes.reduce((a, n) => a + Math.min(...prev.map((p) => Math.abs(p - n))), 0);
    if (notes[0] < 50 || notes[notes.length - 1] > 79) score += 20;
    if (score < bestScore) {
      bestScore = score;
      best = notes;
    }
  }
  return best;
}

/** A small dark room: decaying stereo noise with the highs rolling off. */
function impulse(ctx: BaseAudioContext, seconds: number) {
  const len = Math.floor(ctx.sampleRate * seconds);
  const buf = ctx.createBuffer(2, len, ctx.sampleRate);
  for (let c = 0; c < 2; c++) {
    const d = buf.getChannelData(c);
    let lp = 0;
    for (let i = 0; i < len; i++) {
      const k = i / len;
      lp += (Math.random() * 2 - 1 - lp) * (0.5 - 0.4 * k); // darker as it decays
      d[i] = lp * (1 - k) ** 3;
    }
  }
  return buf;
}

/** Vinyl: a faint hiss and random dust pops. */
function crackleBuffer(ctx: BaseAudioContext, seconds: number) {
  const len = Math.floor(ctx.sampleRate * seconds);
  const buf = ctx.createBuffer(1, len, ctx.sampleRate);
  const d = buf.getChannelData(0);
  for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * 0.004;
  const pops = Math.floor(seconds * 9);
  for (let p = 0; p < pops; p++) {
    const at = Math.floor(Math.random() * (len - 40));
    const amp = (Math.random() < 0.5 ? -1 : 1) * (0.03 + Math.random() ** 3 * 0.25);
    const width = 2 + Math.floor(Math.random() * 12);
    for (let j = 0; j < width; j++) d[at + j] += amp * Math.exp(-j / (width / 3));
  }
  return buf;
}
