import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  OnDestroy,
  OnInit,
  signal,
} from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { Workspace, errorMessage, roleNames } from '../core/workspace';
import { Icon } from '../shared/icon';
import { initials } from '../reviews/review-labels';
import { AlterarSenha } from './alterar-senha';

type Menu = 'scope' | 'account' | 'people' | 'alerts' | '';
const MOBILE_QUERY = '(max-width: 1000px)';
const REFRESH_INTERVAL = 45_000;
const RECENT_ALERTS = 15;
const projectIcons: Record<string, string> = {
  api: 'braces',
  portal: 'app-window',
  pedidos: 'package',
  mobile: 'smartphone',
};

@Component({
  selector: 'rh-navigation',
  imports: [DatePipe, Icon, RouterLink, RouterLinkActive, AlterarSenha],
  templateUrl: './navigation.html',
  styleUrl: './navigation.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:keydown.escape)': 'close()',
    '(document:click)': 'outside($event)',
  },
})
export class Navigation implements OnInit, OnDestroy {
  private readonly router = inject(Router);
  protected readonly store = inject(Workspace);
  protected readonly initials = initials;
  protected readonly roleNames = roleNames;
  protected readonly user = this.store.user;
  protected readonly nomePerfil = computed(() => {
    const perfil = this.store.perfilEmExibicao();
    return perfil ? roleNames[perfil] : 'Perfil por projeto';
  });
  protected readonly menu = signal<Menu>('');
  protected readonly exibirSenha = signal(false);
  protected readonly usaSenha = computed(() =>
    !this.store.localAccounts().some((conta) => conta.id === this.user().id),
  );
  protected readonly refreshing = signal(false);
  protected readonly markingRead = signal(false);
  protected readonly current = computed(() =>
    this.store.projects().find((p) => p.id === this.store.projectId()),
  );
  protected readonly requests = computed(
    () => this.store.activeReviews().filter((review) => review.hasRequest).length,
  );
  protected readonly mainLinks = [
    { path: 'pull-requests', icon: 'git-pull-request', title: 'Pull requests' },
    { path: 'excecoes', icon: 'shield-alert', title: 'Exceções' },
    { path: 'historico', icon: 'history', title: 'Histórico' },
    { path: 'indicadores', icon: 'chart-no-axes-combined', title: 'Indicadores' },
  ];
  protected readonly settings = [
    { path: 'regras', icon: 'book-open-check', title: 'Regras de revisão' },
    { path: 'acessos', icon: 'users-round', title: 'Perfis de acesso' },
    { path: 'projetos', icon: 'settings-2', title: 'Projetos e integrações' },
  ];
  protected readonly alerts = computed(() => {
    const user = this.user();
    const readThrough = user.readThrough ? Date.parse(user.readThrough) : 0;
    const names = new Map(this.store.projects().map((project) => [project.id, project.name]));

    // A leitura vale para a conta inteira, inclusive fora do projeto em exibição.
    return this.store
      .allReviews()
      .flatMap((review) =>
        review.history
          .filter(
            (event) =>
              event.actor !== user.id &&
              (event.kind === 'exception' ||
                event.kind === 'email' ||
                event.action === 'manual' ||
                (user.id === review.authorId && event.kind === 'approval')),
          )
          .map((event) => ({
            ...event,
            review,
            project: names.get(review.projectId) ?? review.projectId,
            unread: Date.parse(event.at) > readThrough,
          })),
      )
      .sort((a, b) => Date.parse(b.at) - Date.parse(a.at))
      .filter((event, index) => event.unread || index < RECENT_ALERTS);
  });
  protected readonly unread = computed(() => this.alerts().some((event) => event.unread));
  private refreshTimer?: ReturnType<typeof setInterval>;

  ngOnInit(): void {
    this.refreshTimer = setInterval(() => {
      if (!document.hidden && !document.querySelector('dialog[open]') && !this.menu()) void this.refresh();
    }, REFRESH_INTERVAL);
  }

  ngOnDestroy(): void {
    clearInterval(this.refreshTimer);
    document.body.classList.remove('menu-open', 'hide-menu');
  }

  protected projectIcon(id: string): string {
    return projectIcons[id] ?? 'folder-code';
  }

  protected toggleSidebar(): void {
    document.body.classList.toggle(matchMedia(MOBILE_QUERY).matches ? 'menu-open' : 'hide-menu');
  }

  protected outside(event: MouseEvent): void {
    if (event.target instanceof Element && !event.target.closest('header')) this.menu.set('');
  }

  protected close(): void {
    this.menu.set('');
    document.body.classList.remove('menu-open');
  }

  protected toggle(menu: Menu): void {
    this.menu.update((current) => (current === menu ? '' : menu));
  }

  protected async selectProject(id: string): Promise<void> {
    this.close();
    this.store.projectId.set(id);
    if (this.router.url.startsWith('/projetos/')) {
      const projeto = this.store.projects().find((item) => item.id === id);
      if (projeto?.canAdmin) {
        await this.router.navigate(['/projetos', id, 'configuracao']);
      } else {
        await this.router.navigateByUrl('/projetos');
      }
      return;
    }
    if (this.router.url.startsWith('/pull-requests/')) await this.router.navigateByUrl('/pull-requests');
  }

  protected async switchAccount(id: string): Promise<void> {
    this.close();
    if (this.user().id === id) return;
    try {
      await this.store.login({ localId: id });
      const canSeeReview = this.store
        .allReviews()
        .some((pr) => this.router.url.split('?')[0] === '/pull-requests/' + pr.id);
      if (!canSeeReview) await this.router.navigateByUrl('/pull-requests');
    } catch (error) {
      this.store.notify(errorMessage(error));
    }
  }

  protected openAlert(projectId: string): void {
    if (this.store.projectId()) this.store.projectId.set(projectId);
    this.close();
  }

  protected async markRead(): Promise<void> {
    const through = this.alerts()[0]?.at;
    if (!through || this.markingRead()) return;

    this.markingRead.set(true);
    try {
      await this.store.markRead(through);
    } catch (error) {
      this.store.notify(errorMessage(error));
    } finally {
      this.markingRead.set(false);
    }
  }

  protected async logout(): Promise<void> {
    this.close();
    try {
      await this.store.logout();
      await this.router.navigateByUrl('/pull-requests');
    } catch (error) {
      this.store.notify(errorMessage(error));
    }
  }

  protected async refresh(): Promise<void> {
    if (this.refreshing()) return;
    this.refreshing.set(true);
    try {
      await this.store.refresh();
    } catch (error) {
      this.store.notify(errorMessage(error));
    } finally {
      this.refreshing.set(false);
    }
  }
}
