import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { renderRoutes } from '@/shared/test/render';
import { server } from '@/shared/test/server';
import { mockViewport } from '@/shared/test/viewport';
import { eventsRoutes } from '../routes';
import type { EventDto, PaginatedEventsDto } from '../types';

const severities = ['ERROR', 'INFO', 'WARN', 'CRITICAL'] as const;
const machines = ['press-01', 'lathe-02', 'cnc-03', 'conveyor-04'] as const;
const events: EventDto[] = Array.from({ length: 23 }, (_, index) => ({
  eventId: `evt-${index + 1}`,
  machineId: machines[index % machines.length],
  timestamp: new Date(Date.UTC(2026, 11, 15, 12, 0, 0) - index * 60_000).toISOString(),
  severity: severities[index % severities.length],
  code: `CODE_${index + 1}`,
  message: `Message ${index + 1}`,
  status: index % 3 === 0 ? 'NEW' : 'ACKNOWLEDGED',
}));

function stubEventList() {
  const searches: URLSearchParams[] = [];
  server.use(
    http.get('*/api/events', ({ request }) => {
      const params = new URL(request.url).searchParams;
      searches.push(params);
      const from = params.get('from');
      const to = params.get('to');
      if (from && to && Date.parse(from) >= Date.parse(to)) {
        return HttpResponse.json({ title: 'Bad Request', status: 400 }, { status: 400 });
      }
      const matching = events.filter(
        (event) =>
          ['machineId', 'severity', 'status'].every(
            (key) => !params.has(key) || event[key as keyof EventDto] === params.get(key),
          ) &&
          (!from || Date.parse(event.timestamp) >= Date.parse(from)),
      );
      const page = Number(params.get('page') ?? 1);
      const pageSize = Number(params.get('pageSize') ?? 50);
      const body: PaginatedEventsDto = {
        items: matching.slice((page - 1) * pageSize, page * pageSize),
        page,
        pageSize,
        totalCount: matching.length,
        totalPages: Math.ceil(matching.length / pageSize),
      };
      return HttpResponse.json(body);
    }),
  );
  return searches;
}

function renderEvents(route = '/events') {
  return renderRoutes(eventsRoutes, [route]);
}

const dataRows = () => screen.getAllByRole('row').slice(1);

