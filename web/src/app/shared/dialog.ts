import {
  AfterViewInit,
  ChangeDetectionStrategy,
  Component,
  ElementRef,
  input,
  output,
  viewChild,
} from '@angular/core';
import { Icon } from './icon';

@Component({
  selector: 'app-dialog',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <dialog
      #dialog
      aria-labelledby="dialog-title"
      [class.new-review]="wide()"
      (cancel)="onCancel($event)"
      (close)="dismiss.emit()"
    >
      <form (submit)="onSubmit($event)" [attr.aria-busy]="busy()">
        <div class="dlg-head">
          <h2 id="dialog-title">{{ title() }}</h2>
          <button type="button" class="ic" aria-label="Fechar" [disabled]="busy()" (click)="dialog.close()">
            <rh-icon name="x" [size]="20" />
          </button>
        </div>
        <div class="dlg-content">
          <ng-content />
          @if (error()) {
            <p class="dialog-error" role="alert">{{ error() }}</p>
          }
        </div>
        <div class="dlg-actions">
          <button type="button" class="btn secondary" [disabled]="busy()" (click)="dialog.close()">
            {{ rotuloCancelar() }}
          </button>
          <button type="submit" class="btn" [class]="tone()" [disabled]="busy() || disabled()">
            @if (busy()) {
              <rh-icon name="loader-circle" class="spin" [size]="17" /> Aguarde
            } @else {
              <rh-icon [name]="icon()" [size]="17" /> {{ confirmLabel() }}
            }
          </button>
        </div>
      </form>
    </dialog>
  `,
  styles: `
    .dlg-content .dialog-error {
      color: #a02439;
      background-color: #fff0f1;
      padding: 10px 12px;
      border-radius: 6px;
      margin-top: 14px;
    }
  `,
})
export class AppDialog implements AfterViewInit {
  private readonly dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  readonly title = input.required<string>();
  readonly icon = input.required<string>();
  readonly confirmLabel = input.required<string>();
  readonly rotuloCancelar = input('Cancelar');
  readonly busy = input.required<boolean>();
  readonly error = input.required<string>();
  readonly tone = input<'primary' | 'positive' | 'destructive'>('primary');
  readonly disabled = input(false);
  readonly wide = input(false);
  readonly confirm = output<void>();
  readonly dismiss = output<void>();

  ngAfterViewInit(): void {
    this.dialog().nativeElement.showModal();
  }

  protected onCancel(event: Event): void {
    if (this.busy()) event.preventDefault();
  }

  protected onSubmit(event: Event): void {
    event.preventDefault();
    if (!this.busy() && !this.disabled()) this.confirm.emit();
  }
}
