import { useRef, useState } from "react";
import { addRepository, createOrganization } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { goTo, linkTo } from "../route";
import { onSubmit, SaveRow } from "../ui/forms";
import { addStarterTeam, makeStarterIds } from "./starterTeam";

interface Input {
  name: string;
  url: string;
  hasStarterTeam: boolean;
}

export function NewOrganizationPage() {
  const [name, setName] = useState("");
  const [url, setUrl] = useState("");
  const [hasStarterTeam, setHasStarterTeam] = useState(true);
  const create = useCreateOrganization();
  const input = { name: name.trim(), url: url.trim(), hasStarterTeam };
  const submit = onSubmit(() => create.mutate(input, { onSuccess: (id) => goTo(linkTo(id)) }));

  return (
    <main className="page alone">
      <form className="stack loose" onSubmit={submit}>
        <h1 className="huge">Set up your organization</h1>
        <label className="stack">
          <h2>Name</h2>
          <input className="field" value={name} onChange={(event) => setName(event.target.value)} />
        </label>
        <RepositoryField url={url} onChange={setUrl} />
        <TeamChoice hasStarterTeam={hasStarterTeam} onPick={setHasStarterTeam} />
        <SaveRow
          button="Create this organization"
          isReady={input.name !== "" && input.url !== ""}
          request={create}
        />
      </form>
    </main>
  );
}

function RepositoryField({ url, onChange }: { url: string; onChange: (url: string) => void }) {
  return (
    <label className="stack">
      <h2>Repository</h2>
      <span className="soft">
        Where the first project works. Agents only read it, and Assembly opens the pull requests.
        Whoever runs your agents gets to see the code.
      </span>
      <input
        className="field"
        type="url"
        value={url}
        placeholder="https://github.com/…"
        onChange={(event) => onChange(event.target.value)}
      />
    </label>
  );
}

const makeIds = () => ({
  organization: crypto.randomUUID(),
  repository: crypto.randomUUID(),
  starter: makeStarterIds(),
});

/** Goes on where a failed attempt stopped, such as one with a wrong address for the repository. */
function useCreateOrganization() {
  const attempt = useRef<{ name: string; ids: ReturnType<typeof makeIds> }>(undefined);

  return useRequest(async (_, { name, url, hasStarterTeam }: Input) => {
    if (attempt.current?.name !== name) {
      attempt.current = { name, ids: makeIds() };
    }

    const { organization: id, repository, starter } = attempt.current.ids;
    await createOrganization(id, name);
    // The first project and the first team of an organization have its id.
    await addRepository({ organizationId: id, id: repository }, { projectId: id, url });
    if (hasStarterTeam) {
      await addStarterTeam(id, id, starter);
    }

    return id;
  });
}

function TeamChoice(props: { hasStarterTeam: boolean; onPick: (hasStarterTeam: boolean) => void }) {
  return (
    <fieldset className="setting" style={{ display: "block", padding: 0, border: 0 }}>
      <h2>Team</h2>
      <p className="soft">You can change all of it later.</p>
      <label className="option">
        <input
          type="radio"
          name="team"
          checked={props.hasStarterTeam}
          onChange={() => props.onPick(true)}
        />
        <span>
          <b>Start with a lead, two builders and two reviewers</b>
          <br />
          <span className="soft">They can work at once.</span>
        </span>
      </label>
      <label className="option">
        <input
          type="radio"
          name="team"
          checked={!props.hasStarterTeam}
          onChange={() => props.onPick(false)}
        />
        <span>
          <b>Define every role myself</b>
          <br />
          <span className="soft">Nothing works until you have.</span>
        </span>
      </label>
    </fieldset>
  );
}
