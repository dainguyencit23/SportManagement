import { useEffect, useState } from 'react';

export type Availability = { state: 'idle' | 'checking' } | { state: 'available' } | { state: 'taken' } | { state: 'invalid'; message: string };

/**
 * Debounced "is this value free?" check for the registration form.
 * `check` returns true when the value is free; a rejected promise is shown as an invalid value.
 */
export function useAvailability(value: string, enabled: boolean, check: (value: string, signal: AbortSignal) => Promise<boolean>) {
  const [result, setResult] = useState<Availability>({ state: 'idle' });

  useEffect(() => {
    if (!enabled) {
      setResult({ state: 'idle' });
      return;
    }
    const controller = new AbortController();
    setResult({ state: 'checking' });
    const timer = setTimeout(() => {
      check(value, controller.signal)
        .then((free) => setResult({ state: free ? 'available' : 'taken' }))
        .catch((e: Error) => {
          if (e.name !== 'AbortError') setResult({ state: 'invalid', message: e.message });
        });
    }, 400);
    return () => {
      clearTimeout(timer);
      controller.abort();
    };
    // `check` is a stable module function at every call site.
  }, [value, enabled]);

  return result;
}
