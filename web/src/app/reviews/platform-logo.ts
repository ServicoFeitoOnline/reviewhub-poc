import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'app-platform-logo',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      width: 1em;
      height: 1em;
    }
    svg {
      width: 100%;
      height: 100%;
    }
  `,
  template: `
    <svg viewBox="0 0 32 32" role="img" [attr.aria-label]="platform()">
      <title>{{ platform() }}</title>
      @switch (platform().toLowerCase()) {
        @case ('gitlab') {
          <path
            fill="#e24329"
            d="M1 14.4 5.1 2.7c.25-.8 1.45-.8 1.75-.06L10.3 12h11.4l3.45-9.35c.25-.8 1.5-.8 1.75.05L31 14.4q1.8 4.85-2.25 8L16 31 3.25 22.4Q-.8 19.25 1 14.4Z"
          />
          <path
            fill="#fc6d26"
            d="M1.1 14c4.5.1 10.8 5.1 14.9 8.1L16 31 3 22.1Q-.7 19.3 1.1 14M30.9 14c-4.5.1-10.8 5.1-14.9 8.1V31l13-8.9q3.7-2.8 1.9-8.1"
          />
          <path fill="#fca326" d="m16 22 11-8.4-6 13.9-5 3.5-5-3.5-6-13.9Z" />
          <path fill="#e24329" d="M5.2 12h21.6L16 22Z" />
        }
        @case ('bitbucket') {
          <path
            fill="#2684ff"
            fill-rule="evenodd"
            d="M2.25 3.5H30a1 1 0 0 1 1 1.2l-4.2 23.1q-.2 1.1-1.4 1.1H6.8q-1.2 0-1.4-1.1L1.2 4.7a1 1 0 0 1 1.05-1.2Zm9.35 8 1.4 9h6l1.4-9Z"
          />
          <path fill="#1653c0" d="M20.4 11.5h9.34L26.8 28q-.2.9-1.4.9h-9L11.6 11.5l1.4 9h6Z" />
        }
        @default {
          <path
            fill="none"
            stroke="currentColor"
            stroke-width="2.5"
            stroke-linecap="round"
            stroke-linejoin="round"
            d="M10 8 2 16l8 8M22 8l8 8-8 8M18 5l-4 22"
          />
        }
      }
    </svg>
  `,
})
export class PlatformLogo {
  readonly platform = input.required<string>();
}
