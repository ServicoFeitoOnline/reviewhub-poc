import { ChangeDetectionStrategy, Component, input } from '@angular/core';

@Component({
  selector: 'rh-icon',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'icon', 'aria-hidden': 'true' },
  template: `
    <svg
      [attr.width]="size()"
      [attr.height]="size()"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="1.9"
      stroke-linecap="round"
      stroke-linejoin="round"
    >
      <use [attr.href]="'assets/icons.svg#' + name()" />
    </svg>
  `,
  styles:
    ':host { display: inline-flex; flex: none; align-items: center; vertical-align: middle; } svg {display:block}',
})
export class Icon {
  readonly name = input.required<string>();
  readonly size = input(18);
}
