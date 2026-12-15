import type { ReactNode } from 'react';

type PillGroupProps = {
  label: string;
  children: ReactNode;
};

export function PillGroup({ label, children }: PillGroupProps) {
  return (
    <div role="group" aria-label={label} className="flex flex-wrap gap-2">
      {children}
    </div>
  );
}