describe('EventsPage', () => {
  it('shows loading, then the first page of events from the API, newest first', async () => {
    stubEventList();
    renderEvents();

    expect(screen.getByRole('heading', { level: 1, name: 'Events' })).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Loading');

    expect(await screen.findByText(/Showing 10 of 23 entries/)).toHaveTextContent(
      'auto-refresh every 7 s',
    );
    expect(dataRows()).toHaveLength(10);

    const firstRow = within(dataRows()[0]);
    expect(firstRow.getByText('Error')).toBeInTheDocument();
    expect(firstRow.getByText('press-01')).toBeInTheDocument();
    expect(firstRow.getByRole('link', { name: 'Message 1' })).toHaveAttribute(
      'href',
      '/events/evt-1',
    );
  });

  it('shows one card per event instead of a table on phones', async () => {
    stubEventList();
    mockViewport('mobile');
    renderEvents();

    expect(await screen.findByText(/Showing 10 of 23 entries/)).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();

    const first = screen.getAllByRole('link')[0];
    expect(first).toHaveAttribute('href', '/events/evt-1');
    expect(within(first).getByText('Message 1')).toBeInTheDocument();
    expect(within(first).getByText('Error')).toBeInTheDocument();
  });

  it('sends the chosen level to the API and shows only matching events', async () => {
    const searches = stubEventList();
    const { user } = renderEvents();
    await screen.findByText(/of 23 entries/);

    await user.click(screen.getByRole('button', { name: 'Error' }));

    const expected = events.filter((event) => event.severity === 'ERROR').length;
    await screen.findByText(new RegExp(`of ${expected} entries`));
    expect(searches.at(-1)?.get('severity')).toBe('ERROR');
    expect(screen.getByRole('button', { name: 'Error' })).toHaveAttribute('aria-pressed', 'true');
    for (const row of dataRows()) {
      expect(within(row).getByText('Error')).toBeInTheDocument();
    }
  });

  it('keeps the extra filters closed until asked for', async () => {
    stubEventList();
    const { user } = renderEvents();
    await screen.findByText(/of 23 entries/);
    expect(screen.queryByLabelText('Machine')).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'More filters' }));

    expect(screen.getByLabelText('Machine')).toBeInTheDocument();
    expect(screen.getByLabelText('Status')).toBeInTheDocument();
  });

  it('combines filters from the URL when the page loads', async () => {
    const searches = stubEventList();
    renderEvents('/events?machineId=cnc-03&status=NEW');

    const expected = events.filter(
      (event) => event.machineId === 'cnc-03' && event.status === 'NEW',
    ).length;
    await screen.findByText(new RegExp(`of ${expected} entries`));

    expect(screen.getByLabelText('Machine')).toHaveValue('cnc-03');
    expect(screen.getByLabelText('Status')).toHaveValue('NEW');
    expect(searches.at(-1)?.get('machineId')).toBe('cnc-03');
    expect(searches.at(-1)?.get('status')).toBe('NEW');
  });

  it('sends date filters to the API as UTC', async () => {
    const searches = stubEventList();
    renderEvents('/events?from=2026-01-01T02:00&to=2026-01-02T03:30');

    await waitFor(() => expect(searches.length).toBeGreaterThan(0));

    expect(searches.at(-1)?.get('from')).toBe(new Date('2026-01-01T02:00').toISOString());
    expect(searches.at(-1)?.get('to')).toBe(new Date('2026-01-02T03:30').toISOString());
  });

  it('ignores invalid filter values in the URL', async () => {
    const searches = stubEventList();
    renderEvents('/events?severity=NOPE&from=nonsense&page=-3');

    await screen.findByText(/of 23 entries/);

    expect(searches.at(-1)?.has('severity')).toBe(false);
    expect(searches.at(-1)?.has('from')).toBe(false);
    expect(searches.at(-1)?.get('page')).toBe('1');
  });

  it('moves between pages', async () => {
    stubEventList();
    const { user } = renderEvents();
    await screen.findByText('Page 1 of 3');
    expect(screen.getByRole('button', { name: 'Previous' })).toBeDisabled();

    await user.click(screen.getByRole('button', { name: 'Next' }));

    await screen.findByText('Page 2 of 3');
    await waitFor(() => {
      expect(within(dataRows()[0]).getByRole('link')).toHaveAttribute(
        'href',
        '/events/evt-11?page=2',
      );
    });
  });

  it('returns to the first page when a filter changes', async () => {
    const searches = stubEventList();
    const { user } = renderEvents('/events?page=3');
    await screen.findByText('Page 3 of 3');

    await user.click(screen.getByRole('button', { name: 'Info' }));

    await screen.findByText(/Page 1 of/);
    expect(searches.at(-1)?.get('page')).toBe('1');
  });

  it('returns to the first page when the machine changes', async () => {
    const searches = stubEventList();
    const { user } = renderEvents('/events?page=3');
    await screen.findByText('Page 3 of 3');

    await user.click(screen.getByRole('button', { name: 'More filters' }));
    await user.selectOptions(screen.getByLabelText('Machine'), 'cnc-03');

    await waitFor(() => expect(searches.at(-1)?.get('machineId')).toBe('cnc-03'));
    expect(searches.at(-1)?.get('page')).toBe('1');
  });

  it('clears all filters and fetches unfiltered results', async () => {
    const searches = stubEventList();
    const { user } = renderEvents(
      '/events?machineId=cnc-03&severity=WARN&status=NEW&from=2026-01-01T00:00&to=2027-01-01T00:00&page=2',
    );
    await screen.findByLabelText('Status');

    await user.click(screen.getByRole('button', { name: 'Clear filters' }));

    expect(screen.getByLabelText('Status')).toHaveValue('');
    expect(screen.getByRole('button', { name: 'All' })).toHaveAttribute('aria-pressed', 'true');
    await screen.findByText(/of 23 entries/);
    const last = searches.at(-1)!;
    for (const name of ['machineId', 'severity', 'status', 'from', 'to']) {
      expect(last.has(name)).toBe(false);
    }
    expect(last.get('page')).toBe('1');
  });

  it('shows the empty state when nothing matches', async () => {
    stubEventList();
    renderEvents('/events?from=2030-01-01T00:00');

    expect(await screen.findByText('No events match these filters')).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('falls back to the last page when the requested page is past it', async () => {
    stubEventList();
    const { router } = renderEvents('/events?severity=INFO&page=99');

    await screen.findByText('Page 1 of 1');
    expect(router.state.location.search).toBe('?severity=INFO&page=1');
    expect(await screen.findAllByRole('row')).toHaveLength(7);
  });

  it('explains a rejected date range', async () => {
    stubEventList();
    renderEvents('/events?from=2026-02-01T00:00&to=2026-01-01T00:00');

    expect(await screen.findByRole('alert')).toHaveTextContent('Check the date range');
    expect(screen.getByLabelText('From')).toBeInTheDocument();
  });

  it('shows the error state when the API is down', async () => {
    server.use(http.get('*/api/events', () => HttpResponse.error()));

    renderEvents();

    expect(await screen.findByRole('alert')).toHaveTextContent('Check that the API is running');
  });

  it('redirects old /logs links to /events', async () => {
    stubEventList();
    const { router } = renderRoutes(eventsRoutes, ['/logs?severity=ERROR']);

    expect(await screen.findByRole('heading', { level: 1, name: 'Events' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/events');
    expect(router.state.location.search).toBe('?severity=ERROR');
  });
});
