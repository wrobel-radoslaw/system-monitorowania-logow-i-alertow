import { Navigate, useLocation, useParams, type RouteObject } from 'react-router';
import { detailsPath, listPath } from './details-link';
import { EventDetailsPage } from './pages/EventDetailsPage';
import { EventsPage } from './pages/EventsPage';

function LegacyLogsRedirect() {
  const { eventId } = useParams();
  const { search } = useLocation();
  return <Navigate to={eventId ? detailsPath(eventId, search) : listPath(search)} replace />;
}

export const eventsRoutes: RouteObject[] = [
  { path: 'events', element: <EventsPage /> },
  { path: 'events/:eventId', element: <EventDetailsPage /> },
  { path: 'logs', element: <LegacyLogsRedirect /> },
  { path: 'logs/:eventId', element: <LegacyLogsRedirect /> },
];
