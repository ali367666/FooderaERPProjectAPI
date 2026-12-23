import type { CSSProperties } from "react";
import { MapPin } from "lucide-react";
import { cn } from "@/lib/utils";

/** What the company sets in the admin panel for the left side of the POS sign-in screen. */
export type PosLoginBrandDesign = {
  logoUrl: string | null;
  location: string | null;
  logoSize: number | null;
  nameFontSize: number | null;
  nameOpacity: number | null;
  /** Shown in place of the company's registered name when set. */
  displayName: string | null;
  nameColor: string | null;
  panelColor: string | null;
  panelImageUrl: string | null;
};

type BrandingFields = {
  loginLogoUrl: string | null;
  loginLocation: string | null;
  logoSize: number | null;
  loginNameFontSize: number | null;
  loginNameOpacity: number | null;
  loginDisplayName?: string | null;
  loginNameColor?: string | null;
  loginPanelColor?: string | null;
  loginPanelImageUrl?: string | null;
};

/** Reads the design from the company's settings (or from the settings form being edited, for its preview). */
export function posLoginDesignFrom(b: BrandingFields | null | undefined): PosLoginBrandDesign {
  return {
    logoUrl: b?.loginLogoUrl ?? null,
    location: b?.loginLocation ?? null,
    logoSize: b?.logoSize ?? null,
    nameFontSize: b?.loginNameFontSize ?? null,
    nameOpacity: b?.loginNameOpacity ?? null,
    displayName: b?.loginDisplayName?.trim() || null,
    nameColor: b?.loginNameColor ?? null,
    panelColor: b?.loginPanelColor ?? null,
    panelImageUrl: b?.loginPanelImageUrl ?? null,
  };
}

const HEX_COLOR = /^#[0-9a-f]{6}$/i;
const color = (value: string | null) => (value && HEX_COLOR.test(value) ? value : undefined);

/**
 * The company's own area of the POS sign-in screen: its logo and name on its colour or picture. The settings page shows
 * the same component as a preview, so what is set there is what the till shows.
 */
export function PosLoginBrandPanel({
  companyName,
  design,
  className,
}: {
  companyName: string;
  design: PosLoginBrandDesign;
  className?: string;
}) {
  const { logoUrl, location, logoSize, nameFontSize, nameOpacity, displayName, panelImageUrl } = design;
  const panelColor = color(design.panelColor);
  const nameColor = color(design.nameColor);
  const name = displayName || companyName;
  const custom = Boolean(panelColor || panelImageUrl);

  const panelStyle: CSSProperties = {
    backgroundColor: panelColor,
    backgroundImage: panelImageUrl ? `url(${panelImageUrl})` : undefined,
  };

  return (
    <div
      className={cn(
        "relative flex min-h-48 flex-1 flex-col items-center justify-center gap-4 overflow-hidden rounded-2xl p-6",
        custom ? "border border-border bg-cover bg-center" : "border border-dashed border-border bg-muted/40",
        className,
      )}
      style={panelStyle}
      data-testid="pos-login-brand-panel"
    >
      {/* Without a saved logo the area holds only the company name: our own mark is by the keypad. */}
      {logoUrl && (
        // eslint-disable-next-line @next/next/no-img-element
        <img
          src={logoUrl}
          alt={name}
          className={
            logoSize
              ? "max-h-full w-auto max-w-full shrink object-contain"
              : "max-h-full w-full max-w-xl flex-1 object-contain lg:max-h-[52vh]"
          }
          style={logoSize ? { height: logoSize } : undefined}
        />
      )}
      <div className="text-center" style={nameOpacity ? { opacity: nameOpacity / 100 } : undefined}>
        <p
          className="text-base font-semibold text-foreground lg:text-lg"
          style={{
            ...(nameFontSize ? { fontSize: nameFontSize, lineHeight: 1.2 } : {}),
            ...(nameColor ? { color: nameColor } : {}),
          }}
        >
          {name}
        </p>
        {location && (
          <p
            className="mt-0.5 inline-flex items-center gap-1 text-sm text-muted-foreground"
            style={nameColor ? { color: nameColor } : undefined}
          >
            <MapPin className="h-3.5 w-3.5" />
            {location}
          </p>
        )}
      </div>
    </div>
  );
}
