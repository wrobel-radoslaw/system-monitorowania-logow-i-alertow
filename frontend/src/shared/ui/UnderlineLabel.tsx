import type { ReactNode } from 'react';

type UnderlineLabelProps = {
  children: ReactNode;
  gap?: string;
};

export function UnderlineLabel({ children, gap = 'pb-1.5' }: UnderlineLabelProps) {
  return (
    <span
      className={`inline-block border-b-2 border-transparent transition-colors duration-200 group-aria-[current=page]:border-accent ${gap}`}
    >
      {children}
    </span>
  );
}
