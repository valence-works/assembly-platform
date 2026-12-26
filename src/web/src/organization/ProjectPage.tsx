import { useState } from "react";
import {
  addProject,
  addRepository,
  changeProject,
  moveRepository,
  type Project,
  type Repository,
} from "../api/organization";
import { useRequest } from "../api/useRequest";
import { goTo, linkTo } from "../route";
import { formatList } from "../ui/format";
import { NameSetting, onSubmit, SaveRow, Setting } from "../ui/forms";
import { BackLink } from "../ui/parts";
import { listRepositoriesOf, useWorkspace } from "../workspace";
import { NameForm } from "./NameForm";

interface Details {
  name: string;
  teamId: string;
}

export function NewProjectPage({ root }: { root: string }) {
  const { organization, teams } = useWorkspace();
  const add = useRequest(async (id, details: Details) => {
    await addProject({ organizationId: organization.id, id }, details);
    return id;
  });

  return (
    <main className="page narrow">
      <BackLink to={`${root}/projects`}>Projects</BackLink>
      <h1>New project</h1>
      <DetailsForm
        details={{ name: "", teamId: teams[0]?.id ?? "" }}
        others={[]}
        button="Add this project"
        request={add}
        onSend={(details) =>
          add.mutate(details, {
            onSuccess: (id) => goTo(linkTo(organization.id, id, "organization/projects", id)),
          })
        }
      />
    </main>
  );
}

export function ProjectPage({ root, project }: { root: string; project: Project }) {
  const { organization, projects } = useWorkspace();
  const change = useRequest((_, details: Details) =>
    changeProject({ organizationId: organization.id, id: project.id }, details),
  );

  return (
    <main className="page narrow">
      <BackLink to={`${root}/projects`}>Projects</BackLink>
      <h1>{project.name}</h1>
      <DetailsForm
        details={project}
        others={projects.filter(({ id }) => id !== project.id)}
        button="Save"
        request={change}
        onSend={(details) => change.mutate(details)}
      />
      <Repositories project={project} />
    </main>
  );
}

interface FormProps {
  details: Details;
  /** The other projects, which may share the team. */
  others: Project[];
  button: string;
  request: { isPending: boolean; isSuccess: boolean; error: Error | null };
  onSend: (details: Details) => void;
}

function DetailsForm({ details, others, button, request, onSend }: FormProps) {
  const { teams } = useWorkspace();
  const [name, setName] = useState(details.name);
  const [teamId, setTeamId] = useState(details.teamId);
  const sharing = others.filter((project) => project.teamId === teamId);
  const isChanged = name.trim() !== details.name || teamId !== details.teamId;

  return (
    <form onSubmit={onSubmit(() => onSend({ name: name.trim(), teamId }))}>
      <NameSetting value={name} onChange={setName} />
      <Setting
        title="Team"
        help={
          sharing.length
            ? `Shared with ${formatList(sharing.map((project) => project.name))}.`
            : "Works only on this project."
        }
      >
        <select
          className="field short"
          value={teamId}
          onChange={(event) => setTeamId(event.target.value)}
        >
          {teams.map((team) => (
            <option key={team.id} value={team.id}>
              {team.name}
            </option>
          ))}
        </select>
      </Setting>
      <SaveRow button={button} isReady={name.trim() !== "" && isChanged} request={request} />
    </form>
  );
}

function Repositories({ project }: { project: Project }) {
  const workspace = useWorkspace();
  const organizationId = workspace.organization.id;
  const add = useRequest((id, url: string) =>
    addRepository({ organizationId, id }, { projectId: project.id, url }),
  );

  return (
    <section className="stack" style={{ marginTop: 56 }}>
      <h2>Repositories</h2>
      <p className="soft">
        Each outcome works in one of them. Agents only read them, and Assembly opens the pull
        requests. Whoever runs your agents gets to see the code.
      </p>
      {listRepositoriesOf(workspace, project.id).map((repository) => (
        <RepositoryAddress key={repository.url} repository={repository} />
      ))}
      <NameForm
        label="https://github.com/…"
        type="url"
        button="Add a repository"
        request={add}
        onSend={(url) => add.mutate(url)}
      />
    </section>
  );
}

/** A repository stays, because outcomes refer to it, but it can get another address. */
function RepositoryAddress({ repository }: { repository: Repository }) {
  const { organization } = useWorkspace();
  const move = useRequest((_, url: string) =>
    moveRepository({ organizationId: organization.id, id: repository.id }, url),
  );

  return (
    <NameForm
      label="Address"
      type="url"
      button="Change address"
      value={repository.url}
      request={move}
      onSend={(url) => move.mutate(url)}
    />
  );
}
