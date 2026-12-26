import type { Project } from "../api/organization";
import { linkTo, useRoute } from "../route";
import { formatList, formatRepository } from "../ui/format";
import { Mark } from "../ui/Mark";
import { Tabs } from "../ui/parts";
import { listMembers, listRepositoriesOf, useWorkspace } from "../workspace";
import { NewProjectPage, ProjectPage } from "./ProjectPage";
import { RolePage } from "./RolePage";
import { Row } from "./Row";
import { RulesTab } from "./RulesTab";
import { NewTeamPage, TeamPage } from "./TeamPage";

/** The setup of an organization: its projects, its teams with their roles, and its rules. */
export function OrganizationPages({ project }: { project: Project }) {
  const { organization, projects, teams, roles } = useWorkspace();
  const [, , , section = "projects", id, tab, roleId] = useRoute();
  const root = linkTo(organization.id, project.id, "organization");
  const team = teams.find((candidate) => candidate.id === id);
  const opened = projects.find((candidate) => candidate.id === id);
  if (section === "projects" && id === "new") {
    return <NewProjectPage root={root} />;
  }

  if (section === "teams" && id === "new") {
    return <NewTeamPage root={root} />;
  }

  if (section === "projects" && opened) {
    return <ProjectPage key={opened.id} root={root} project={opened} />;
  }

  if (section === "teams" && team) {
    const role = roles.find((candidate) => candidate.id === roleId);
    return roleId ? (
      <RolePage key={roleId} root={root} team={team} role={role} />
    ) : (
      <TeamPage key={team.id} root={root} team={team} tab={tab ?? "roles"} />
    );
  }

  return <Overview root={root} section={section} />;
}

function Overview({ root, section }: { root: string; section: string }) {
  const { organization } = useWorkspace();
  const tabs: [string, string][] = [
    ["Projects", `${root}/projects`],
    ["Teams", `${root}/teams`],
    ["Rules", `${root}/rules`],
  ];

  return (
    <main className="page">
      <h1>{organization.name}</h1>
      <Tabs tabs={tabs} current={`${root}/${section}`} />
      {section === "projects" && <ProjectList root={root} />}
      {section === "teams" && <TeamList root={root} />}
      {section === "rules" && <RulesTab />}
    </main>
  );
}

function ProjectList({ root }: { root: string }) {
  const workspace = useWorkspace();
  const { projects, teams } = workspace;

  return (
    <div className="rows">
      {projects.map(({ id, name, teamId }) => {
        const repositories = listRepositoriesOf(workspace, id).map(({ url }) =>
          formatRepository(url),
        );
        return (
          <Row
            key={id}
            href={`${root}/projects/${id}`}
            title={name}
            note={repositories.join(", ") || "No repository yet"}
          >
            {teams.find((team) => team.id === teamId)?.name}
          </Row>
        );
      })}
      <a className="button" href={`${root}/projects/new`}>
        Add a project
      </a>
    </div>
  );
}

function TeamList({ root }: { root: string }) {
  const workspace = useWorkspace();
  const { projects, teams } = workspace;

  return (
    <div className="rows">
      {teams.map(({ id, name }) => {
        const names = projects.filter(({ teamId }) => teamId === id).map((project) => project.name);
        return (
          <Row
            key={id}
            href={`${root}/teams/${id}`}
            title={name}
            note={names.length ? `Works on ${formatList(names)}` : "No project yet"}
          >
            <span className="marks">
              {listMembers(workspace, id).map((agent) => (
                <Mark key={agent.id} agent={agent} size="tiny" />
              ))}
            </span>
          </Row>
        );
      })}
      <a className="button" href={`${root}/teams/new`}>
        Add a team
      </a>
    </div>
  );
}
