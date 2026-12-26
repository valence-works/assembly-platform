import type { Project } from "../api/organization";
import { linkTo } from "../route";
import { Icon } from "../ui/Icon";
import { findLead, useOutcomes, useWorkspace } from "../workspace";
import { ProjectSwitch } from "./ProjectSwitch";

export function Rail({ project, page }: { project: Project; page: string }) {
  const workspace = useWorkspace();
  const { data: outcomes = [] } = useOutcomes(workspace.organization.id);
  const lead = findLead(workspace, project);
  const link = (name: string) => linkTo(workspace.organization.id, project.id, name);
  const waiting = outcomes.filter((o) => o.projectId === project.id && o.needsYou).length;

  return (
    <aside className="rail">
      <a className="brand row" href="#/">
        <Logo />
        Assembly
      </a>
      <ProjectSwitch project={project} page={page} outcomes={outcomes} />
      <nav aria-label="Main">
        <RailLink icon="chat" href={link("chat")} isCurrent={page === "chat"}>
          {lead ? `Chat with ${lead.name}` : "Chat"}
        </RailLink>
        <RailLink icon="outcomes" href={link("outcomes")} isCurrent={page === "outcomes"}>
          Outcomes
          <WaitingCount count={waiting} />
        </RailLink>
      </nav>
      <nav aria-label="Organization" className="last">
        <RailLink
          icon="organization"
          href={link("organization")}
          isCurrent={page === "organization"}
        >
          {workspace.organization.name}
        </RailLink>
      </nav>
    </aside>
  );
}

function Logo() {
  return (
    <svg width="26" height="26" viewBox="0 0 26 26" aria-hidden="true">
      <rect width="11.5" height="11.5" rx="3.5" fill="#10131a" />
      <circle cx="20" cy="5.75" r="5.75" fill="#2450e6" />
      <circle cx="5.75" cy="20" r="5.75" fill="#aab1be" />
      <rect x="14.5" y="14.5" width="11.5" height="11.5" rx="3.5" fill="#10131a" />
    </svg>
  );
}

function RailLink(props: {
  icon: "chat" | "outcomes" | "organization";
  href: string;
  isCurrent: boolean;
  children: React.ReactNode;
}) {
  return (
    <a className="nav" href={props.href} aria-current={props.isCurrent ? "page" : undefined}>
      <Icon name={props.icon} />
      {props.children}
    </a>
  );
}

export function WaitingCount({ count }: { count: number }) {
  return (
    count > 0 && (
      <span className="count">
        {count}
        <span className="hidden"> waiting for you</span>
      </span>
    )
  );
}
