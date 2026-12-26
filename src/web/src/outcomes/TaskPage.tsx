import type { Outcome, Task } from "../api/work";
import { formatMoney } from "../ui/format";
import { BackLink, ErrorNote, Status } from "../ui/parts";
import { taskStates } from "./describeOutcome";
import { Events } from "./Events";
import { ObstacleCall } from "./ObstacleCall";
import { useDecide } from "./useDecide";
import { useDescribe, useOutcomeLink } from "./useDescribe";
import { useHappened } from "./useHappened";
import { useTasks } from "./useTasks";

export function TaskPage({ outcome, taskId }: { outcome: Outcome; taskId: string }) {
  const link = useOutcomeLink();
  const { data: tasks = [], error } = useTasks(outcome.id);
  const { history, sessions, error: historyError } = useHappened(outcome);
  const task = tasks.find(({ id }) => id === taskId);
  const summary = outcome.tasks.find(({ id }) => id === taskId);
  const isHeldUp = outcome.obstacle?.taskId === taskId;

  return (
    <main className="page narrow">
      <BackLink to={link(outcome, "tasks")}>All tasks</BackLink>
      <ErrorNote error={error ?? historyError} />
      {task && summary && <Heading outcome={outcome} task={task} summary={summary} />}
      {isHeldUp && <ObstacleCall outcome={outcome} />}
      <Events
        history={history.filter((entry) => entry.taskId === taskId)}
        sessions={sessions.filter((session) => session.taskId === taskId)}
      />
    </main>
  );
}

type Summary = Outcome["tasks"][number];

function Heading(props: { outcome: Outcome; task: Task; summary: Summary }) {
  const { outcome, task, summary } = props;
  const { nameOf } = useDescribe();
  const { tone, label } = taskStates[summary.state];

  return (
    <>
      <div className="row apart top wrap">
        <div className="wide">
          <h1>{task.title}</h1>
          <p className="soft large" style={{ marginTop: 12 }}>
            Done means: {task.check}
          </p>
        </div>
        {outcome.obstacle?.taskId !== task.id && (
          <ReplaceButton key={summary.agentId} outcome={outcome} task={summary} />
        )}
      </div>
      <div className="row wrap soft" style={{ marginTop: 22, gap: "8px 26px" }}>
        <Status tone={tone}>{label}</Status>
        {summary.agentId && <span>With {nameOf(summary.agentId)}</span>}
        <span>
          {formatMoney(task.spent)} of {formatMoney(task.cap)} spent
        </span>
      </div>
    </>
  );
}

/** For when the founder does not want to wait until Assembly notices that an agent is stuck. */
function ReplaceButton(props: { outcome: Outcome; task: Summary }) {
  const { state, agentId, id } = props.task;
  const { nameOf } = useDescribe();
  const decide = useDecide(props.outcome);
  const isBusy = state === "Building" || state === "BeingFixed";

  return (
    isBusy &&
    agentId && (
      <div>
        <button
          className="button"
          title="Another agent goes on from what is there"
          disabled={decide.isPending}
          onClick={() => decide.mutate({ kind: "ReplaceAgent", taskId: id })}
        >
          Replace {nameOf(agentId)}
        </button>
        <ErrorNote error={decide.error} />
      </div>
    )
  );
}
