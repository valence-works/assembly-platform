import { useState } from "react";
import type { Project } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { stateOutcome, writeNote } from "../api/work";
import { onSubmit } from "../ui/forms";
import { ErrorNote } from "../ui/parts";
import { useWorkspace } from "../workspace";

interface Message {
  text: string;
  isThought: boolean;
}

const empty: Message = { text: "", isThought: false };

/** States an outcome, or keeps a thought that starts nothing. */
export function Composer({ project, name }: { project: Project; name: string }) {
  const [message, setMessage] = useState(empty);
  const { isThought } = message;
  const text = message.text.trim();
  const send = useSend(project);
  const submit = onSubmit(() =>
    send.mutate({ text, isThought }, { onSuccess: () => setMessage(empty) }),
  );

  return (
    <form className="composer" onSubmit={submit}>
      <label>
        <span className="hidden">Message to {name}</span>
        <textarea
          rows={2}
          value={message.text}
          readOnly={send.isPending}
          onChange={(event) => setMessage({ ...message, text: event.target.value })}
          placeholder="Describe the outcome, not the steps"
        />
      </label>
      <ErrorNote error={send.error} />
      <div className="row apart wrap">
        <label className="row soft">
          <input
            type="checkbox"
            checked={isThought}
            onChange={(event) => setMessage({ ...message, isThought: event.target.checked })}
          />
          Just thinking aloud, start nothing
        </label>
        <button className="button primary" disabled={!text || send.isPending}>
          {isThought ? "Keep this thought" : "Start"}
        </button>
      </div>
    </form>
  );
}

function useSend(project: Project) {
  const { organization } = useWorkspace();
  return useRequest((id, { text, isThought }: Message) =>
    isThought
      ? writeNote(organization.id, project.id, id, text)
      : stateOutcome(organization.id, id, { projectId: project.id, statement: text }),
  );
}
