import { QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, test, vi } from "vitest";
import { createQueryClient } from "./api/queryClient";
import { App } from "./App";

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

function renderApp(answer: () => Response) {
  vi.stubGlobal("fetch", () => Promise.resolve(answer()));
  render(
    <QueryClientProvider client={createQueryClient()}>
      <App />
    </QueryClientProvider>,
  );
}

const signedOut = () => new Response(null, { status: 401 });

test("a founder who is not signed in is asked for the key", async () => {
  renderApp(signedOut);

  expect(await screen.findByLabelText("Key")).toBeDefined();
});

test("a founder whose sign-in ends while working is asked for the key", async () => {
  let isSignedIn = true;
  renderApp(() => (isSignedIn ? Response.json([]) : signedOut()));
  await userEvent.type(await screen.findByLabelText("New organization"), "Harbor");

  isSignedIn = false;
  await userEvent.click(screen.getByText("Create"));

  expect(await screen.findByLabelText("Key")).toBeDefined();
});
