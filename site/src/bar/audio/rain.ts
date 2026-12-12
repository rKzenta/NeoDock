import { filter, gain, glide, loopSource, osc, type Engine } from "./engine";

export interface Rain {
  start(): void;
  stop(): void;
  /** 0 = out in the street, 1 = heard through the bar's window: lowers a lowpass and the level a little. */
  setMuffle(amount: number): void;
}

/** Rain on the `rain` bus: band-passed pink noise with a slow swell, plus the odd drip, all behind a muffle lowpass. */
export function createRain(engine: Engine): Rain {
  const { ctx } = engine;
  const muffle = filter(ctx, "lowpass", 16000, 0.5);
  const level = gain(ctx, 1);
  muffle.connect(level).connect(engine.buses.rain);

  const band = filter(ctx, "bandpass", 1400, 0.4);
  const body = gain(ctx, 0.35);
  osc(ctx, 0.07).connect(gain(ctx, 0.12)).connect(body.gain); // the swell
  loopSource(ctx, engine.pink).connect(band).connect(body).connect(muffle);

  let timer = 0;
  let running = false;
  const drip = () => {
    const t = ctx.currentTime;
    const o = ctx.createOscillator();
    const g = ctx.createGain();
    o.frequency.setValueAtTime(1600 + Math.random() * 600, t);
    o.frequency.exponentialRampToValueAtTime(700, t + 0.08);
    g.gain.setValueAtTime(0.05, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.12);
    o.connect(g).connect(muffle);
    o.onended = () => {
      o.disconnect();
      g.disconnect();
    };
    o.start(t);
    o.stop(t + 0.15);
    timer = window.setTimeout(drip, 900 + Math.random() * 2600);
  };

  return {
    start() {
      if (running) return;
      running = true;
      timer = window.setTimeout(drip, 600);
    },
    stop() {
      running = false;
      clearTimeout(timer);
    },
    setMuffle(amount) {
      // 1 = heard from inside; up to 1.25 = behind a window with the blinds down.
      const m = Math.max(0, Math.min(1.25, amount));
      glide(muffle.frequency, 16000 * (450 / 16000) ** m, ctx, 0.35);
      glide(level.gain, 1 - 0.35 * m, ctx, 0.35);
    },
  };
}
