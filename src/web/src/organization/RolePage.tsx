import { useQuery } from "@tanstack/react-query";
import { useState } from "react";
import {
  addRole,
  changeRole,
  getPermissions,
  type Permission,
  type Role,
  setPermissions,
  type Team,
} from "../api/organization";
import { useRequest } from "../api/useRequest";
import { goTo } from "../route";
import { NameSetting, onSubmit, SaveRow, Setting } from "../ui/forms";
import { BackLink, ErrorNote } from "../ui/parts";
import { useWorkspace } from "../workspace";
import { allPermissions, permissionLabels } from "./permissions";
import { RoleAgents } from "./RoleAgents";

interface Props {
  root: string;
  team: Team;
  /** Undefined for a new one. */
  role: Role | undefined;
}

interface RoleDetails {
  name: string;
  instructions: string;
  permissions: Permission[];
}

export function RolePage({ root, team, role }: Props) {
  const { organization } = useWorkspace();
  const link = `${root}/teams/${team.id}/roles`;
  const { data: permissions, error } = useQuery({
    queryKey: ["permissions", role?.id],
    queryFn: () => (role ? getPermissions(organization.id, role.id) : []),
  });
  const save = useSaveRole(team, role);
  const open = (id: string) => {
    if (!role) {
      goTo(`${link}/${id}`);
    }
  };

  return (
    <main className="page narrow">
      <BackLink to={link}>{team.name}</BackLink>
      <h1>{role?.name ?? "New role"}</h1>
      <ErrorNote error={error} />
      {permissions && (
        <RoleForm
          details={{ name: "", instructions: "", ...role, permissions }}
          request={save}
          onSend={(details) => save.mutate(details, { onSuccess: open })}
        />
      )}
      {role ? (
        <RoleAgents role={role} />
      ) : (
        <p className="soft form-end">You can add agents once the role is there.</p>
      )}
    </main>
  );
}

function useSaveRole({ id: teamId }: Team, role: Role | undefined) {
  const { organization } = useWorkspace();
  const organizationId = organization.id;

  return useRequest(async (newId, { name, instructions, permissions }: RoleDetails) => {
    const id = role?.id ?? newId;
    await (role
      ? changeRole({ organizationId, id }, { name, instructions })
      : addRole({ organizationId, id }, { name, instructions, teamId }));
    await setPermissions(organizationId, id, permissions);
    return id;
  });
}

interface FormProps {
  details: RoleDetails;
  request: { isPending: boolean; isSuccess: boolean; error: Error | null };
  onSend: (details: RoleDetails) => void;
}

function RoleForm({ details, request, onSend }: FormProps) {
  const [name, setName] = useState(details.name);
  const [instructions, setInstructions] = useState(details.instructions);
  const [permissions, setChecked] = useState(details.permissions);
  const submit = onSubmit(() =>
    onSend({ name: name.trim(), instructions: instructions.trim(), permissions }),
  );

  return (
    <form onSubmit={submit}>
      <NameSetting value={name} onChange={setName} />
      <Setting title="Instructions" help="What an agent with this role reads before it starts.">
        <textarea
          className="field"
          rows={5}
          value={instructions}
          onChange={(event) => setInstructions(event.target.value)}
        />
      </Setting>
      <PermissionField checked={permissions} onChange={setChecked} />
      <SaveRow isReady={name.trim() !== "" && instructions.trim() !== ""} request={request} />
    </form>
  );
}

function PermissionField(props: {
  checked: Permission[];
  onChange: (permissions: Permission[]) => void;
}) {
  const flip = (permission: Permission) =>
    props.checked.includes(permission)
      ? props.checked.filter((other) => other !== permission)
      : [...props.checked, permission];

  return (
    <fieldset className="setting">
      <h2>May do</h2>
      <div className="stack">
        {allPermissions.map((permission) => (
          <label key={permission} className="row top">
            <input
              type="checkbox"
              checked={props.checked.includes(permission)}
              onChange={() => props.onChange(flip(permission))}
            />
            {permissionLabels[permission]}
          </label>
        ))}
      </div>
    </fieldset>
  );
}
