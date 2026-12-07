import { useCallback, useRef } from "react";

/**
 * Tells whether a request is still the newest one. Call `start()` before asking the server and check the returned
 * function after each await: a slower answer for filters the user has already changed must not fill the screen.
 */
export function useLatestRequest(): () => () => boolean {
  const seq = useRef(0);
  return useCallback(() => {
    const mine = ++seq.current;
    return () => mine === seq.current;
  }, []);
}
