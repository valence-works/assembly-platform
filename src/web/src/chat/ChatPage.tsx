import { useQuery } from "@tanstack/react-query";
import type { Project } from "../api/organization";
import { listConversation } from "../api/work";
import { Mark } from "../ui/Mark";
import { ErrorNote } from "../ui/parts";
import { findLead, refreshInterval, useOutcomes, useWorkspace } from "../workspace";
import { Composer } from "./Composer";
import { Conversation } from "./Conversation";

/** The conversation of the founder with the team of a project. */
export function ChatPage({ project }: { project: Project }) {
  const workspace = useWorkspace();
  const organizationId = workspace.organization.id;
  const lead = findLead(workspace, project);
  const { data: outcomes = [], error: outcomesError } = useOutcomes(organizationId);
  const { data: entries, error } = useQuery({
    queryKey: ["conversation", project.id],
    queryFn: () => listConversation(organizationId, project.id),
    refetchInterval: refreshInterval,
  });
  const name = lead?.name ?? "your team";

  return (
    <main className="page chat">
      {entries?.length === 0 ? (
        <div className="stack messages">
          {lead && <Mark agent={lead} size="big" />}
          <h1 className="huge">What should be different?</h1>
          <p className="soft large">
            Tell {name} in your own words. {lead ? lead.name : "The lead"} plans the work, splits it
            over the team and keeps parallel work from colliding.
          </p>
        </div>
      ) : (
        <>
          <div className="row">
            {lead && <Mark agent={lead} />}
            <div>
              <h2>{lead?.name ?? project.name}</h2>
              <p className="soft small">Coordinator in {project.name}</p>
            </div>
          </div>
          <Conversation project={project} entries={entries ?? []} outcomes={outcomes} />
        </>
      )}
      <ErrorNote error={error ?? outcomesError} />
      <Composer project={project} name={name} />
    </main>
  );
}
