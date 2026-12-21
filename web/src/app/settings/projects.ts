import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { DeliveryJob } from '../core/models';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { PlatformLogo } from '../reviews/platform-logo';
import { ProjectEditor } from './project-editor';

const jobNames: Record<DeliveryJob['kind'], string> = {
  status: 'Publicação de status',
  analyze: 'Revisão por IA',
  email: 'E-mail ao líder técnico',
  sync: 'Sincronização do PR',
};

const statusNames: Record<DeliveryJob['state'], string> = {
  delivered: 'Concluída',
  failed: 'Falhou',
  local: 'Registrada',
  superseded: 'Substituída',
  waiting: 'Na fila',
};

@Component({
  selector: 'rh-projects',
  imports: [DatePipe, RouterLink, Icon, PlatformLogo, ProjectEditor],
  templateUrl: './projects.html',
  styleUrl: './projects.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'ins-page' },
})
export class ProjectsPage {
  protected readonly store = inject(Workspace);
  protected readonly statusNames = statusNames;
  protected readonly jobNames = jobNames;
  protected readonly criando = signal(false);
  protected readonly projects = computed(() =>
    this.store.projects().filter((p) => !this.store.projectId() || p.id === this.store.projectId()),
  );
  protected readonly podeVerEntregas = computed(() => this.projects().some((projeto) => projeto.canAdmin));
  protected readonly jobs = computed(() => {
    const scope = this.store.projectId();
    const externalIds = new Map(this.store.allReviews().map((review) => [review.id, review.externalId]));
    return this.store
      .jobs()
      .filter((job) => !scope || job.projectId === scope)
      .map((job) => {
        const externalId = job.reviewId === null ? null : externalIds.get(job.reviewId);
        return { ...job, prNumber: job.externalId ?? externalId ?? job.reviewId };
      });
  });
  protected readonly projectNames = computed(() => new Map(this.projects().map((p) => [p.id, p.name])));
}
