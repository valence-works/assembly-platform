import { screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { openPage, organizationId } from "../testing";

test("a form says that it is saved until something changes", async () => {
  openPage(`#/${organizationId}/${organizationId}/organization/teams/${organizationId}/settings`);
  const name = await screen.findByLabelText(/Name/);
  await userEvent.type(name, "s");
  await userEvent.click(screen.getByRole("button", { name: "Save" }));
  await screen.findByText("Saved.");

  await userEvent.type(name, "!");

  await waitFor(() => expect(screen.queryByText("Saved.")).toBeNull());
});
