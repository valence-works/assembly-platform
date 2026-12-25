import { useQuery, useQueryClient } from "@tanstack/react-query";
import { listOutcomes, type Organization, type Outcome, stateOutcome } from "./api/client";
import { SubmitForm } from "./SubmitForm";

const refreshInterval = 2000;

const stateLabels: Record<Outcome["state"], string> = {
  Received: "Received",
  WaitingForPlan: "Waiting for a plan",
  PlanProposed: "Plan waiting for your approval",
  InProgress: "In progress",
  Ready: "Ready for you to judge",
  Accepted: "Accepted",
  Rejected: "Rejected",
};

export function Outcomes({ organization }: { organization: Organization }) {
  const queryClient = useQueryClient();
  const queryKey = ["outcomes", organization.id];
  const { data: outcomes = [], isError } = useQuery({
    queryKey,
    queryFn: () => listOutcomes(organization.id),
    refetchInterval: refreshInterval,
  });

  const state = async (id: string, statement: string) => {
    await stateOutcome(organization.id, id, statement);
    await queryClient.invalidateQueries({ queryKey });
  };

  return (
    <section aria-label={organization.name}>
      <SubmitForm
        label={`What should ${organization.name} achieve?`}
        button="Send"
        onSubmit={state}
        renderInput={(value, onChange) => (
          <textarea value={value} rows={4} onChange={(event) => onChange(event.target.value)} />
        )}
      />
      {isError && <p role="alert">Outcomes could not be loaded.</p>}
      <OutcomeList outcomes={outcomes} />
    </section>
  );
}

function OutcomeList({ outcomes }: { outcomes: Outcome[] }) {
  return (
    <ul>
      {outcomes.map(({ id, statement, state }) => (
        <li key={id}>
          <p>{statement}</p>
          <small>{stateLabels[state]}</small>
        </li>
      ))}
    </ul>
  );
}
