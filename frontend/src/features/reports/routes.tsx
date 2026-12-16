import { Navigate, useLocation, useParams, type RouteObject } from 'react-router';
import { episodePath, REPORTS_PATH } from './filters';
import { EpisodeDetailsPage } from './pages/EpisodeDetailsPage';
import { EpisodesPage } from './pages/EpisodesPage';

function LegacyRaportsRedirect() {
  const { episodeId } = useParams();
  const { search } = useLocation();
  return (
    <Navigate
      to={episodeId ? episodePath(episodeId, search) : `${REPORTS_PATH}${search}`}
      replace
    />
  );
}

export const reportsRoutes: RouteObject[] = [
  { path: 'reports', element: <EpisodesPage /> },
  { path: 'reports/:episodeId', element: <EpisodeDetailsPage /> },
  { path: 'raports', element: <LegacyRaportsRedirect /> },
  { path: 'raports/:episodeId', element: <LegacyRaportsRedirect /> },
];
