import type { HistoryEntry, Outcome, Session } from "../api/work";
import { formatMoment } from "../ui/format";
import { Mark } from "../ui/Mark";
import { findAgent, useWorkspace } from "../workspace";
import { describeEvent } from "./describeEvent";
import { useDescribe } from "./useDescribe";

interface Props {
  history: HistoryEntry[];
  /** Sessions that ended without finishing their work are shown between what happened. */
  sessions: Session[];
  /** The tasks to name, when what happened is not all about the same one. */
  tasks?: Outcome["tasks"];
}

export function Events({ history, sessions, tasks = [] }: Props) {
  const { nameOf } = useDescribe();
  const failures = sessions
    .filter(({ state }) => state === "Failed")
    .map(({ id, agentId, taskId, problem, endedAt, startedAt }) => ({
      id,
      agentId: null,
      title: `${nameOf(agentId)} stopped without finishing`,
      text: problem,
      at: endedAt ?? startedAt,
      isFinding: false,
      task: tasks.find((task) => task.id === taskId)?.title,
    }));
  const events = history.map((entry) => ({
    id: String(entry.id),
    // What was refused did not happen, so it does not get the picture of who tried.
    agentId: entry.refused ? null : entry.agentId,
    title: describeEvent(entry, nameOf),
    text: entry.text,
    at: entry.happenedAt,
    isFinding: entry.kind === "FindingReported",
    task: tasks.find((task) => task.id === entry.taskId)?.title,
  }));
  const all = [...events, ...failures].sort((a, b) => Date.parse(a.at) - Date.parse(b.at));

  return (
    <ol className="events" aria-label="What happened">
      {all.map((event) => (
        <Event key={event.id} {...event} />
      ))}
    </ol>
  );
}

interface EventProps {
  agentId: string | null;
  title: string;
  text: string | null;
  at: string;
  isFinding: boolean;
  task: string | undefined;
}

function Event({ agentId, title, text, at, isFinding, task }: EventProps) {
  const workspace = useWorkspace();

  return (
    <li>
      {agentId ? <Mark agent={findAgent(workspace, agentId)} /> : <span className="point" />}
      <div className="grow">
        <div className="row apart top">
          <span className={agentId ? undefined : "soft"}>{title}</span>
          <span className="soft small">{formatMoment(at)}</span>
        </div>
        {task && <p className="soft small clamp">{task}</p>}
        {text && <p className={isFinding ? "calm words" : "words"}>{text}</p>}
      </div>
    </li>
  );
}
