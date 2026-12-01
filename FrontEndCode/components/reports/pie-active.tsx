"use client";

import { useState } from "react";
import { Sector } from "recharts";
import type { PieSectorDataItem } from "recharts/types/polar/Pie";

/** How far the hovered / selected slice grows outward, in px. */
const GROW = 8;

/** The hovered or selected donut slice: the same slice, only its outer edge pushed out. */
export function ActiveSlice(props: PieSectorDataItem) {
  return <Sector {...props} outerRadius={(props.outerRadius ?? 0) + GROW} />;
}

/**
 * Which slice is lifted: the one under the pointer, else the one clicked (a second click lets it go).
 * Spread `pieProps` on the <Pie>.
 */
export function useActiveSlice() {
  const [hovered, setHovered] = useState<number | undefined>(undefined);
  const [picked, setPicked] = useState<number | undefined>(undefined);

  return {
    pieProps: {
      activeIndex: hovered ?? picked,
      activeShape: ActiveSlice,
      onMouseEnter: (_: unknown, index: number) => setHovered(index),
      onMouseLeave: () => setHovered(undefined),
      onClick: (_: unknown, index: number) => setPicked((p) => (p === index ? undefined : index)),
    },
  };
}

/** No focus box around the chart or its slices; the lifted slice shows the choice instead. */
export const PIE_NO_OUTLINE =
  "[&_.recharts-surface]:outline-none [&_.recharts-sector]:outline-none [&_.recharts-layer]:outline-none [&_svg:focus]:outline-none [&_*:focus]:outline-none [&_*:focus-visible]:outline-none";

/** Leaves room inside the chart for the slice to grow without being cut. */
export const PIE_OUTER_RADIUS = "92%";
