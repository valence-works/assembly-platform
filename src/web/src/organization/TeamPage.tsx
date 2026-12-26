import { useState } from "react";
import { addTeam, pickLead, renameTeam, type Team } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { goTo } from "../route";
import { formatList } from "../ui/format";
import { Mark } from "../ui/Mark";
import { NameSetting, onSubmit, SaveRow, Setting } from "../ui/forms";
import { BackLink, Tabs } from "../ui/parts";
import { listMembers, useWorkspace } from "../workspace";
import { NameForm } from "./NameForm";
import { Row } from "./Row";

export function NewTeamPage({ root }: { root: string }) {
  const { organization } = useWorkspace();
  const add = useRequest(async (id, name: string) => {
    await addTeam({ organizationId: organization.id, id }, name);
    return id;
  });

  return (
    <main className="page narrow stack">
      <BackLink to={`${root}/teams`}>Teams</BackLink>
      <h1>New team</h1>
      <NameForm
        label="Name"
        button="Add this team"
        request={add}
        onSend={(name) => add.mutate(name, { onSuccess: (id) => goTo(`${root}/teams/${id}`) })}
      />
    </main>
  );
}

interface Props {
  root: string;
  team: Team;
}

export function TeamPage({ root, team, tab }: Props & { tab: string }) {
  const link = `${root}/teams/${team.id}`;

  return (
    <main className="page">
      <BackLink to={`${root}/teams`}>Teams</BackLink>
      <h1>{team.name}</h1>
      <Tabs
        tabs={[
          ["Roles", `${link}/roles`],
          ["Settings", `${link}/settings`],
        ]}
        current={`${link}/${tab}`}
      />
      {tab === "settings" ? <TeamSettings team={team} /> : <RoleList link={link} team={team} />}
    </main>
  );
}

function RoleList({ link, team }: { link: string; team: Team }) {
  const { roles, agents } = useWorkspace();

  return (
    <div className="rows">
      {roles
        .filter(({ teamId }) => teamId === team.id)
        .map(({ id, name, instructions }) => {
          const holders = agents.filter(({ roleId }) => roleId === id);
          return (
            <Row key={id} href={`${link}/roles/${id}`} title={name} note={instructions}>
              <span className="row">
                <span className="marks">
                  {holders.map((agent) => (
                    <Mark key={agent.id} agent={agent} size="tiny" />
                  ))}
                </span>
                {holders.length ? formatList(holders.map((agent) => agent.name)) : "Nobody yet"}
              </span>
            </Row>
          );
        })}
      <a className="button" href={`${link}/roles/new`}>
        Add a role
      </a>
    </div>
  );
}

function TeamSettings({ team }: { team: Team }) {
  const workspace = useWorkspace();
  const path = { organizationId: workspace.organization.id, id: team.id };
  const [name, setName] = useState(team.name);
  const [leadId, setLeadId] = useState(team.leadId ?? "");
  const save = useRequest(async (_, input: { name: string; leadId: string }) => {
    await renameTeam(path, input.name);
    if (input.leadId) {
      await pickLead(path, input.leadId);
    }
  });

  return (
    <form onSubmit={onSubmit(() => save.mutate({ name: name.trim(), leadId }))}>
      <NameSetting value={name} onChange={setName} />
      <Setting
        title="Coordinator"
        help="Plans your outcomes, hands out the work and decides the order when outcomes collide. Its role has to allow that."
      >
        <select
          className="field short"
          value={leadId}
          onChange={(event) => setLeadId(event.target.value)}
        >
          {!team.leadId && <option value="">Nobody yet</option>}
          {listMembers(workspace, team.id).map((agent) => (
            <option key={agent.id} value={agent.id}>
              {agent.name}
            </option>
          ))}
        </select>
      </Setting>
      <SaveRow isReady={name.trim() !== ""} request={save} />
    </form>
  );
}
