import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { renderRoutes } from '@/shared/test/render';
import { server } from '@/shared/test/server';
import { eventsRoutes } from '../routes';
import type { EventDto, EventStatus, PaginatedEventsDto } from '../types';

const base: EventDto = {
  eventId: 'evt-1',
  machineId: 'press-01',
  timestamp: '2026-12-15T12:00:00.000Z',
  severity: 'ERROR',
  code: 'TEMP_HIGH',
  message: 'Temperature above limit',
  status: 'NEW',
};

type PatchBody = { expectedStatus: EventStatus; status: EventStatus };

function stubBackend(
  status: EventStatus,
  answerPatch: (body: PatchBody, current: EventDto) => Response | Promise<Response>,
) {
  const state = { event: { ...base, status }, patches: [] as PatchBody[], detailGets: 0 };
  server.use(
    http.get('*/api/events', () => {
      const body: PaginatedEventsDto = {
        items: [state.event],
        page: 1,
        pageSize: 10,
        totalCount: 1,
        totalPages: 1,
      };
      return HttpResponse.json(body);
    }),
    http.get('*/api/events/:eventId', () => {
      state.detailGets += 1;
      return HttpResponse.json(state.event);
    }),
    http.patch('*/api/events/:eventId/status', async ({ request }) => {
      const body = (await request.json()) as PatchBody;
      state.patches.push(body);
      return answerPatch(body, state.event);
    }),
  );
  return state;
}

function problem(status: number) {
  return HttpResponse.json({ title: 'Problem', status }, { status });
}

const statusGroup = () => screen.queryByRole('group', { name: 'Change status' });
const actionLabels = () =>
  within(screen.getByRole('group', { name: 'Change status' }))
    .getAllByRole('button')
    .map((button) => button.textContent);

type AnswerPatch = (body: PatchBody, current: EventDto) => Response | Promise<Response>;

async function openDetails(
  eventStatus: EventStatus,
  answerPatch: AnswerPatch = () => problem(500),
) {
  const backend = stubBackend(eventStatus, answerPatch);
  const rendered = renderRoutes(eventsRoutes, [`/events/${base.eventId}`]);
  await screen.findByText(base.message);
  return { backend, ...rendered };
}

describe('StatusActions', () => {
  it('offers Acknowledge and Resolve for a NEW event', async () => {
    await openDetails('NEW');
    expect(actionLabels()).toEqual(['Acknowledge', 'Resolve']);
  });

  it('offers only Resolve for an ACKNOWLEDGED event', async () => {
    await openDetails('ACKNOWLEDGED');
    expect(actionLabels()).toEqual(['Resolve']);
  });

  it('offers no actions for a RESOLVED event', async () => {
    await openDetails('RESOLVED');
    expect(statusGroup()).not.toBeInTheDocument();
    expect(screen.getByText(/No further status changes/)).toBeInTheDocument();
  });

  it('sends the shown status and the target, disables buttons, then shows the API answer', async () => {
    let answer = () => {};
    const answered = new Promise<void>((resolve) => {
      answer = resolve;
    });
    const { backend, user } = await openDetails('NEW', async (_body, current) => {
      await answered;
      backend.event = { ...current, status: 'RESOLVED' };
      return HttpResponse.json(backend.event);
    });

    await user.click(screen.getByRole('button', { name: 'Acknowledge' }));

    expect(screen.getByRole('button', { name: 'Acknowledge' })).toBeDisabled();
    expect(screen.getByRole('button', { name: 'Resolve' })).toBeDisabled();
    expect(backend.patches).toEqual([{ expectedStatus: 'NEW', status: 'ACKNOWLEDGED' }]);

    answer();

    expect(await screen.findByText(/No further status changes/)).toBeInTheDocument();
    expect(screen.getByText(/^resolved$/i)).toBeInTheDocument();
    expect(screen.queryByText(/^acknowledged$/i)).not.toBeInTheDocument();
  });

  it('updates the event row in the table with the status from the API', async () => {
    const backend = stubBackend('NEW', (body, current) => {
      backend.event = { ...current, status: body.status };
      return HttpResponse.json(backend.event);
    });
    const { user } = renderRoutes(eventsRoutes, ['/events']);
    const row = () => screen.getAllByRole('row')[1];
    expect(await within(await screen.findByRole('table')).findByText(/^new$/i)).toBeInTheDocument();

    await user.click(within(row()).getByText(base.code));
    await user.click(await screen.findByRole('button', { name: 'Acknowledge' }));
    await screen.findByRole('button', { name: 'Resolve' });
    await user.click(screen.getByRole('link', { name: 'Back to events' }));

    expect(within(row()).getByText(/^acknowledged$/i)).toBeInTheDocument();
  });

  it.each([
    [400, 'This status change is not allowed.'],
    [404, 'This event no longer exists.'],
  ])('on %i keeps the status and explains why', async (code, message) => {
    const { backend, user } = await openDetails('NEW', () => problem(code));
    const detailGetsBefore = backend.detailGets;

    await user.click(screen.getByRole('button', { name: 'Acknowledge' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(message);
    expect(screen.getByText(/^new$/i)).toBeInTheDocument();
    expect(actionLabels()).toEqual(['Acknowledge', 'Resolve']);
    expect(screen.getByRole('button', { name: 'Acknowledge' })).toBeEnabled();
    expect(backend.detailGets).toBe(detailGetsBefore);
  });

  it('on 409 explains the conflict and shows the current status from the API', async () => {
    const { backend, user } = await openDetails('NEW', (_body, current) => {
      backend.event = { ...current, status: 'ACKNOWLEDGED' };
      return problem(409);
    });
    const detailGetsBefore = backend.detailGets;

    await user.click(screen.getByRole('button', { name: 'Acknowledge' }));

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "The event's status was changed in the meantime.",
    );
    expect(backend.detailGets).toBe(detailGetsBefore + 1);
    expect(screen.getByText(/^acknowledged$/i)).toBeInTheDocument();
    expect(actionLabels()).toEqual(['Resolve']);
    expect(screen.getByRole('button', { name: 'Resolve' })).toBeEnabled();
  });
});
