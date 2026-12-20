import { ChangeDetectionStrategy, Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import type { Project, ProjectRule } from '../core/models';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { RuleEditor } from './rule-editor';

const REQUIRED_PIPELINE_CHECKS = new Set(['BUILD-01', 'TEST-01']);

@Component({
  selector: 'app-rules-page',
  imports: [FormsModule, Icon, RuleEditor],
  templateUrl: './rules.html',
  styleUrl: './rules.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { class: 'ins-page' },
})
export class RulesPage {
  private readonly workspace = inject(Workspace);
  protected readonly projects = this.workspace.projects;
  protected readonly scope = this.workspace.projectId;
  protected readonly selectedId = linkedSignal<Project[], string>({
    source: this.projects,
    computation: (projects, previous) => {
      const selected = projects.find((project) => project.id === previous?.value);
      return this.scope() || selected?.id || projects[0]?.id || '';
    },
  });
  protected readonly project = computed(() => this.projects().find((item) => item.id === this.selectedId()));
  protected readonly source = signal<ProjectRule['source'] | ''>('');
  protected readonly editor = signal<{ project: Project; rule: ProjectRule } | null>(null);
  protected readonly requiredChecks = REQUIRED_PIPELINE_CHECKS;
  protected readonly rules = computed(() => {
    const all = this.project()?.rules ?? [];
    const selected = all.filter((rule) => !this.source() || rule.source === this.source());
    return selected.sort(
      (left, right) =>
        left.source.localeCompare(right.source) || Number(right.blocking) - Number(left.blocking),
    );
  });
}
