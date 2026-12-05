import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { EnvironmentProviders, Provider } from '@angular/core';
import { provideRouter, Routes } from '@angular/router';
import { errorInterceptor } from './core/errors/error.interceptor';

/** Common providers for component tests: router, HttpClient with the real interceptor, testing backend. */
export function testProviders(routes: Routes = []): (Provider | EnvironmentProviders)[] {
  return [
    provideRouter(routes),
    provideHttpClient(withInterceptors([errorInterceptor])),
    provideHttpClientTesting(),
  ];
}
