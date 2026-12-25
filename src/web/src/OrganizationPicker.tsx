import type { Organization } from "./api/client";

interface OrganizationPickerProps {
  organizations: Organization[];
  selectedId: string | undefined;
  onSelect: (id: string) => void;
}

export function OrganizationPicker(props: OrganizationPickerProps) {
  const { organizations, selectedId, onSelect } = props;

  return (
    <nav aria-label="Organizations">
      {organizations.map(({ id, name }) => (
        <button
          key={id}
          aria-current={id === selectedId}
          onClick={() => {
            onSelect(id);
          }}
        >
          {name}
        </button>
      ))}
    </nav>
  );
}
