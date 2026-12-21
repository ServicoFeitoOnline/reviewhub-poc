import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Project, DeliveryJob } from '../core/models';
import { Workspace, errorMessage } from '../core/workspace';
import { Icon } from '../shared/icon';
import { PlatformLogo } from '../reviews/platform-logo';
import { ProjectEditor } from './project-editor';
import { ProjectConnections } from './project-connections';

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
  imports: [DatePipe, RouterLink, Icon, PlatformLogo, ProjectEditor, ProjectConnections],
  templateUrl: './projects.html',
  styleUrl: './projects.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'ins-page' },
})
export class ProjectsPage {
  protected readonly store = inject(Workspace);
  protected readonly statusNames = statusNames;
  protected readonly jobNames = jobNames;
  protected readonly edit = signal<Project | 'new' | null>(null);
  protected readonly projects = computed(() =>
    this.store.projects().filter((p) => !this.store.projectId() || p.id === this.store.projectId()),
  );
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
  protected readonly retrying = signal<number | null>(null);

  protected async retry(id: number): Promise<void> {
    this.retrying.set(id);
    try {
      await this.store.retry(id);
      this.store.notify('Tarefa reenviada para a fila.');
    } catch (error) {
      this.store.notify(errorMessage(error));
    } finally {
      this.retrying.set(null);
    }
  }
}
