export type NavItem = {
  to: string;
  label: string;
};

export const navItems: NavItem[] = [
  { to: '/dashboard', label: 'Dashboard' },
  { to: '/events', label: 'Events' },
  { to: '/alerts', label: 'Alerts' },
  { to: '/reports', label: 'Reports' },
  { to: '/ai', label: 'AI Analysis' },
];
