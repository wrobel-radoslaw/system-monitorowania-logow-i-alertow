import { screen } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { renderRoutes } from '@/shared/test/render';
import { server } from '@/shared/test/server';
import { eventsRoutes } from '../routes';
import type { EventDto, PaginatedEventsDto } from '../types';

const first: EventDto = {
  eventId: 'evt-1',
  machineId: 'press-01',
  timestamp: '2026-12-15T12:00:00.000Z',
  severity: 'ERROR',
  code: 'TEMP_HIGH',
  message: 'Temperature above limit',
  status: 'NEW',
};
const second: EventDto = {
  eventId: 'evt-2',
  machineId: 'cnc-03',
  timestamp: '2026-12-15T11:59:00.000Z',
  severity: 'CRITICAL',
  code: 'SPINDLE_STOP',
  message: 'Spindle stopped',
  status: 'ACKNOWLEDGED',
};

function stubList() {
  const calls = { count: 0 };
  server.use(
    http.get('*/api/events', ({ request }) => {
      calls.count += 1;
      const page = Number(new URL(request.url).searchParams.get('page') ?? 1);
      const body: PaginatedEventsDto = {
        items: [first, second],
        page,
        pageSize: 2,
        totalCount: 6,
        totalPages: 3,
      };
      return HttpResponse.json(body);
    }),
  );
  return calls;
}

function stubDetails(byId: Record<string, EventDto>) {
  server.use(
    http.get('*/api/events/:eventId', ({ params }) => {
      const event = byId[String(params.eventId)];
      return event
        ? HttpResponse.json(event)
        : HttpResponse.json({ title: 'Not Found', status: 404 }, { status: 404 });
    }),
  );
}

describe('EventDetailsPage', () => {
  it('shows loading, then every field of the event from the API', async () => {
    stubList();
    stubDetails({ [first.eventId]: first });
    renderRoutes(eventsRoutes, [`/events/${first.eventId}`]);

    expect(screen.getByRole('heading', { level: 1, name: 'Event details' })).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Loading');

    expect(await screen.findByText(first.eventId)).toBeInTheDocument();
    expect(screen.getByText(first.machineId)).toBeInTheDocument();
    expect(screen.getByText(first.severity)).toBeInTheDocument();
    expect(screen.getByText(first.code)).toBeInTheDocument();
    expect(screen.getByText(first.message)).toBeInTheDocument();
    expect(screen.getByText(/^new$/i)).toBeInTheDocument();
    expect(screen.getByText(new Date(first.timestamp).toLocaleString())).toBeInTheDocument();
  });

  it('opens from a table row and shows the current record, not the row', async () => {
    stubList();
    stubDetails({ [first.eventId]: { ...first, status: 'RESOLVED' } });
    const { user, router } = renderRoutes(eventsRoutes, ['/events']);

    await user.click(await screen.findByText(first.code));

    expect(router.state.location.pathname).toBe(`/events/${first.eventId}`);
    expect(await screen.findByText(first.message)).toBeInTheDocument();
    expect(screen.getByText(/^resolved$/i)).toBeInTheDocument();
    expect(screen.queryByRole('group', { name: 'Change status' })).not.toBeInTheDocument();
  });

  it('explains a 404 in plain words', async () => {
    stubList();
    stubDetails({});
    renderRoutes(eventsRoutes, ['/events/gone']);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'This event no longer exists or could not be found.',
    );
    expect(screen.queryByRole('button', { name: 'Retry' })).not.toBeInTheDocument();
  });

  it('explains a network error and loads the event on Retry', async () => {
    stubList();
    let fail = true;
    server.use(
      http.get('*/api/events/:eventId', () =>
        fail ? HttpResponse.error() : HttpResponse.json(first),
      ),
    );
    const { user } = renderRoutes(eventsRoutes, [`/events/${first.eventId}`]);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "Couldn't load event details. Check your connection and try again.",
    );

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Retry' }));

    expect(await screen.findByText(first.message)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('never shows a slow earlier answer after another row was chosen', async () => {
    stubList();
    let releaseFirst = () => {};
    const firstAnswered = new Promise<void>((resolve) => {
      releaseFirst = resolve;
    });
    server.use(
      http.get('*/api/events/:eventId', async ({ params }) => {
        if (params.eventId === first.eventId) {
          await firstAnswered;
          return HttpResponse.json(first);
        }
        return HttpResponse.json(second);
      }),
    );
    const { router } = renderRoutes(eventsRoutes, [`/events/${first.eventId}`]);
    expect(screen.getByRole('status')).toHaveTextContent('Loading');

    await router.navigate(`/events/${second.eventId}`);
    expect(await screen.findByText(second.message)).toBeInTheDocument();

    releaseFirst();
    await new Promise((resolve) => setTimeout(resolve, 50));

    expect(screen.getByText(second.message)).toBeInTheDocument();
    expect(screen.queryByText(first.message)).not.toBeInTheDocument();
  });

  it('the back arrow returns to the same filters and page', async () => {
    stubList();
    stubDetails({ [first.eventId]: first });
    const { user, router } = renderRoutes(eventsRoutes, ['/events?severity=ERROR&page=2']);
    await screen.findByText('Page 2 of 3');

    await user.click(screen.getByText(first.code));
    expect(router.state.location.pathname).toBe(`/events/${first.eventId}`);
    expect(router.state.location.search).toBe('?severity=ERROR&page=2');
    await screen.findByText(first.message);

    await user.click(screen.getByRole('link', { name: 'Back to events' }));

    expect(router.state.location.pathname).toBe('/events');
    expect(router.state.location.search).toBe('?severity=ERROR&page=2');
    expect(screen.getByText('Page 2 of 3')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Errors' })).toHaveAttribute('aria-pressed', 'true');
  });

  it('the back arrow leads to the list when the page was opened directly', async () => {
    stubList();
    stubDetails({ [first.eventId]: first });
    renderRoutes(eventsRoutes, [`/events/${first.eventId}`]);

    expect(screen.getByRole('link', { name: 'Back to events' })).toHaveAttribute('href', '/events');
  });
});
