import type { Project } from "../api/organization";
import type { Outcome } from "../api/work";
import { formatMoney } from "../ui/format";
import { BackLink, Status, Tabs } from "../ui/parts";
import { linkTo } from "../route";
import { useWorkspace } from "../workspace";
import { Place } from "./glance";
import { HistoryTab } from "./HistoryTab";
import { ObstacleCall } from "./ObstacleCall";
import { ResultTab } from "./ResultTab";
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
  // Only a result that waits, or is the last word, is what the founder comes for.
  const hasResult = outcome.resultCommit !== null;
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
      <ObstacleCall outcome={outcome} />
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
