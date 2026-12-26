import type { Project } from "../api/organization";
import type { Outcome } from "../api/work";
import { PlanCard } from "../chat/PlanCard";
import { QuestionCard } from "../chat/QuestionCard";
import { formatMoney } from "../ui/format";
import { BackLink, Status, Tabs } from "../ui/parts";
import { linkTo } from "../route";
import { useWorkspace } from "../workspace";
import { hasCurrentResult } from "./describeOutcome";
import { Place } from "./glance";
import { HistoryTab } from "./HistoryTab";
import { ObstacleCall } from "./ObstacleCall";
import { ResultTab } from "./ResultTab";
import { StopOutcome } from "./StopOutcome";
import { TasksTab } from "./TasksTab";
import { useDescribe, useOutcomeLink } from "./useDescribe";

interface Props {
  project: Project;
  outcome: Outcome;
  tab: string | undefined;
}

export function OutcomePage({ project, outcome, tab }: Props) {
  const { organization } = useWorkspace();
  const { describe } = useDescribe();
  const link = useOutcomeLink();
  const { tone, label, now } = describe(outcome);
  const hasResult = hasCurrentResult(outcome);
  const current = tab ?? (hasResult ? "result" : "tasks");
  const tabs: [string, string][] = [
    ["Tasks", link(outcome, "tasks")],
    ["History", link(outcome, "history")],
  ];

  return (
    <main className="page">
      <BackLink to={linkTo(organization.id, project.id, "outcomes")}>Outcomes</BackLink>
      <div className="row apart wrap">
        <Status tone={tone}>{label}</Status>
        <span className="row soft small">
          <Place outcome={outcome} />
          {formatMoney(outcome.spent)} spent
        </span>
      </div>
      <h1 className="words" style={{ marginTop: 12 }}>
        {outcome.statement}
      </h1>
      <p className="soft large" style={{ marginTop: 12 }}>
        {now}
      </p>
      <Call outcome={outcome} />
      <Tabs
        tabs={hasResult ? [["Result", link(outcome, "result")], ...tabs] : tabs}
        current={link(outcome, current)}
      />
      {current === "result" && <ResultTab outcome={outcome} />}
      {current === "tasks" && <TasksTab outcome={outcome} />}
      {current === "history" && <HistoryTab outcome={outcome} />}
    </main>
  );
}

/** What the founder can do about an outcome. What they can do with a result is beside that result. */
function Call({ outcome }: { outcome: Outcome }) {
  const { needsYou, question, state } = outcome;
  if (needsYou === "SolveObstacle") {
    return <ObstacleCall outcome={outcome} />;
  }

  const isOpen = state !== "Accepted" && state !== "Rejected" && !hasCurrentResult(outcome);
  return (
    <div className="stack" style={{ marginTop: 28 }}>
      {needsYou === "JudgePlan" && <PlanCard outcome={outcome} />}
      {needsYou === "AnswerQuestion" && question && (
        <QuestionCard outcome={outcome} question={question} />
      )}
      {isOpen && <StopOutcome outcome={outcome} />}
    </div>
  );
}
