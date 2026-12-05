import { useEffect, useState } from 'react';

/** Seconds left until `deadline` (0 when passed), updated every second. */
export function useCountdown(deadline: Date | null) {
  const target = deadline?.getTime() ?? null;
  const compute = () => (target === null ? 0 : Math.max(0, Math.ceil((target - Date.now()) / 1000)));
  const [seconds, setSeconds] = useState(compute);

  useEffect(() => {
    setSeconds(compute());
    if (target === null) return;
    const timer = setInterval(() => {
      const left = compute();
      setSeconds(left);
      if (left <= 0) clearInterval(timer);
    }, 1000);
    return () => clearInterval(timer);
    // compute depends only on target.
  }, [target]);

  return seconds;
}

export function formatCountdown(seconds: number) {
  const mm = String(Math.floor(seconds / 60)).padStart(2, '0');
  const ss = String(seconds % 60).padStart(2, '0');
  return `${mm}:${ss}`;
}
