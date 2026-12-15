import { screen, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { renderWithProviders } from '@/shared/test/render';
import { server } from '@/shared/test/server';
import type { AlertDto } from '../types';
import { AlertsPage } from './AlertsPage';

function alert(overrides: Partial<AlertDto>): AlertDto {
  return {
    alertId: 'alert-1',
    eventId: 'evt-1',
    machineId: 'press-01',
    ruleName: 'ERROR_CRITICAL',
    severity: 'CRITICAL',
    triggeredAt: '2026-12-15T12:00:00.000Z',
    deliveryStatus: 'SENT',
    ...overrides,
  };
}

const sent = alert({});
const pending = alert({
  alertId: 'alert-2',
  eventId: 'evt-2',
  machineId: 'cnc-03',
  severity: 'ERROR',
  triggeredAt: '2026-12-15T11:30:00.000Z',
  deliveryStatus: 'PENDING',
});
const failed = alert({ alertId: 'alert-3', eventId: 'evt-3', deliveryStatus: 'FAILED' });

function stubAlerts(answer: () => Response) {
  const calls = { count: 0 };
  server.use(
    http.get('*/api/alerts', () => {
      calls.count += 1;
      return answer();
    }),
  );
  return calls;
}

const dataRows = () => screen.getAllByRole('row').slice(1);

describe('AlertsPage', () => {
  it('shows loading, then every field of each alert from the API', async () => {
    stubAlerts(() => HttpResponse.json([sent, pending]));
    renderWithProviders(<AlertsPage />);

    expect(screen.getByRole('heading', { level: 1, name: 'Alerts' })).toBeInTheDocument();
    expect(screen.getByRole('status')).toHaveTextContent('Loading');

    await screen.findByRole('table');
    expect(dataRows()).toHaveLength(2);

    const row = within(dataRows()[1]);
    expect(row.getByText(new Date(pending.triggeredAt).toLocaleString())).toBeInTheDocument();
    expect(row.getByText(pending.eventId)).toBeInTheDocument();
    expect(row.queryByRole('link')).not.toBeInTheDocument();
    expect(row.getByText(pending.machineId)).toBeInTheDocument();
    expect(row.getByText('ERROR')).toBeInTheDocument();
    expect(row.getByText('ERROR_CRITICAL')).toBeInTheDocument();
    expect(row.getByText('Pending')).toBeInTheDocument();
    expect(screen.getByText(/· 2 total/)).toBeInTheDocument();
  });

  it('labels each delivery status in words, and shows unknown values as they came', async () => {
    stubAlerts(() =>
      HttpResponse.json([
        sent,
        pending,
        failed,
        alert({ alertId: 'alert-4', eventId: 'evt-4', deliveryStatus: 'RETRYING' }),
      ]),
    );
    renderWithProviders(<AlertsPage />);
    await screen.findByRole('table');

    const delivery = dataRows().map((row) => row.lastElementChild?.textContent);
    expect(delivery).toEqual(['Sent', 'Pending', 'Failed', 'RETRYING']);
  });

  it('shows an empty state, not an error, when there are no alerts', async () => {
    stubAlerts(() => HttpResponse.json([]));
    renderWithProviders(<AlertsPage />);

    expect(await screen.findByText('No alerts yet.')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
  });

  it('explains a network error and loads the alerts on Retry', async () => {
    let fail = true;
    stubAlerts(() => (fail ? HttpResponse.error() : HttpResponse.json([sent])));
    const { user } = renderWithProviders(<AlertsPage />);

    expect(await screen.findByRole('alert')).toHaveTextContent(
      "Couldn't load alerts. Check your connection and try again.",
    );
    expect(screen.queryByText('No alerts yet.')).not.toBeInTheDocument();

    fail = false;
    await user.click(screen.getByRole('button', { name: 'Retry' }));

    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('explains when the database is down', async () => {
    stubAlerts(() =>
      HttpResponse.json({ title: 'Service Unavailable', status: 503 }, { status: 503 }),
    );
    renderWithProviders(<AlertsPage />);

    expect(await screen.findByRole('alert')).toHaveTextContent('The database is unavailable');
    expect(screen.getByRole('button', { name: 'Retry' })).toBeInTheDocument();
  });

  it('Refresh reloads the alerts and keeps the list on screen meanwhile', async () => {
    let current = [{ ...pending }];
    const calls = stubAlerts(() => HttpResponse.json(current));
    const { user } = renderWithProviders(<AlertsPage />);
    const table = await screen.findByRole('table');
    expect(within(table).getByText('Pending')).toBeInTheDocument();

    current = [{ ...pending, deliveryStatus: 'SENT' }];
    await user.click(screen.getByRole('button', { name: 'Refresh' }));

    expect(await within(table).findByText('Sent')).toBeInTheDocument();
    expect(screen.getByRole('table')).toBe(table);
    expect(calls.count).toBe(2);
  });
});
