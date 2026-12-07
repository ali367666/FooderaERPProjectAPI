// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { act, cleanup, fireEvent, render, screen } from "@testing-library/react";
import { useEffect, useState } from "react";

const picked = vi.hoisted(() => ({ company: 1 as number | null }));
vi.mock("@/contexts/selected-company-context", () => ({ useSelectedCompany: () => ({ selectedCompanyId: picked.company }) }));
vi.mock("@/lib/services/restaurant-service", () => ({ getRestaurants: vi.fn(async () => [{ id: 5, companyId: 1, name: "A" }]) }));
vi.mock("@/lib/resolve-company-id", () => ({ resolveCompanyId: () => 1 }));

import { CompanyScopedPage } from "@/components/company-scoped-page";
import { SelectedRestaurantProvider, useSelectedRestaurant } from "@/contexts/selected-restaurant-context";

const seen: string[] = [];
function Page() {
  const { selectedRestaurantId } = useSelectedRestaurant();
  const [typed, setTyped] = useState("");
  useEffect(() => {
    seen.push(`${picked.company}:${selectedRestaurantId}`);
  }, []); // eslint-disable-line react-hooks/exhaustive-deps
  return <input aria-label="forma" value={typed} onChange={(e) => setTyped(e.target.value)} />;
}
const tree = () => (
  <SelectedRestaurantProvider>
    <CompanyScopedPage>
      <Page />
    </CompanyScopedPage>
  </SelectedRestaurantProvider>
);
const form = () => screen.getByLabelText("forma") as HTMLInputElement;

beforeEach(() => {
  seen.length = 0;
  picked.company = 1;
  localStorage.setItem("dashboardSelectedRestaurantId", "5");
});
afterEach(cleanup);

describe("switching the company", () => {
  const start = async () => {
    let view!: ReturnType<typeof render>;
    await act(async () => { view = render(tree()); });
    fireEvent.change(form(), { target: { value: "yarımçıq" } });
    return view;
  };

  it("keeps the page while the company stays the same", async () => {
    const view = await start();
    await act(async () => { view.rerender(tree()); });
    expect(form().value).toBe("yarımçıq");
    expect(seen).toEqual(["1:5"]);
  });
  it("starts the page over, without the previous company's branch", async () => {
    const view = await start();
    picked.company = 2;
    await act(async () => { view.rerender(tree()); });
    expect(form().value).toBe("");
    expect(seen).toEqual(["1:5", "2:null"]);
    expect(localStorage.getItem("dashboardSelectedRestaurantId")).toBeNull();
  });
});
