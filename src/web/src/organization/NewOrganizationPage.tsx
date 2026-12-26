import { useRef, useState } from "react";
import { addRepository, createOrganization, moveRepository } from "../api/organization";
import { useRequest } from "../api/useRequest";
import { goTo, linkTo } from "../route";
import { EditForm } from "../ui/forms";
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

  return (
    <main className="page alone stack loose">
      <h1 className="huge">Set up your organization</h1>
      <EditForm
        button="Create this organization"
        isReady={input.name !== "" && input.url !== ""}
        request={create}
        onSave={() => create.mutate(input, { onSuccess: (id) => goTo(linkTo(id)) })}
      >
        <div className="stack loose">
          <label className="stack">
            <span className="heading">Name</span>
            <input
              className="field"
              value={name}
              readOnly={create.hasName}
              onChange={(event) => setName(event.target.value)}
            />
          </label>
          <RepositoryField url={url} onChange={setUrl} />
          <TeamChoice hasStarterTeam={hasStarterTeam} onPick={setHasStarterTeam} />
        </div>
      </EditForm>
    </main>
  );
}

function RepositoryField({ url, onChange }: { url: string; onChange: (url: string) => void }) {
  return (
    <label className="stack">
      <span className="heading">Repository</span>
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

/**
 * Goes on where a failed attempt stopped, such as one with a wrong address for the repository. The organization keeps
 * the name that it got in the first attempt.
 */
function useCreateOrganization() {
  const [ids] = useState(makeIds);
  const [hasName, setHasName] = useState(false);
  const hasRepository = useRef(false);

  const request = useRequest(async (_, { name, url, hasStarterTeam }: Input) => {
    const { organization: id, repository, starter } = ids;
    const path = { organizationId: id, id: repository };
    await createOrganization(id, name);
    setHasName(true);
    // The first project and the first team of an organization have its id.
    await (hasRepository.current
      ? moveRepository(path, url)
      : addRepository(path, { projectId: id, url }));
    hasRepository.current = true;
    if (hasStarterTeam) {
      await addStarterTeam(id, id, starter);
    }

    return id;
  });
  return { ...request, hasName };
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
