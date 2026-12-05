/** RFC 9457 Problem Details as produced by the TMS API. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  traceId?: string;
  ruleId?: string;
  errors?: Record<string, string[]>;
}
