import type { Project } from "../api/organization";
import { ChatPage } from "../chat/ChatPage";
import { OrganizationPages } from "../organization/OrganizationPages";
import { OutcomePages } from "../outcomes/OutcomePages";
import { useRoute } from "../route";
import { useWorkspace } from "../workspace";
import { Banners } from "./Banners";
import { Rail } from "./Rail";

/**
 * Everything inside an organization. An address holds the organization, the project, and then the page. Pages about
 * the organization itself have a project too, so that the rail stays the same.
 */
export function Frame() {
  const { projects } = useWorkspace();
  const [, projectId, page = "chat"] = useRoute();
  const project = projects.find(({ id }) => id === projectId) ?? projects[0];

  // Assembly makes a first project with every organization.
  return (
    project && (
      <div className="frame">
        <Rail project={project} page={page} />
        <div>
          <Banners project={project} />
          <Page key={project.id} project={project} page={page} />
        </div>
      </div>
    )
  );
}

function Page({ project, page }: { project: Project; page: string }) {
  switch (page) {
    case "outcomes":
      return <OutcomePages project={project} />;
    case "organization":
      return <OrganizationPages project={project} />;
    default:
      return <ChatPage project={project} />;
  }
}
