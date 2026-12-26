import { useQuery } from "@tanstack/react-query";
import { SignedOutError } from "./api/client";
import { listOrganizations, type Organization } from "./api/organization";
import { organizationsKey } from "./api/queryClient";
import { Frame } from "./frame/Frame";
import { NewOrganizationPage } from "./organization/NewOrganizationPage";
import { linkTo, useRoute } from "./route";
import { SignIn } from "./SignIn";
import { ErrorNote } from "./ui/parts";
import { useLoadedWorkspace, WorkspaceContext } from "./workspace";

export function App() {
  const [organizationId] = useRoute();
  const { data: organizations, error } = useQuery({
    queryKey: organizationsKey,
    queryFn: listOrganizations,
  });
  if (error instanceof SignedOutError) {
    return <SignIn />;
  }

  if (!organizations) {
    return (
      <main className="page">
        <ErrorNote error={error} />
      </main>
    );
  }

  const organization = organizations.find(({ id }) => id === organizationId);
  if (organization) {
    return <InOrganization key={organization.id} organization={organization} />;
  }

  return organizationId === "new" || organizations.length === 0 ? (
    <NewOrganizationPage />
  ) : (
    <OrganizationsPage organizations={organizations} />
  );
}

function InOrganization({ organization }: { organization: Organization }) {
  const { data: workspace, error } = useLoadedWorkspace(organization);

  return workspace ? (
    <WorkspaceContext value={workspace}>
      <Frame />
    </WorkspaceContext>
  ) : (
    <main className="page">
      <ErrorNote error={error} />
    </main>
  );
}

function OrganizationsPage({ organizations }: { organizations: Organization[] }) {
  return (
    <main className="page alone">
      <h1>Your organizations</h1>
      <div className="rows">
        {organizations.map(({ id, name }) => (
          <a key={id} href={linkTo(id)}>
            <h3>{name}</h3>
          </a>
        ))}
        <a className="button" href={linkTo("new")}>
          Add an organization
        </a>
      </div>
    </main>
  );
}
