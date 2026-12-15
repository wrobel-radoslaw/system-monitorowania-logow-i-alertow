import { handlers as aiHandlers } from '@/features/ai/mocks/handlers';
import { handlers as dashboardHandlers } from '@/features/dashboard/mocks/handlers';
import { handlers as reportsHandlers } from '@/features/reports/mocks/handlers';
import { healthHandlers } from '@/shared/mocks/health';

export const handlers = [
  ...healthHandlers,
  ...dashboardHandlers,
  ...reportsHandlers,
  ...aiHandlers,
];
