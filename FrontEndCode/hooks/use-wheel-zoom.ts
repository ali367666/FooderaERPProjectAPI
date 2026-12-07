import { useEffect, type RefObject } from "react";

/**
 * Zooms with the mouse wheel over `ref` without scrolling the page. React's own `onWheel` listens passively, so a
 * `preventDefault` there is ignored; the listener has to be added by hand.
 */
export function useWheelZoom(ref: RefObject<HTMLElement | null>, onWheel: (deltaY: number) => void) {
  useEffect(() => {
    const element = ref.current;
    if (!element) return;
    const handle = (e: WheelEvent) => {
      e.preventDefault();
      onWheel(e.deltaY);
    };
    element.addEventListener("wheel", handle, { passive: false });
    return () => element.removeEventListener("wheel", handle);
  }, [ref, onWheel]);
}
