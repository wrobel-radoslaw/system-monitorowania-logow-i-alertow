import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { renderRoutes } from '@/shared/test/render';
import { server } from '@/shared/test/server';
import { routes } from '../router';

function mainNav() {
  return within(screen.getByRole('navigation', { name: 'Main' }));
}

describe('Sidebar', () => {
  it('renders all five nav items in order', () => {
    renderRoutes(routes, ['/dashboard']);

    expect(
      mainNav()
        .getAllByRole('link')
        .map((link) => link.textContent),
    ).toEqual(['Dashboard', 'Events', 'Alerts', 'Reports', 'AI Analysis']);
  });

  it('marks the active item with aria-current="page"', () => {
    renderRoutes(routes, ['/dashboard']);

    expect(mainNav().getByRole('link', { name: 'Dashboard' })).toHaveAttribute(
      'aria-current',
      'page',
    );
    expect(mainNav().getByRole('link', { name: 'Events' })).not.toHaveAttribute('aria-current');
  });

  it('navigates to the page when a nav item is clicked', async () => {
    server.use(
      http.get('*/api/events', () =>
        HttpResponse.json({ items: [], page: 1, pageSize: 10, totalCount: 0, totalPages: 0 }),
      ),
    );
    const { user } = renderRoutes(routes, ['/dashboard']);

    await user.click(mainNav().getByRole('link', { name: 'Events' }));

    expect(await screen.findByRole('heading', { level: 1, name: 'Events' })).toBeInTheDocument();
    expect(mainNav().getByRole('link', { name: 'Events' })).toHaveAttribute('aria-current', 'page');
    expect(mainNav().getByRole('link', { name: 'Dashboard' })).not.toHaveAttribute('aria-current');
  });

  it('keeps AI Analysis active on nested AI routes', () => {
    renderRoutes(routes, ['/ai/anomalies']);

    expect(mainNav().getByRole('link', { name: 'AI Analysis' })).toHaveAttribute(
      'aria-current',
      'page',
    );
  });

  it('toggles between dark and light theme', async () => {
    const { user } = renderRoutes(routes, ['/dashboard']);

    await user.click(screen.getByRole('button', { name: 'Switch to light theme' }));
    expect(document.documentElement.dataset.theme).toBe('light');
    expect(localStorage.getItem('theme')).toBe('light');

    await user.click(screen.getByRole('button', { name: 'Switch to dark theme' }));
    expect(document.documentElement.dataset.theme).toBe('dark');
  });

  it('shows ingest as live when the API is healthy', async () => {
    renderRoutes(routes, ['/dashboard']);

    expect(await screen.findByText('Ingest live · 4 sources')).toBeInTheDocument();
  });

  it('does not claim ingest is live when the API is down', async () => {
    server.use(
      http.get('*/api/health', () =>
        HttpResponse.json({ status: 'unhealthy', database: 'disconnected' }, { status: 503 }),
      ),
    );

    renderRoutes(routes, ['/dashboard']);

    expect(await screen.findByText('API unavailable')).toBeInTheDocument();
    expect(screen.queryByText(/Ingest live/)).not.toBeInTheDocument();
  });
});
