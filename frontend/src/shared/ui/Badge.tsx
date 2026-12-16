import type { ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';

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
  icon?: LucideIcon;
  children: ReactNode;
};

export function Badge({ tone, icon: Icon, children }: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center gap-1 rounded-full border px-2 py-0.5 text-xs font-semibold whitespace-nowrap ${toneClass[tone]}`}
    >
      {Icon && <Icon aria-hidden="true" className="size-3.5 shrink-0" />}
      {children}
    </span>
  );
}
