import { useMutation } from "@tanstack/react-query";
import { type FormEvent, type ReactNode, useState } from "react";

interface SubmitFormProps {
  label: string;
  button: string;
  /** Gets the same id when a failed attempt is sent again, so nothing is created twice. */
  onSubmit: (id: string, text: string) => Promise<unknown>;
  renderInput: (value: string, onChange: (value: string) => void) => ReactNode;
}

export function SubmitForm({ label, button, onSubmit, renderInput }: SubmitFormProps) {
  const [draft, setDraft] = useState(emptyDraft);
  const submission = useMutation({
    mutationFn: ({ id, text }: Draft) => onSubmit(id, text),
    onSuccess: (_, sent) => {
      // Keep anything typed while saving.
      setDraft((current) => (current.id === sent.id ? emptyDraft() : current));
    },
  });

  // Changed text is a new request, so it needs a new id.
  const changeText = (text: string) => {
    setDraft({ ...emptyDraft(), text });
  };
  const submit = (event: FormEvent) => {
    event.preventDefault();
    submission.mutate(draft);
  };

  return (
    <form onSubmit={submit}>
      <label>
        {label}
        {renderInput(draft.text, changeText)}
      </label>
      <button disabled={submission.isPending || draft.text.trim() === ""}>{button}</button>
      {submission.isError && <p role="alert">Not saved. {submission.error.message}</p>}
    </form>
  );
}

interface Draft {
  id: string;
  text: string;
}

function emptyDraft(): Draft {
  return { id: crypto.randomUUID(), text: "" };
}
