export interface AdditionalChargeDto {
  id: number;
  description: string;
  amount: number;
}

export interface SettlementDto {
  id: number;
  transportOrderId: number;
  orderNumber: string;
  customerName: string;
  distanceKm: number;
  ratePerKm: number;
  baseCost: number;
  additionalChargesTotal: number;
  totalCost: number;
  currency: string;
  createdAt: string;
  additionalCharges: AdditionalChargeDto[];
}

export interface CreateSettlementRequest {
  ratePerKm?: number;
  additionalCharges: { description: string; amount: number }[];
}
