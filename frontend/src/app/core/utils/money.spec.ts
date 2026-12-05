import { roundMoney } from './money';

describe('roundMoney (half away from zero, 2 dp)', () => {
  it.each([
    [1.005, 1.01],
    [2.675, 2.68],
    [0.125, 0.13],
    [-2.345, -2.35],
    [2.344, 2.34],
    [10, 10],
    [123.4 * 0.85, 104.89],
    [0, 0],
  ])('roundMoney(%s) = %s', (input, expected) => {
    expect(roundMoney(input)).toBe(expected);
  });
});
