import type { ReactNode } from 'react';

export type BadgeTone = 'critical' | 'danger' | 'warn' | 'info' | 'success' | 'neutral';

const toneClass: Record<BadgeTone, string> = {
  critical: 'border-danger bg-danger text-bg',
  danger: 'border-current text-danger',
  warn: 'border-current text-warn',
  info: 'border-current text-info',
  success: 'border-current text-success',
  neutral: 'border-current text-muted',
};

type BadgeProps = {
  tone: BadgeTone;
  children: ReactNode;
};

export function Badge({ tone, children }: BadgeProps) {
  return (
    <span
      className={`inline-block rounded-full border px-2 py-0.5 text-xs font-semibold whitespace-nowrap ${toneClass[tone]}`}
    >
      {children}
    </span>
  );
}
