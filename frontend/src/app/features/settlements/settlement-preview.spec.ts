import { previewSettlement } from './settlement-preview';

describe('previewSettlement', () => {
  it('computes base, charges and total with 2 dp half-away-from-zero rounding', () => {
    expect(previewSettlement(123.45, 4.5, [100.005, 50])).toEqual({
      baseCost: 555.53, // 555.525 → 555.53
      chargesTotal: 150.01,
      totalCost: 705.54,
    });
  });

  it('leaves base and total unknown when no rate is given (freight rate applies server-side)', () => {
    expect(previewSettlement(100, null, [10, null])).toEqual({
      baseCost: null,
      chargesTotal: 10,
      totalCost: null,
    });
  });
});
