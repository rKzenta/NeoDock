import { useEffect, useState, type ReactNode } from "react";
import { useReducedMotion } from "./useScrollProgress";

/** Where the box is in its lines, for `children` given as a function. */
export type DialogState = { index: number; done: boolean; last: boolean };

type Props = {
  speaker: string;
  lines: readonly string[];
  /** Characters per second. */
  speed?: number;
  /** Start typing only once this is true (for example when the box scrolls into view). */
  active?: boolean;
  aside?: string;
  className?: string;
  /** Called when the visitor clicks past the last line. Without it the box loops back to the first line. */
  onEnd?: () => void;
  /** Rendered under the text, inside the box (for example reply choices). */
  children?: ReactNode | ((state: DialogState) => ReactNode);
  /** Accessible name of the click-to-continue button. Defaults to the speaker and all lines. */
  label?: string;
};

/**
 * Visual-novel dialog box: types one line at a time; click, Enter or Space shows the whole line, then the next one.
 * All lines are in the DOM for screen readers; the typing is visual only.
 */
export function DialogBox({ speaker, lines, speed = 40, active = true, aside, className = "", onEnd, children, label }: Props) {
  const reduced = useReducedMotion();
  const [index, setIndex] = useState(0);
  const [shown, setShown] = useState(0);
  const line = lines[index] ?? "";
  const done = reduced || shown >= line.length;
  const last = index >= lines.length - 1;

  useEffect(() => {
    if (!active || done) return;
    const t = setTimeout(() => setShown((n) => n + 1), 1000 / speed);
    return () => clearTimeout(t);
  }, [active, done, shown, speed]);

  const advance = () => {
    if (!done) setShown(line.length);
    else if (!last) {
      setIndex(index + 1);
      setShown(0);
    } else if (onEnd) onEnd();
    else {
      setIndex(0);
      setShown(0);
    }
  };

  const tag = (
    <div className="absolute top-0 left-6 z-10 bg-pink px-4 py-1 font-pixel text-lg text-bg outline-2 -outline-offset-5 outline-bg">
      {speaker}
    </div>
  );
  const frame = <span className="pointer-events-none absolute inset-2.5 border-2 border-violet/55" aria-hidden />;
  const asideEl = aside && <span className="absolute top-3 right-5 font-mono text-sm text-lilac-2">{aside}</span>;
  const text = (
    <span aria-hidden className="relative block min-h-[3.4em]">
      {reduced ? line : line.slice(0, shown)}
      {!done && <span className="animate-blink text-pink">▌</span>}
    </span>
  );
  const counter = (
    <span aria-hidden className="pointer-events-none absolute right-6 bottom-4 flex items-center gap-2 font-pixel text-xs text-dim">
      {index + 1}/{lines.length}
      {done && <span className="inline-block size-3 animate-blink bg-pink" />}
    </span>
  );
  const ariaLabel = label ?? `${speaker} says: ${lines.join(" ")}. Press to continue.`;

  if (children === undefined) {
    // The whole box is one button, as it always was.
    return (
      <div className={`relative pt-5 ${className}`}>
        {tag}
        <button
          type="button"
          onClick={advance}
          className="neon-box scanlines block w-full cursor-pointer bg-bg px-6 pt-8 pb-10 text-left font-mono text-base leading-relaxed text-text sm:text-lg"
          aria-label={ariaLabel}
        >
          {frame}
          {asideEl}
          {text}
          {counter}
        </button>
      </div>
    );
  }

  // With children the box is a panel: buttons can't nest, so only the text is the click-to-continue button.
  const extra = typeof children === "function" ? children({ index, done, last }) : children;
  return (
    <div className={`relative pt-5 ${className}`}>
      {tag}
      <div className="neon-box scanlines relative bg-bg px-6 pt-8 pb-10 font-mono text-base leading-relaxed text-text sm:text-lg">
        {frame}
        {asideEl}
        <button type="button" onClick={advance} className="relative block w-full cursor-pointer text-left" aria-label={ariaLabel}>
          {text}
        </button>
        {extra}
        {counter}
      </div>
    </div>
  );
}
