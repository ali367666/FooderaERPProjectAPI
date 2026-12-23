// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import { PosLoginBrandPanel, posLoginDesignFrom } from "@/components/pos-login-brand-panel";

afterEach(cleanup);

const branding = {
  loginLogoUrl: null,
  loginLocation: null,
  logoSize: null,
  loginNameFontSize: null,
  loginNameOpacity: null,
};

const panel = () => screen.getByTestId("pos-login-brand-panel");

describe("PosLoginBrandPanel (left side of /pos-login and its preview in the settings)", () => {
  it("shows the company's own name and the plain dashed area when nothing is set", () => {
    render(<PosLoginBrandPanel companyName="Test Kafe" design={posLoginDesignFrom(branding)} />);

    expect(screen.getByText("Test Kafe")).toBeTruthy();
    expect(panel().className).toContain("border-dashed");
    expect(screen.queryByRole("img")).toBeNull();
  });

  it("shows the name, colours, picture and logo set in the admin panel", () => {
    render(
      <PosLoginBrandPanel
        companyName="Test Kafe"
        design={posLoginDesignFrom({
          ...branding,
          loginLogoUrl: "/files/logo.png",
          loginLocation: "Bakı",
          loginDisplayName: "  Dadlı Ev  ",
          loginNameColor: "#ff0000",
          loginPanelColor: "#112233",
          loginPanelImageUrl: "/files/fon.jpg",
        })}
      />,
    );

    expect(screen.queryByText("Test Kafe")).toBeNull();
    const name = screen.getByText("Dadlı Ev");
    expect(name.style.color).toBe("rgb(255, 0, 0)");
    expect(screen.getByText("Bakı")).toBeTruthy();
    expect((screen.getByRole("img") as HTMLImageElement).getAttribute("src")).toBe("/files/logo.png");
    expect(panel().style.backgroundColor).toBe("rgb(17, 34, 51)");
    expect(panel().style.backgroundImage).toContain("/files/fon.jpg");
    expect(panel().className).not.toContain("border-dashed");
  });

  it("ignores a colour that is not #rrggbb", () => {
    render(
      <PosLoginBrandPanel
        companyName="Test Kafe"
        design={posLoginDesignFrom({ ...branding, loginPanelColor: "red;background:url(x)", loginNameColor: "blue" })}
      />,
    );

    expect(panel().style.backgroundColor).toBe("");
    expect(screen.getByText("Test Kafe").style.color).toBe("");
  });
});
