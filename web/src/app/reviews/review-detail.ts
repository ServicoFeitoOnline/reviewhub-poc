import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import type { Review, ReviewEvent, ReviewState } from '../core/models';
import { Workspace } from '../core/workspace';
import { Icon } from '../shared/icon';
import { PlatformLogo } from './platform-logo';
import { ReviewCommand, ReviewDecision } from './review-decision';
import { ReviewFinding } from './review-finding';
import {
  actions,
  awaitsManualReview,
  decisionLabel,
  findingState,
  initials,
  reviewStatus,
} from './review-labels';

const COMMIT_PREFIX_LENGTH = 8;
const findingPriority: ReviewState[] = ['blocked', 'pending', 'warning', 'approved'];
const eventIcons: Record<ReviewEvent['kind'], string> = {
  review: 'file-search',
  exception: 'shield-alert',
  approval: 'circle-check',
  warning: 'triangle-alert',
  email: 'mail',
  commit: 'git-commit-horizontal',
};

function nextStep(review: Review, userId: string): string {
  if (review.closed)
    return 'O PR foi encerrado no repositório. O histórico continua disponível para consulta.';
  if (review.state === 'approved') return 'Revisão concluída. Não há pendências neste commit.';
  const manual = review.checks.find(awaitsManualReview);
  if (manual) {
    return manual.actions.includes('manual')
      ? 'Confira o código no repositório e registre sua revisão. A CI continua obrigatória.'
      : 'Aguardando a revisão de um administrador do projeto que não seja o autor do PR.';
  }
  if (review.hasRequest) {
    const canApprove = review.checks.some((check) => check.actions.includes('accept'));
    return canApprove
      ? 'Há um pedido de exceção aguardando sua decisão.'
      : 'Aguardando a decisão do administrador sobre o pedido de exceção.';
  }
  if (review.state === 'pending') {
    return 'Aguardando a conclusão das verificações obrigatórias.';
  }

  const owner = review.authorId === userId;
  if (review.state === 'warning') {
    return owner
      ? 'Corrija ou ignore os avisos para concluir a revisão.'
      : 'Aguardando a análise dos avisos por ' + review.authorName + '.';
  }
  return owner
    ? 'Envie uma correção ou solicite uma exceção.'
    : 'Aguardando correção ou pedido de exceção de ' + review.authorName + '.';
}

@Component({
  selector: 'app-review-detail',
  imports: [DatePipe, Icon, PlatformLogo, ReviewDecision, ReviewFinding, RouterLink],
  templateUrl: './review-detail.html',
  styleUrl: './review-detail.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewDetail {
  private readonly workspace = inject(Workspace);
  private readonly route = inject(ActivatedRoute);
  private readonly params = toSignal(this.route.paramMap, { initialValue: this.route.snapshot.paramMap });
  private readonly query = toSignal(this.route.queryParamMap, {
    initialValue: this.route.snapshot.queryParamMap,
  });

  protected readonly actions = actions;
  protected readonly eventIcons = eventIcons;
  protected readonly initials = initials;
  protected readonly command = signal<ReviewCommand | null>(null);
  protected readonly showHistory = computed(() => this.query().get('aba') === 'historico');
  protected readonly decisionsOnly = computed(() => this.query().get('decisoes') === '1');
  protected readonly back = computed(() => {
    switch (this.query().get('origem')) {
      case 'excecoes':
        return { route: '/excecoes', label: 'Exceções' };
      case 'historico':
        return { route: '/historico', label: 'Histórico' };
      case 'indicadores':
        return { route: '/indicadores', label: 'Indicadores' };
      default:
        return { route: '/pull-requests', label: 'Pull requests' };
    }
  });

  protected readonly detail = computed(() => {
    const id = Number(this.params().get('id'));
    const review = this.workspace.allReviews().find((item) => item.id === id);
    if (!review) return null;

    const project = this.workspace.projects().find((item) => item.id === review.projectId);
    if (!project) return null;

    const history = [...review.history]
      .reverse()
      .map((event) => ({ ...event, decision: decisionLabel(event.action) }));
    const decisions = history.filter((event) => event.decision);

    return {
      review,
      project,
      status: reviewStatus(review),
      history: this.decisionsOnly() ? decisions : history,
      decisionCount: decisions.length,
      checks: [...review.checks].sort(
        (a, b) => findingPriority.indexOf(findingState(a)) - findingPriority.indexOf(findingState(b)),
      ),
      guidance: nextStep(review, this.workspace.user().id),
      shortSha: review.sha.slice(0, COMMIT_PREFIX_LENGTH),
      externalUrl: review.url && /^https?:\/\//i.test(review.url) ? review.url : null,
    };
  });

  protected async copyCommit(sha: string): Promise<void> {
    try {
      await navigator.clipboard.writeText(sha);
      this.workspace.notify('Identificador do commit copiado.');
    } catch {
      this.workspace.notify('O navegador não permitiu copiar o identificador do commit.');
    }
  }
}
