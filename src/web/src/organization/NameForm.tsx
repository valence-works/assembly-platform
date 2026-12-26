import type { UseMutationResult } from "@tanstack/react-query";
import { useState } from "react";
import { onSubmit } from "../ui/forms";
import { ErrorNote } from "../ui/parts";

interface Props<R> {
  label: string;
  button: string;
  /** What it is now. Left out for something new. */
  value?: string;
  type?: "text" | "url";
  request: UseMutationResult<R, Error, string>;
  onDone?: (result: R) => void;
}

/** One line of text with a button, such as the name of something new. */
export function NameForm<R>({ label, button, value = "", request, onDone, ...props }: Props<R>) {
  const [entered, setEntered] = useState(value);
  const text = entered.trim();
  // What was refused stays, to correct it.
  const onSuccess = (result: R) => {
    if (!value) {
      setEntered("");
    }

    onDone?.(result);
  };

  return (
    <form className="stack" onSubmit={onSubmit(() => request.mutate(text, { onSuccess }))}>
      <div className="row wrap">
        <label className="wide">
          <span className="hidden">{label}</span>
          <input
            className="field"
            type={props.type ?? "text"}
            value={entered}
            placeholder={label}
            readOnly={request.isPending}
            onChange={(event) => setEntered(event.target.value)}
          />
        </label>
        <button className="button" disabled={!text || text === value || request.isPending}>
          {button}
        </button>
      </div>
      <ErrorNote error={request.error} />
    </form>
  );
}
