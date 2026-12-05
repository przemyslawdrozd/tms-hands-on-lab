/**
 * Rounds to 2 decimal places using "round half away from zero"
 * (same as .NET Math.Round(x, 2, MidpointRounding.AwayFromZero)).
 * The value is first normalised to 15 significant digits to neutralise binary floating point noise
 * (e.g. 1.005 is stored as 1.00499999…).
 */
export function roundMoney(value: number): number {
  if (!Number.isFinite(value) || value === 0) {
    return 0;
  }
  const normalized = Number(Math.abs(value).toPrecision(15));
  const [mantissa, exponent] = normalized.toExponential().split('e');
  const cents = Math.round(Number(`${mantissa}e${Number(exponent) + 2}`));
  const result = cents / 100;
  return value < 0 && result !== 0 ? -result : result;
}
