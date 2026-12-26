import { useQuery, useQueryClient } from "@tanstack/react-query";
import { useState } from "react";
import { createOrganization, listOrganizations, SignedOutError } from "./api/client";
import { organizationsKey } from "./api/queryClient";
import { OrganizationPicker } from "./OrganizationPicker";
import { Outcomes } from "./Outcomes";
import { SignIn } from "./SignIn";
import { SubmitForm } from "./SubmitForm";

export function App() {
  const queryClient = useQueryClient();
  const [selectedId, setSelectedId] = useState<string>();
  const { data: organizations = [], error } = useQuery({
    queryKey: organizationsKey,
    queryFn: listOrganizations,
  });
  if (error instanceof SignedOutError) {
    return <SignIn />;
  }

  const selected = organizations.find(({ id }) => id === selectedId) ?? organizations[0];

  const create = async (id: string, name: string) => {
    await createOrganization(id, name);
    await queryClient.invalidateQueries({ queryKey: organizationsKey });
    setSelectedId(id);
  };

  return (
    <main>
      <h1>Assembly</h1>
      {error && <p role="alert">Your organizations could not be loaded.</p>}
      <OrganizationPicker
        organizations={organizations}
        selectedId={selected?.id}
        onSelect={setSelectedId}
      />
      {selected && <Outcomes key={selected.id} organization={selected} />}
      <SubmitForm
        label="New organization"
        button="Create"
        onSubmit={create}
        renderInput={(value, onChange) => (
          <input value={value} onChange={(event) => onChange(event.target.value)} />
        )}
      />
    </main>
  );
}
