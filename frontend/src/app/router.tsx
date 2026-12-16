import { Navigate, type RouteObject } from 'react-router';
import { aiRoutes } from '@/features/ai';
import { alertsRoutes } from '@/features/alerts';
import { dashboardRoutes } from '@/features/dashboard';
import { eventsRoutes } from '@/features/events';
import { reportsRoutes } from '@/features/reports';
import { AppLayout } from './layout/AppLayout';
import { NotFoundPage } from './NotFoundPage';

export const routes: RouteObject[] = [
  {
    path: '/',
    element: <AppLayout />,
    children: [
      { index: true, element: <Navigate to="/dashboard" replace /> },
      ...dashboardRoutes,
      ...eventsRoutes,
      ...alertsRoutes,
      ...reportsRoutes,
      ...aiRoutes,
      { path: '*', element: <NotFoundPage /> },
    ],
  },
];
