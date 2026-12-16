import { http, HttpResponse, type AnyHandler } from 'msw';

export const healthHandlers: AnyHandler[] = [
  http.get('*/api/health', () => HttpResponse.json({ status: 'healthy', database: 'connected' })),
];
