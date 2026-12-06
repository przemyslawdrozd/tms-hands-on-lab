export type DelayAlertStatus = 'Open' | 'Resolved';

export interface DelayAlertDto {
  id: number;
  transportOrderId: number;
  shipmentId: number;
  sourceEventId: number;
  description: string;
  date: string;
  status: DelayAlertStatus;
}
