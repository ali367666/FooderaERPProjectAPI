// @vitest-environment jsdom
import { afterEach, describe, expect, it } from "vitest";
import { cleanup, render, screen } from "@testing-library/react";
import { Wallet } from "lucide-react";
import { SummaryCard } from "@/components/summary-card";

afterEach(cleanup);

describe("SummaryCard", () => {
  it("shows the title and the value", () => {
    render(<SummaryCard icon={Wallet} title="Gəlir" value="1 250 ₼" />);
    expect(screen.getByText("Gəlir")).toBeTruthy();
    expect(screen.getByText("1 250 ₼")).toBeTruthy();
  });
  it("shows no trend and no description unless given", () => {
    render(<SummaryCard icon={Wallet} title="Gəlir" value={5} />);
    expect(screen.queryByText("increase")).toBeNull();
    expect(screen.queryByText("decrease")).toBeNull();
  });
  it("tells an increase from a decrease", () => {
    const { rerender } = render(<SummaryCard icon={Wallet} title="G" value={1} trend={{ direction: "up", percentage: 12 }} />);
    expect(screen.getByText("12%")).toBeTruthy();
    expect(screen.getByText("increase")).toBeTruthy();
    rerender(<SummaryCard icon={Wallet} title="G" value={1} trend={{ direction: "down", percentage: 4 }} description="keçən aya görə" />);
    expect(screen.getByText("decrease")).toBeTruthy();
    expect(screen.getByText("keçən aya görə")).toBeTruthy();
  });
});
