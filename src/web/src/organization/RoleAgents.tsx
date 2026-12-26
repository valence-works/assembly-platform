import {
  addAgent,
  type Agent,
  type AgentProgram,
  pickProgram,
  type Role,
} from "../api/organization";
import { useRequest } from "../api/useRequest";
import { Mark } from "../ui/Mark";
import { ErrorNote } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { NameForm } from "./NameForm";

export function RoleAgents({ role }: { role: Role }) {
  const { organization, agents } = useWorkspace();
  const add = useRequest((id, name: string) =>
    addAgent({ organizationId: organization.id, id }, { name, roleId: role.id }),
  );

  return (
    <section className="stack" style={{ marginTop: 56 }}>
      <h2>Agents</h2>
      <p className="soft">
        Every agent of this role has the same instructions and may do the same.
      </p>
      {agents
        .filter(({ roleId }) => roleId === role.id)
        .map((agent) => (
          <AgentRow key={agent.id} agent={agent} />
        ))}
      <NameForm label="Name of a new agent" button="Add an agent" request={add} />
    </section>
  );
}

const describe = ({ name, isContained }: AgentProgram) =>
  isContained ? name : `${name}, without a container`;

function AgentRow({ agent }: { agent: Agent }) {
  const { organization, programs } = useWorkspace();
  const [standard] = programs;
  const pick = useRequest((_, program: string | null) =>
    pickProgram({ organizationId: organization.id, id: agent.id }, program),
  );

  return (
    <div className="row apart wrap">
      <span className="row">
        <Mark agent={agent} />
        <b>{agent.name}</b>
      </span>
      {standard && (
        <label className="row">
          <span className="soft">Program</span>
          <select
            className="field"
            value={agent.program ?? ""}
            disabled={pick.isPending}
            onChange={(event) => pick.mutate(event.target.value || null)}
          >
            <option value="">The default, {describe(standard)}</option>
            {programs.map((program) => (
              <option key={program.name} value={program.name}>
                {describe(program)}
              </option>
            ))}
            {agent.program && !programs.some(({ name }) => name === agent.program) && (
              <option value={agent.program}>{agent.program}, which is not set up</option>
            )}
          </select>
        </label>
      )}
      <ErrorNote error={pick.error} />
    </div>
  );
}
