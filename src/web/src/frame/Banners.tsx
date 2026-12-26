import { useQuery } from "@tanstack/react-query";
import type { Project } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { listStoppedSteps, restartStep, setPaused, type StoppedStep } from "../api/work";
import { linkTo } from "../route";
import { ErrorNote } from "../ui/parts";
import { listRepositoriesOf, useWorkspace } from "../workspace";

/** What the founder must know on every page, because no work goes on until it is solved. */
export function Banners({ project }: { project: Project }) {
  const { organization, programs, isPaused } = useWorkspace();
  const { data: stoppedSteps = [] } = useQuery({
    queryKey: ["stopped-steps", organization.id],
    queryFn: () => listStoppedSteps(organization.id),
    refetchInterval: 10_000,
  });

  return (
    <>
      {isPaused && <PausedBanner />}
      {programs.length === 0 && (
        <p className="banner">
          <b>No agent can start yet.</b> Tell Assembly which agent program to run.{" "}
          <a href="https://github.com/valence-works/assembly-platform/blob/main/docs/agents.md">
            How to set up agents
          </a>
        </p>
      )}
      <SetupBanner project={project} />
      {stoppedSteps.map((step) => (
        <StoppedStepBanner key={step.id} step={step} />
      ))}
    </>
  );
}

function PausedBanner() {
  const { organization } = useWorkspace();
  const resume = useRequest(() => setPaused(organization.id, false));

  return (
    <div className="banner row apart wrap">
      <span>
        <b>All work is paused.</b> Nothing new starts. Everything submitted is kept.
      </span>
      <button className="button" onClick={() => resume.mutate(undefined)}>
        Resume
      </button>
      <ErrorNote error={resume.error} />
    </div>
  );
}

/** A project cannot do anything without a repository to work in and a lead to plan. */
function SetupBanner({ project }: { project: Project }) {
  const workspace = useWorkspace();
  const link = (...page: string[]) =>
    linkTo(workspace.organization.id, project.id, "organization", ...page);
  if (listRepositoriesOf(workspace, project.id).length === 0) {
    return (
      <p className="banner">
        <b>{project.name} has no repository yet,</b> so nothing can be built.{" "}
        <a href={link("projects", project.id)}>Add one</a>
      </p>
    );
  }

  const team = workspace.teams.find(({ id }) => id === project.teamId);
  return (
    team &&
    !team.leadId && (
      <p className="banner">
        <b>{team.name} has no coordinator yet,</b> so nothing gets planned.{" "}
        <a href={link("teams", team.id, "settings")}>Pick one</a>
      </p>
    )
  );
}

function StoppedStepBanner({ step }: { step: StoppedStep }) {
  const { organization } = useWorkspace();
  const restart = useRequest(() => restartStep(organization.id, step.id));

  return (
    <div className="banner row apart wrap">
      <span className="wide">
        <b>Something inside Assembly keeps failing.</b> {step.error}
      </span>
      <button
        className="button"
        disabled={restart.isPending}
        onClick={() => restart.mutate(undefined)}
      >
        Try again
      </button>
      <ErrorNote error={restart.error} />
    </div>
  );
}
