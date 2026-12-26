import { screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { expect, test } from "vitest";
import { openPage, organizationId } from "./testing";

const signedOut = () => new Response(null, { status: 401 });

test("a founder who is not signed in is asked for the key", async () => {
  openPage("", signedOut);

  expect(await screen.findByLabelText("Key")).toBeDefined();
});

test("a founder whose sign-in ends while working is asked for the key", async () => {
  let isSignedIn = true;
  openPage(`#/${organizationId}`, () => (isSignedIn ? undefined : signedOut()));
  await userEvent.type(await screen.findByLabelText("Message to Ada"), "Export invoices");

  isSignedIn = false;
  await userEvent.click(screen.getByRole("button", { name: "Start" }));

  expect(await screen.findByLabelText("Key")).toBeDefined();
});
