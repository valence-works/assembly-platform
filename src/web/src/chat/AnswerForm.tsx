import { useState } from "react";
import { onSubmit } from "../ui/forms";

interface Props {
  label: string;
  button: string;
  isBusy: boolean;
  onSend: (words: string) => void;
}

/** Lets the founder answer in their own words. */
export function AnswerForm({ label, button, isBusy, onSend }: Props) {
  const [words, setWords] = useState("");

  return (
    <form className="stack" onSubmit={onSubmit(() => onSend(words.trim()))}>
      <label>
        <span className="hidden">{label}</span>
        <textarea
          className="field"
          rows={2}
          value={words}
          placeholder={label}
          onChange={(event) => setWords(event.target.value)}
        />
      </label>
      <div>
        <button className="button" disabled={!words.trim() || isBusy}>
          {button}
        </button>
      </div>
    </form>
  );
}
