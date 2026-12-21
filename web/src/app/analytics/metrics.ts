import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Workspace } from '../core/workspace';
import { reviewStatus, states } from '../reviews/review-labels';
import { Icon } from '../shared/icon';
import { AnalyticsFilters, metricsDefaults, periods, periodStart } from './analytics-filters';
import { columns, metricsReport } from './metrics-report';

@Component({
  selector: 'app-metrics',
  imports: [FormsModule, Icon, RouterLink],
  templateUrl: './metrics.html',
  styleUrl: './metrics.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MetricsPage {
  private readonly workspace = inject(Workspace);
  private readonly saved = inject(AnalyticsFilters).metrics;
  protected readonly filters = this.saved.current;
  protected readonly periods = periods;
  protected readonly columns = columns;
  protected readonly states = states;
  protected readonly reviewStatus = reviewStatus;

  private readonly projects = computed(() =>
    this.workspace
      .projects()
      .filter((project) => !this.workspace.projectId() || project.id === this.workspace.projectId()),
  );
  protected readonly platforms = computed(() => [
    ...new Set(this.projects().map((project) => project.platform)),
  ]);
  private readonly platform = computed(() => this.filters().platform);
  private readonly pipeline = computed(() => this.filters().pipeline);
  private readonly days = computed(() => this.filters().days);
  private readonly repositories = computed(() =>
    this.projects().filter((project) => !this.platform() || project.platform === this.platform()),
  );
  protected readonly pipelines = computed(() => [
    ...new Set(this.repositories().map((project) => project.pipeline)),
  ]);
  protected readonly filtered = computed(() => Boolean(this.platform() || this.pipeline() || this.days()));

  protected readonly report = computed(() => {
    const projects = this.repositories().filter(
      (project) => !this.pipeline() || project.pipeline === this.pipeline(),
    );
    return metricsReport(projects, this.workspace.activeReviews(), periodStart(this.days()));
  });

  protected filter(change: Partial<typeof metricsDefaults>): void {
    this.saved.set({ ...this.filters(), ...change, expandedProject: '' });
  }

  protected clear(): void {
    this.saved.set(metricsDefaults);
  }

  protected toggleProject(projectId: string): void {
    this.saved.set({
      ...this.filters(),
      expandedProject: this.filters().expandedProject === projectId ? '' : projectId,
    });
  }
}
