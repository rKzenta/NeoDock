import { createContext, useCallback, useContext, useEffect, useState, type ReactNode } from "react";

/** How many drinks the visitor has had. Each level makes the page sway a little more; it wears off over time. */
type Tipsy = { level: number; drink: () => void; sober: () => void };

const TipsyContext = createContext<Tipsy>({ level: 0, drink: () => {}, sober: () => {} });
export const MAX_TIPSY = 5;

export function TipsyProvider({ children }: { children: ReactNode }) {
  const [level, setLevel] = useState(0);
  const drink = useCallback(() => setLevel((l) => Math.min(MAX_TIPSY, l + 1)), []);
  const sober = useCallback(() => setLevel(0), []);
  useEffect(() => {
    if (level === 0) return;
    const t = setTimeout(() => setLevel((l) => Math.max(0, l - 1)), 25000);
    return () => clearTimeout(t);
  }, [level]);
  useEffect(() => {
    document.documentElement.dataset.tipsy = String(level);
  }, [level]);
  return <TipsyContext.Provider value={{ level, drink, sober }}>{children}</TipsyContext.Provider>;
}

export const useTipsy = () => useContext(TipsyContext);

/** What the bartender says at each level. */
export const TIPSY_LINES = [
  "",
  "Easy now. That one's on the house.",
  "Second round? You're braver than my last deploy.",
  "The shelves are starting to wobble, aren't they?",
  "I'm cutting you off after the next one. Bartender's orders.",
  "That's it, you're done. Go read some code and drink some water.",
];
