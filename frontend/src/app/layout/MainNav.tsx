import { NavLink } from 'react-router';
import { UnderlineLabel } from '@/shared/ui/UnderlineLabel';
import { navItems } from './nav-items';

type Variant = 'sidebar' | 'tabs';

const listClass: Record<Variant, string> = {
  sidebar: 'flex flex-col gap-1',
  tabs: 'flex gap-1',
};

const linkClass: Record<Variant, string> = {
  sidebar:
    'block rounded-lg px-3.5 py-2.5 text-[17px] hover:bg-hover hover:text-text aria-[current=page]:text-text',
  tabs: 'block rounded-t-lg px-3 pt-3 text-[17px] whitespace-nowrap hover:bg-hover hover:text-text aria-[current=page]:text-text',
};

const labelGap: Record<Variant, string> = {
  sidebar: 'pb-1.5',
  tabs: 'pb-3',
};

type MainNavProps = {
  variant: Variant;
  label?: string;
  onNavigate?: () => void;
  className?: string;
};

export function MainNav({ variant, label = 'Main', onNavigate, className = '' }: MainNavProps) {
  return (
    <nav aria-label={label} className={className}>
      <ul className={listClass[variant]}>
        {navItems.map((item) => (
          <li key={item.to}>
            <NavLink
              to={item.to}
              onClick={onNavigate}
              className={`group text-muted transition-colors duration-150 ${linkClass[variant]}`}
            >
              <UnderlineLabel gap={labelGap[variant]}>{item.label}</UnderlineLabel>
            </NavLink>
          </li>
        ))}
      </ul>
    </nav>
  );
}
