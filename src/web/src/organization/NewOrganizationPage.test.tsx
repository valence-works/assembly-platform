import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { openPage } from "../testing";

test("a wrong repository address does not leave a second organization behind", async () => {
  const sent = openPage("#/new", ({ path, body }) =>
    path.includes("/repositories/") && JSON.stringify(body).includes("wrong")
      ? Response.json({ errors: { url: ["Enter another address."] } }, { status: 400 })
      : undefined,
  );
  await userEvent.type(await screen.findByLabelText("Name"), "Harbor");
  const address = screen.getByLabelText(/Repository/);
  await userEvent.type(address, "https://github.com/wrong");
  await userEvent.click(screen.getByRole("button", { name: "Create this organization" }));
  await screen.findByText("Enter another address.");

  await userEvent.clear(address);
  await userEvent.type(address, "https://github.com/harbor/portal");
  await userEvent.click(screen.getByRole("button", { name: "Create this organization" }));

  await waitFor(() => expect(sent.at(-1)?.path).toMatch(/\/lead$/));
  const created = sent.filter(({ path }) => /^\/api\/organizations\/[^/]+$/.test(path));
  expect(new Set(created.map(({ path }) => path)).size).toBe(1);
});
