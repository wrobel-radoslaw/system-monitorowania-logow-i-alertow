import type { NavIconName } from './NavIcon';

export type NavItem = {
  to: string;
  label: string;
  shortLabel: string;
  icon: NavIconName;
};

export const navItems: NavItem[] = [
  { to: '/dashboard', label: 'Dashboard', shortLabel: 'Dashboard', icon: 'dashboard' },
  { to: '/events', label: 'Events', shortLabel: 'Events', icon: 'events' },
  { to: '/alerts', label: 'Alerts', shortLabel: 'Alerts', icon: 'alerts' },
  { to: '/raports', label: 'Reports', shortLabel: 'Reports', icon: 'reports' },
  { to: '/ai', label: 'AI Analysis', shortLabel: 'AI', icon: 'ai' },
];
