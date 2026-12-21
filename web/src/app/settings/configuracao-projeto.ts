import { ChangeDetectionStrategy, Component, computed, effect, inject, linkedSignal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { PlatformLogo } from '../reviews/platform-logo';
import { ProjectEditor } from './project-editor';
import { ProjectConnections } from './project-connections';
import { ProjectTeam } from './project-team';

type Aba = 'dados' | 'integracao' | 'equipe';

@Component({
  selector: 'rh-configuracao-projeto',
  imports: [RouterLink, Icon, PlatformLogo, ProjectEditor, ProjectConnections, ProjectTeam],
  templateUrl: './configuracao-projeto.html',
  styleUrl: './configuracao-projeto.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ConfiguracaoProjeto {
  protected readonly workspace = inject(Workspace);
  private readonly parametros = toSignal(inject(ActivatedRoute).paramMap, { requireSync: true });
  protected readonly id = computed(() => this.parametros().get('id'));
  protected readonly projeto = computed(() =>
    this.workspace.projects().find((item) => item.id === this.id() && item.canAdmin),
  );
  protected readonly aba = linkedSignal<string | null, Aba>({ source: this.id, computation: () => 'dados' });
  protected readonly abas = [
    { id: 'dados', nome: 'Dados e repositório', icone: 'folder-code' },
    { id: 'integracao', nome: 'Integração', icone: 'workflow' },
    { id: 'equipe', nome: 'Equipe e acessos', icone: 'users-round' },
  ] as const;
  protected readonly regrasAtivas = computed(() => this.projeto()?.rules.filter((regra) => regra.enabled).length);
  protected readonly revisoes = computed(() =>
    this.workspace.allReviews().filter((item) => item.projectId === this.id() && !item.closed),
  );
  protected readonly membros = computed(() => {
    const id = this.id();
    if (!id) return [];
    return this.workspace.accounts().filter((conta) => conta.active && (conta.allProjects || conta.projectIds.includes(id)));
  });
  protected readonly situacao = computed(() => {
    const projeto = this.projeto();
    if (!projeto) return '';
    if (projeto.local) return 'Projeto local';
    if (!projeto.repository) return 'Aguardando vínculo';
    return 'Integração · Aguarda implementação';
  });

  constructor() {
    effect(() => {
      const projeto = this.projeto();
      if (projeto) this.workspace.projectId.set(projeto.id);
    });
  }
}
