import type { Project } from "../api/organization";
import type { Outcome } from "../api/work";
import { linkTo, useRoute } from "../route";
import { Icon } from "../ui/Icon";
import { useWorkspace } from "../workspace";
import { WaitingCount } from "./Rail";

interface Props {
  project: Project;
  page: string;
  outcomes: Outcome[];
}

export function ProjectSwitch({ project, page, outcomes }: Props) {
  const address = useRoute().join("/");
  const { organization, projects, teams } = useWorkspace();
  const waiting = outcomes.filter(({ needsYou }) => needsYou);
  const isNeededElsewhere = waiting.some(({ projectId }) => projectId !== project.id);

  // The key closes the menu once a link is followed.
  return (
    <details key={address} className="switch">
      <summary>
        <span className="grow">
          <b>{project.name}</b>
          <br />
          <span className="soft small">{teams.find(({ id }) => id === project.teamId)?.name}</span>
        </span>
        {isNeededElsewhere && (
          <span className="dot" role="img" aria-label="Another project needs you" />
        )}
        <Icon name="down" />
      </summary>
      <div className="menu">
        {projects.map(({ id, name }) => (
          <a
            key={id}
            className="nav"
            href={linkTo(organization.id, id, page)}
            aria-current={id === project.id ? "page" : undefined}
          >
            <span className="grow">{name}</span>
            <WaitingCount count={waiting.filter(({ projectId }) => projectId === id).length} />
          </a>
        ))}
        <hr />
        <a className="nav" href={linkTo(organization.id, project.id, "organization/projects/new")}>
          Add a project
        </a>
      </div>
    </details>
  );
}
