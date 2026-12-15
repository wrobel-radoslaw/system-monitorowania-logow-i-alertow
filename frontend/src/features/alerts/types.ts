export const DELIVERY_STATUSES = ['PENDING', 'SENT', 'FAILED'] as const;
export type DeliveryStatus = (typeof DELIVERY_STATUSES)[number];

export type AlertDto = {
  alertId: string;
  eventId: string;
  machineId: string;
  ruleName: string;
  severity: string;
  triggeredAt: string;
  deliveryStatus: DeliveryStatus | (string & {});
};
