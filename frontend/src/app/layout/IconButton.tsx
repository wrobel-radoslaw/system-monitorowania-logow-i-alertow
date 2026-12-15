import type { ButtonHTMLAttributes, Ref } from 'react';

type IconButtonProps = Omit<ButtonHTMLAttributes<HTMLButtonElement>, 'aria-label'> & {
  label: string;
  ref?: Ref<HTMLButtonElement>;
};

export function IconButton({ label, className = '', ...props }: IconButtonProps) {
  return (
    <button
      type="button"
      aria-label={label}
      title={label}
      className={`flex size-10 shrink-0 cursor-pointer items-center justify-center rounded-lg border border-border text-text transition-colors duration-150 hover:border-muted hover:bg-hover ${className}`}
      {...props}
    />
  );
}
