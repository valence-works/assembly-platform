import { useState } from "react";
import type { Outcome } from "../api/work";
import { linkTo } from "../route";
import { onSubmit } from "../ui/forms";
import { ErrorNote } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { StopOutcome } from "./StopOutcome";
import { useDecide } from "./useDecide";
import { useTasks } from "./useTasks";

type Obstacle = NonNullable<Outcome["obstacle"]>;

interface Props {
  outcome: Outcome;
  obstacle: Obstacle;
  decide: ReturnType<typeof useDecide>;
}

/** What keeps an outcome from going on, with the answers that help. */
export function ObstacleCall({ outcome }: { outcome: Outcome }) {
  const decide = useDecide(outcome);
  const { obstacle, needsYou } = outcome;

  return (
    needsYou === "SolveObstacle" &&
    obstacle && (
      <section className="call stack" style={{ marginTop: 28 }}>
        <h3>{obstacle.text}</h3>
        <div className="row wrap">
          <Answers outcome={outcome} obstacle={obstacle} decide={decide} />
        </div>
        <ErrorNote error={decide.error} />
        <StopOutcome outcome={outcome} />
      </section>
    )
  );
}

function Answers(props: Props) {
  const { outcome, obstacle, decide } = props;
  const { taskId } = obstacle;
  switch (obstacle.kind) {
    case "CapReached":
      return <RaiseCap {...props} />;
    case "AgentStuck":
      return (
        <>
          {taskId && (
            <Answer decide={decide} decision={{ kind: "ReplaceAgent", taskId }}>
              Let someone else continue
            </Answer>
          )}
          <Answer decide={decide} decision={{ kind: "TryAgain" }}>
            Try again
          </Answer>
        </>
      );
    case "ReviewerStuck":
      return (
        <Answer decide={decide} decision={{ kind: "TryAgain" }}>
          Try again
        </Answer>
      );
    case "WaitsInVain":
      return (
        <Answer decide={decide} decision={{ kind: "StopWaiting" }}>
          Start it anyway
        </Answer>
      );
    case "NoRepository":
      return <RepositoryLink outcome={outcome} />;
    case "NoLead":
    case "NoReviewer":
      return <TeamLink outcome={outcome} />;
  }
}

function Answer(props: {
  decide: Props["decide"];
  decision: Parameters<Props["decide"]["mutate"]>[0];
  children: string;
}) {
  return (
    <button
      className="button primary"
      disabled={props.decide.isPending}
      onClick={() => props.decide.mutate(props.decision)}
    >
      {props.children}
    </button>
  );
}

function RaiseCap({ outcome, obstacle: { taskId }, decide }: Props) {
  const { data: tasks = [] } = useTasks(outcome.id);
  const [entered, setEntered] = useState<string>();
  const cap = tasks.find(({ id }) => id === taskId)?.cap ?? outcome.planningCap;
  const amount = entered ?? String(cap * 2);

  return (
    <form
      className="row wrap"
      onSubmit={onSubmit(() => decide.mutate({ kind: "RaiseCap", taskId, cap: Number(amount) }))}
    >
      <label className="row">
        New cap in dollars
        <input
          className="field amount"
          type="number"
          step="0.01"
          value={amount}
          onChange={(event) => setEntered(event.target.value)}
        />
      </label>
      <button className="button primary" disabled={decide.isPending}>
        Raise the cap
      </button>
    </form>
  );
}

function RepositoryLink({ outcome }: { outcome: Outcome }) {
  return (
    <SetupLink outcome={outcome} page={["projects", outcome.projectId]}>
      Add a repository
    </SetupLink>
  );
}

function TeamLink({ outcome }: { outcome: Outcome }) {
  const { projects } = useWorkspace();
  const teamId = projects.find(({ id }) => id === outcome.projectId)?.teamId ?? "";
  const isLead = outcome.obstacle?.kind === "NoLead";

  return (
    <SetupLink outcome={outcome} page={["teams", teamId, isLead ? "settings" : "roles"]}>
      {isLead ? "Pick a coordinator" : "Look at the team"}
    </SetupLink>
  );
}

function SetupLink(props: { outcome: Outcome; page: string[]; children: string }) {
  const { organization } = useWorkspace();

  return (
    <a
      className="button primary"
      href={linkTo(organization.id, props.outcome.projectId, "organization", ...props.page)}
    >
      {props.children}
    </a>
  );
}
