import { useQueries } from "@tanstack/react-query";
import { listSubmissions, type Outcome, type Submission } from "../api/work";
import { formatList } from "../ui/format";
import { ErrorNote } from "../ui/parts";
import { refreshInterval, useWorkspace } from "../workspace";
import { ResultAnswer } from "./ResultAnswer";
import { useDescribe, useOutcomeLink } from "./useDescribe";
import { useTasks } from "./useTasks";

export function ResultTab({ outcome }: { outcome: Outcome }) {
  return (
    <div className="beside">
      <div className="stack loose">
        <Checks outcome={outcome} />
        <LookForYourself outcome={outcome} />
      </div>
      <aside className="calm stack" aria-label="Your answer">
        <ResultAnswer outcome={outcome} />
      </aside>
    </div>
  );
}

/** The versions of each task, the first version first, or undefined while they are not known. */
function useSubmissions(outcome: Outcome) {
  const { organization } = useWorkspace();
  const queries = useQueries({
    queries: outcome.tasks.map(({ id }) => ({
      queryKey: ["submissions", id],
      queryFn: () =>
        listSubmissions({ organizationId: organization.id, outcomeId: outcome.id, taskId: id }),
      refetchInterval: refreshInterval,
    })),
  });
  return {
    submissions: queries.map(({ data }) => data),
    error: queries.find(({ error }) => error)?.error ?? null,
  };
}

function Checks({ outcome }: { outcome: Outcome }) {
  const { nameOf } = useDescribe();
  const { data: tasks = [], error: tasksError } = useTasks(outcome.id);
  const { submissions, error } = useSubmissions(outcome);

  return (
    <div className="scroll">
      <ErrorNote error={error ?? tasksError} />
      <table className="checks">
        <thead>
          <tr>
            <th scope="col">Done means</th>
            <th scope="col">What the reviewer says</th>
            <th scope="col">Checked by</th>
          </tr>
        </thead>
        <tbody>
          {tasks.map(({ id, check }) => {
            const versions = submissions[outcome.tasks.findIndex((task) => task.id === id)];
            const approval = versions?.at(-1)?.approval;
            return (
              <tr key={id}>
                <th scope="row">{check}</th>
                <td className="words">{approval?.text ?? (versions && "Not reviewed yet")}</td>
                <td>{approval && nameOf(approval.agentId)}</td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <p className="soft small" style={{ marginTop: 18 }}>
        Assembly makes sure that somebody else than the builder reviewed exactly this version. It
        does not run the checks itself.
      </p>
    </div>
  );
}

function LookForYourself({ outcome }: { outcome: Outcome }) {
  const link = useOutcomeLink();
  const { nameOf } = useDescribe();
  const { submissions } = useSubmissions(outcome);
  const { delivery } = outcome;

  return (
    <section className="lines">
      <h2>Look for yourself</h2>
      {delivery?.pullRequestUrl && (
        <div className="row apart wrap">
          <h3>Pull request #{delivery.pullRequestNumber}</h3>
          <a className="button" href={delivery.pullRequestUrl}>
            Open in GitHub
          </a>
        </div>
      )}
      {delivery?.commit && !delivery.pullRequestUrl && (
        <div>
          <h3>Branch</h3>
          <span className="mono">{delivery.branch}</span>
        </div>
      )}
      {outcome.tasks.map((task, index) => (
        <div key={task.id} className="row apart wrap">
          <div className="wide">
            <h3>{task.title}</h3>
            <p className="soft">{describeReview(submissions[index] ?? [], nameOf)}</p>
          </div>
          <a className="button" href={link(outcome, "tasks", task.id)}>
            Read the review
          </a>
        </div>
      ))}
    </section>
  );
}

function describeReview(versions: Submission[], nameOf: (id: string) => string): string {
  const builders = new Set(versions.map(({ agentId }) => nameOf(agentId)));
  const findings = versions.flatMap((version) => version.findings).length;
  const problems = findings === 1 ? "1 problem" : `${String(findings)} problems`;
  return versions.length === 0
    ? ""
    : `Built by ${formatList([...builders])}. The review found ${findings ? problems : "no problems"}.`;
}
