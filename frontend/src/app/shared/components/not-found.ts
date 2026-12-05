import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink],
  template: `
    <section class="page">
      <h1 class="page__title">Page not found</h1>
      <p class="muted">The requested page does not exist.</p>
      <a class="btn btn--primary" routerLink="/dashboard">Go to dashboard</a>
    </section>
  `,
})
export class NotFound {}
