import { roundMoney } from '../../core/utils/money';

export interface SettlementPreview {
  baseCost: number | null;
  chargesTotal: number;
  totalCost: number | null;
}

/**
 * Client-side preview of the settlement (same formula as the backend):
 * baseCost = round(distanceKm × ratePerKm), each charge rounded to 2 dp, total = base + Σ charges.
 * When no rate is given the backend uses the freight rate of the vehicle type → base/total unknown here.
 * The backend response remains authoritative.
 */
export function previewSettlement(
  distanceKm: number,
  ratePerKm: number | null,
  chargeAmounts: (number | null)[],
): SettlementPreview {
  const chargesTotal = roundMoney(
    chargeAmounts.reduce<number>((sum, a) => sum + (a && a > 0 ? roundMoney(a) : 0), 0),
  );
  if (ratePerKm === null || !(ratePerKm > 0)) {
    return { baseCost: null, chargesTotal, totalCost: null };
  }
  const baseCost = roundMoney(distanceKm * ratePerKm);
  return { baseCost, chargesTotal, totalCost: roundMoney(baseCost + chargesTotal) };
}
