import { createContext, createElement, useCallback, useContext, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { CHANNELS, closeEngine, getEngine, glide, peekEngine, taper, type Channel, type Engine } from "./engine";
import { createLofi, type Lofi } from "./lofi";
import { createRain, type Rain } from "./rain";
import { createRoom, type Room } from "./room";

export type Fader = Channel | "master";
export type Volumes = Record<Fader, number>;

export interface Mixer {
  /** Sound is playing. Off by default; a remembered "on" starts at the visitor's first click. */
  on: boolean;
  toggle(): void;
  /** Slider positions, 0..1. */
  volumes: Volumes;
  setVolume(fader: Fader, value: number): void;
  /** Reseed the lofi: a new progression from the next bar. */
  next(): void;
  /** Counts `next()` calls, for a "tune #" display. */
  tune: number;
  /** 0..1: muffle the rain, as if heard from inside (up to 1.25: blinds down too). */
  setMuffle(amount: number): void;
  /** The `SoundButton` popover, so something in a scene (a radio) can open it. */
  jukeboxOpen: boolean;
  setJukeboxOpen(open: boolean): void;
  /** A glass set down on the bar, if the sound is on. */
  clink(): void;
}

const KEY = "bar.mix";
const OLD_KEY = "bar.sound";
export const FADERS: Fader[] = ["master", ...CHANNELS];
const DEFAULTS: Volumes = { master: 0.8, music: 0.6, rain: 0.5, neon: 0.4, room: 0.45 };

interface Saved {
  on: boolean;
  volumes: Volumes;
}

function load(): Saved {
  try {
    const raw = localStorage.getItem(KEY);
    if (raw) {
      const s = JSON.parse(raw) as Partial<Saved>;
      const volumes = { ...DEFAULTS };
      for (const f of FADERS) {
        const v = s.volumes?.[f];
        if (typeof v === "number" && v >= 0 && v <= 1) volumes[f] = v;
      }
      return { on: s.on === true, volumes };
    }
    // Carry over the old on/off switch of useAmbience.
    return { on: localStorage.getItem(OLD_KEY) === "1", volumes: { ...DEFAULTS } };
  } catch {
    return { on: false, volumes: { ...DEFAULTS } };
  }
}

function save(s: Saved) {
  try {
    localStorage.setItem(KEY, JSON.stringify(s));
    localStorage.removeItem(OLD_KEY);
  } catch {
    // private mode or full storage: settings just won't stick
  }
}

// --- The rig: one per page, outside React, so remounts and StrictMode never build a second one.

interface Rig {
  engine: Engine;
  lofi: Lofi;
  rain: Rain;
  room: Room;
}
let rig: Rig | null = null;
let suspendTimer = 0;

function getRig(volumes: Volumes, muffle: number): Rig {
  if (rig) return rig;
  const engine = getEngine();
  rig = { engine, lofi: createLofi(engine), rain: createRain(engine), room: createRoom(engine) };
  for (const f of FADERS) applyVolume(f, volumes[f]);
  rig.rain.setMuffle(muffle);
  if (import.meta.env.DEV) {
    const { ctx, master, fade, buses } = engine;
    window.__barAudio = { ctx, master, fade, buses, lofi: rig.lofi.stats, rain: rig.rain };
  }
  return rig;
}

function applyVolume(f: Fader, v: number) {
  const e = peekEngine();
  if (!e) return;
  glide(f === "master" ? e.master.gain : e.buses[f].gain, taper(v), e.ctx);
}

function play(r: Rig) {
  clearTimeout(suspendTimer);
  const { ctx, fade } = r.engine;
  void ctx.resume();
  r.lofi.start();
  r.rain.start();
  r.room.start();
  glide(fade.gain, 1, ctx, 0.5);
}

function pause(r: Rig) {
  const { ctx, fade } = r.engine;
  r.lofi.stop();
  r.rain.stop();
  r.room.stop();
  glide(fade.gain, 0, ctx, 0.12);
  // Once faded, stop the clock: no CPU while off. Notes already queued wait and finish on resume.
  suspendTimer = window.setTimeout(() => void ctx.suspend(), 700);
}

if (import.meta.hot) {
  import.meta.hot.dispose(() => {
    if (rig) pause(rig);
    clearTimeout(suspendTimer);
    closeEngine();
    rig = null;
  });
}

declare global {
  interface Window {
    /** Dev only: the live audio graph, for poking at from the console. */
    __barAudio?: {
      ctx: AudioContext;
      master: GainNode;
      fade: GainNode;
      buses: Record<Channel, GainNode>;
      lofi: Lofi["stats"];
      rain: Rain;
    };
  }
}

// --- React side.

const MixerContext = createContext<Mixer | null>(null);

export function MixerProvider({ children }: { children: ReactNode }) {
  const [saved] = useState(load);
  const [on, setOn] = useState(false);
  const [volumes, setVolumes] = useState(saved.volumes);
  const [tune, setTune] = useState(1);
  const [jukeboxOpen, setJukeboxOpen] = useState(false);
  const onRef = useRef(false);
  const wantOn = useRef(saved.on);
  const volumesRef = useRef(volumes);
  const muffleRef = useRef(0);

  const turn = useCallback((next: boolean) => {
    onRef.current = next;
    setOn(next);
    if (next) play(getRig(volumesRef.current, muffleRef.current));
    else if (rig) pause(rig);
  }, []);

  const toggle = useCallback(() => {
    const next = !onRef.current;
    wantOn.current = next;
    save({ on: next, volumes: volumesRef.current });
    turn(next);
  }, [turn]);

  const setVolume = useCallback((f: Fader, value: number) => {
    const v = Math.max(0, Math.min(1, value));
    volumesRef.current = { ...volumesRef.current, [f]: v };
    setVolumes(volumesRef.current);
    save({ on: wantOn.current, volumes: volumesRef.current });
    applyVolume(f, v);
  }, []);

  const next = useCallback(() => {
    rig?.lofi.next();
    setTune((n) => n + 1);
  }, []);

  const setMuffle = useCallback((amount: number) => {
    muffleRef.current = amount;
    rig?.rain.setMuffle(amount);
  }, []);

  const clink = useCallback(() => {
    if (onRef.current) rig?.room.clink();
  }, []);

  // A remembered "on" waits for the first click that isn't on a sound control (that click would toggle it off).
  useEffect(() => {
    if (!wantOn.current) return;
    const first = (e: PointerEvent) => {
      if ((e.target as Element | null)?.closest?.("[data-sound-toggle]")) return;
      window.removeEventListener("pointerdown", first);
      if (wantOn.current && !onRef.current) turn(true);
    };
    window.addEventListener("pointerdown", first);
    return () => window.removeEventListener("pointerdown", first);
  }, [turn]);

  const value = useMemo<Mixer>(
    () => ({ on, toggle, volumes, setVolume, next, tune, setMuffle, jukeboxOpen, setJukeboxOpen, clink }),
    [on, toggle, volumes, setVolume, next, tune, setMuffle, jukeboxOpen, clink],
  );
  return createElement(MixerContext.Provider, { value }, children);
}

export function useMixer(): Mixer {
  const m = useContext(MixerContext);
  if (!m) throw new Error("useMixer needs a <MixerProvider> above it");
  return m;
}
