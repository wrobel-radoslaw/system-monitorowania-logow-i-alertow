import type { HTMLAttributes } from 'react';

export function CardTitle({ className = '', ...props }: HTMLAttributes<HTMLHeadingElement>) {
  return <h2 className={`text-[17px] font-bold ${className}`} {...props} />;
}
