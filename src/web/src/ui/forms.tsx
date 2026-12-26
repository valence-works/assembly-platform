import type { ReactNode, SubmitEvent } from "react";
import { ErrorNote } from "./parts";

/** One part of a form: what it is on the left, the field on the right. */
export function Setting(props: { title: string; help?: string; children: ReactNode }) {
  return (
    <label className="setting">
      <span>
        <span className="heading">{props.title}</span>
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

export interface SaveRequest {
  isPending: boolean;
  isSuccess: boolean;
  error: Error | null;
  reset: () => void;
}

interface EditFormProps {
  request: SaveRequest;
  onSave: () => void;
  button?: string;
  isReady: boolean;
  /** What the founder should know before saving. */
  note?: string;
  children: ReactNode;
}

/** Fields with a button that saves them, which also tells how that went. */
export function EditForm({ request, button = "Save", ...props }: EditFormProps) {
  // "Saved" is only true until the next change, and nothing may change while it is being saved.
  return (
    <form onSubmit={onSubmit(props.onSave)} onChange={request.reset}>
      <fieldset className="fields" disabled={request.isPending}>
        {props.children}
        <div className="form-end row wrap">
          <button className="button primary" disabled={!props.isReady}>
            {button}
          </button>
          <span className="soft">{request.isSuccess ? "Saved." : props.note}</span>
          <ErrorNote error={request.error} />
        </div>
      </fieldset>
    </form>
  );
}

/** Sends a form without leaving the page. */
export const onSubmit = (send: () => void) => (event: SubmitEvent) => {
  event.preventDefault();
  send();
};
