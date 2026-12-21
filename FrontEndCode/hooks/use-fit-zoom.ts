"use client";

import { useLayoutEffect, useState, type RefObject } from "react";

/**
 * The largest CSS zoom (between `min` and `max`) at which `target` still fits inside its parent element (the scroll box)
 * without a vertical scrollbar. Each try is measured on the real page, so wrapping, titles and anything else in the
 * scroll box count. Measured again when the scroll box changes size or `contentKey` changes. When even `min` does not
 * fit, `min` is returned and the scroll box scrolls.
 */
export function useFitZoom(
  targetRef: RefObject<HTMLElement | null>,
  enabled: boolean,
  contentKey: string,
  min = 0.5,
  max = 1.25,
): number {
  const [fit, setFit] = useState(1);

  useLayoutEffect(() => {
    if (!enabled) return;
    const target = targetRef.current;
    const scroller = target?.parentElement;
    if (!target || !scroller) return;

    let frame = 0;
    const measure = () => {
      const fits = (z: number) => {
        target.style.zoom = String(z);
        return scroller.scrollHeight <= scroller.clientHeight + 1;
      };
      let best = min;
      if (fits(max)) {
        best = max;
      } else {
        let lo = min;
        let hi = max;
        for (let i = 0; i < 8; i++) {
          const mid = (lo + hi) / 2;
          if (fits(mid)) {
            best = mid;
            lo = mid;
          } else {
            hi = mid;
          }
        }
      }
      best = Math.floor(best * 100) / 100;
      target.style.zoom = String(best);
      setFit(best);
    };

    measure();
    if (typeof ResizeObserver === "undefined") return;
    const observer = new ResizeObserver(() => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(measure);
    });
    observer.observe(scroller);
    return () => {
      observer.disconnect();
      cancelAnimationFrame(frame);
    };
  }, [targetRef, enabled, contentKey, min, max]);

  return fit;
}
