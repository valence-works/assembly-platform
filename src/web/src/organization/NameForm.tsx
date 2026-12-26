import { useState } from "react";
import { onSubmit } from "../ui/forms";
import { ErrorNote } from "../ui/parts";

interface Props {
  label: string;
  button: string;
  value?: string;
  type?: "text" | "url";
  request: { isPending: boolean; error: Error | null };
  onSend: (value: string) => void;
}

/** One line of text with a button, such as the name of something new. */
export function NameForm({ label, button, value = "", type = "text", request, onSend }: Props) {
  const [text, setText] = useState(value);
  const submit = onSubmit(() => {
    onSend(text.trim());
    if (!value) {
      setText("");
    }
  });

  return (
    <form className="stack" onSubmit={submit}>
      <div className="row wrap">
        <label className="wide">
          <span className="hidden">{label}</span>
          <input
            className="field"
            type={type}
            value={text}
            placeholder={label}
            onChange={(event) => setText(event.target.value)}
          />
        </label>
        <button
          className="button"
          disabled={!text.trim() || text.trim() === value || request.isPending}
        >
          {button}
        </button>
      </div>
      <ErrorNote error={request.error} />
    </form>
  );
}
