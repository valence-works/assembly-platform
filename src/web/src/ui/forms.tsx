import type { ReactNode, SubmitEvent } from "react";
import { ErrorNote } from "./parts";

/** One part of a form: what it is on the left, the field on the right. */
export function Setting(props: { title: string; help?: string; children: ReactNode }) {
  return (
    <label className="setting">
      <span>
        <h2>{props.title}</h2>
        {props.help && <span className="soft">{props.help}</span>}
      </span>
      {props.children}
    </label>
  );
}

export function NameSetting(props: { value: string; onChange: (name: string) => void }) {
  return (
    <Setting title="Name">
      <input
        className="field"
        value={props.value}
        onChange={(event) => props.onChange(event.target.value)}
      />
    </Setting>
  );
}

interface SaveRowProps {
  button?: string;
  isReady: boolean;
  request: { isPending: boolean; isSuccess: boolean; error: Error | null };
  /** What the founder should know before saving. */
  note?: string;
}

/** The end of a form, which also tells how saving went. */
export function SaveRow({ button = "Save", isReady, request, note }: SaveRowProps) {
  return (
    <div className="form-end row wrap">
      <button className="button primary" disabled={!isReady || request.isPending}>
        {button}
      </button>
      <span className="soft">{request.isSuccess ? "Saved." : note}</span>
      <ErrorNote error={request.error} />
    </div>
  );
}

/** Sends a form without leaving the page. */
export const onSubmit = (send: () => void) => (event: SubmitEvent) => {
  event.preventDefault();
  send();
};
