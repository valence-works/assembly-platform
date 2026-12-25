import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { cleanup, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { afterEach, expect, test, vi } from "vitest";
import { SubmitForm } from "./SubmitForm";

afterEach(cleanup);

function renderForm(onSubmit: (id: string, text: string) => Promise<unknown>) {
  render(
    <QueryClientProvider client={new QueryClient()}>
      <SubmitForm
        label="Name"
        button="Save"
        onSubmit={onSubmit}
        renderInput={(value, onChange) => (
          <input value={value} onChange={(event) => onChange(event.target.value)} />
        )}
      />
    </QueryClientProvider>,
  );
}

test("trying again after a failure reuses the id, so nothing is created twice", async () => {
  const onSubmit = vi.fn().mockRejectedValueOnce(new Error("Offline.")).mockResolvedValueOnce(null);
  renderForm(onSubmit);

  await userEvent.type(screen.getByLabelText("Name"), "Harbor");
  await userEvent.click(screen.getByText("Save"));
  expect((await screen.findByRole("alert")).textContent).toContain("Offline.");
  await userEvent.click(screen.getByText("Save"));

  expect(onSubmit).toHaveBeenCalledTimes(2);
  expect(onSubmit.mock.calls[1]).toEqual(onSubmit.mock.calls[0]);
});

test("a saved form empties and uses a new id next time", async () => {
  const onSubmit = vi.fn().mockResolvedValue(null);
  renderForm(onSubmit);

  for (const name of ["Harbor", "Harbor"]) {
    await userEvent.type(screen.getByLabelText("Name"), name);
    await userEvent.click(screen.getByText("Save"));
  }

  expect(onSubmit.mock.calls[1]?.[0]).not.toBe(onSubmit.mock.calls[0]?.[0]);
  expect(onSubmit.mock.calls[1]?.[1]).toBe("Harbor");
});

test("text typed while saving is kept", async () => {
  let finishSaving: (saved: null) => void;
  renderForm(() => new Promise((resolve) => (finishSaving = resolve)));
  const input = screen.getByLabelText<HTMLInputElement>("Name");

  await userEvent.type(input, "Harbor");
  await userEvent.click(screen.getByText("Save"));
  await userEvent.type(input, "master");
  finishSaving(null);

  await waitFor(() => expect(screen.getByText<HTMLButtonElement>("Save").disabled).toBe(false));
  expect(input.value).toBe("Harbormaster");
});

test("blank text cannot be sent", async () => {
  renderForm(vi.fn());

  await userEvent.type(screen.getByLabelText("Name"), "   ");

  expect(screen.getByText<HTMLButtonElement>("Save").disabled).toBe(true);
});
