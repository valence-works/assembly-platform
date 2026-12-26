import { useState } from "react";
import type { Project } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { type Outcome, setPaused } from "../api/work";
import { linkTo } from "../route";
import { ErrorNote } from "../ui/parts";
import { findLead, useWorkspace } from "../workspace";
import { OutcomeBoard } from "./OutcomeBoard";
import { OutcomeList } from "./OutcomeList";
import { OutcomeTimeline } from "./OutcomeTimeline";

const views = { List: OutcomeList, Board: OutcomeBoard, Timeline: OutcomeTimeline };
type ViewName = keyof typeof views;

interface Props {
  project: Project;
  outcomes: Outcome[] | undefined;
  error: Error | null;
}

export function OutcomesPage({ project, outcomes, error }: Props) {
  const [view, setView] = useState<ViewName>("List");
  const View = views[view];

  return (
    <main className="page">
      <div className="row apart wrap">
        <h1>Outcomes</h1>
        <div className="row wrap">
          <ViewPicker view={view} onPick={setView} />
          <PauseButton />
        </div>
      </div>
      <ErrorNote error={error} />
      {outcomes && (outcomes.length ? <View outcomes={outcomes} /> : <Nothing project={project} />)}
    </main>
  );
}

function ViewPicker({ view, onPick }: { view: ViewName; onPick: (view: ViewName) => void }) {
  return (
    <div className="views" role="group" aria-label="Show work as">
      {(Object.keys(views) as ViewName[]).map((name) => (
        <button key={name} aria-pressed={name === view} onClick={() => onPick(name)}>
          {name}
        </button>
      ))}
    </div>
  );
}

function PauseButton() {
  const { organization, isPaused } = useWorkspace();
  const pause = useRequest(() => setPaused(organization.id, true));

  return (
    !isPaused && (
      <>
        <button
          className="button"
          title="Stops the work of every project"
          disabled={pause.isPending}
          onClick={() => pause.mutate(undefined)}
        >
          Pause everything
        </button>
        <ErrorNote error={pause.error} />
      </>
    )
  );
}

function Nothing({ project }: { project: Project }) {
  const workspace = useWorkspace();
  const name = findLead(workspace, project)?.name ?? "your team";

  return (
    <div className="stack" style={{ marginTop: 40 }}>
      <p className="large">
        Nothing is running. Outcomes appear here once you’ve told {name} what should be different.
      </p>
      <div>
        <a className="button primary" href={linkTo(workspace.organization.id, project.id, "chat")}>
          Talk to {name}
        </a>
      </div>
    </div>
  );
}
