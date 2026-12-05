import { environment } from '../../../environments/environment';

/** Prefixes an API path with the configured base URL ('' = same origin / dev proxy). */
export function apiUrl(path: string): string {
  return `${environment.apiBaseUrl}${path}`;
}
