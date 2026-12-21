import type { Finding, Review, ReviewAction, ReviewState } from '../core/models';

export const states: Record<ReviewState, { label: string; plural: string; icon: string }> = {
  approved: { label: 'Aprovado', plural: 'Aprovados', icon: 'circle-check' },
  warning: { label: 'Com aviso', plural: 'Com avisos', icon: 'triangle-alert' },
  blocked: { label: 'Bloqueado', plural: 'Bloqueados', icon: 'circle-x' },
  pending: { label: 'Em análise', plural: 'Pendentes', icon: 'clock-3' },
};

export function awaitsManualReview(finding: Finding): boolean {
  return finding.id === 'ai-manual' && finding.level === 'pending' && finding.resolution !== 'manual';
}

export function findingState(finding: Finding): ReviewState {
  const { resolution, level } = finding;
  return resolution === 'accepted' || resolution === 'ignored' || resolution === 'manual'
    ? 'approved'
    : level;
}

export function aiStatus(review: Review): { label: string; icon: string } {
  if (review.checks.some(awaitsManualReview)) {
    return { label: 'Aguardando revisão humana', icon: 'user-round' };
  }
  if (review.checks.some((finding) => finding.resolution === 'manual')) {
    return { label: 'Revisão humana concluída', icon: 'user-round-check' };
  }
  const state = states[review.aiState];
  return { label: 'IA · ' + state.label, icon: state.icon };
}

export function reviewStatus(review: Review): string {
  if (review.closed) return 'Encerrado';
  if (review.state === 'pending' && review.checks.some(awaitsManualReview)) return 'Revisão humana';
  return states[review.state].label;
}

export const decisions = {
  request: 'Exceção solicitada',
  accept: 'Exceção aprovada',
  reject: 'Exceção recusada',
  ignore: 'Aviso ignorado',
  manual: 'Revisão humana concluída',
} satisfies Partial<Record<ReviewAction, string>>;

export function decisionLabel(action: ReviewAction | null): string {
  if (!action || action === 'commit' || action === 'fix' || action === 'retry') return '';
  return decisions[action];
}

interface ActionLabel {
  title: string;
  description: string;
  confirm: string;
  icon: string;
  style: 'primary' | 'secondary' | 'positive' | 'danger-outline';
  comment?: { label: string; placeholder: string; required: boolean };
}

const opinion = {
  label: 'Justificativa',
  placeholder: 'Explique o motivo da sua decisão.',
  required: true,
};

export const actions: Record<ReviewAction, ActionLabel> = {
  request: {
    title: 'Solicitar exceção',
    description: 'O PR permanece bloqueado até a decisão de um administrador do projeto.',
    confirm: 'Enviar solicitação',
    icon: 'shield-alert',
    style: 'primary',
    comment: {
      label: 'Justificativa',
      placeholder: 'Explique por que esta regra não se aplica à alteração.',
      required: true,
    },
  },
  accept: {
    title: 'Aprovar exceção',
    description:
      'A aprovação vale apenas para este bloqueio e commit. Outras pendências continuam em aberto.',
    confirm: 'Aprovar exceção',
    icon: 'check',
    style: 'positive',
    comment: opinion,
  },
  reject: {
    title: 'Recusar exceção',
    description:
      'O PR continuará bloqueado. O autor poderá corrigir o código ou enviar uma nova justificativa.',
    confirm: 'Manter bloqueio',
    icon: 'x',
    style: 'danger-outline',
    comment: opinion,
  },
  manual: {
    title: 'Registrar revisão humana',
    description:
      'Confirme que revisou este commit. A decisão substitui apenas a análise da IA. A CI continua obrigatória.',
    confirm: 'Confirmar revisão',
    icon: 'user-round-check',
    style: 'primary',
    comment: {
      label: 'Justificativa',
      placeholder: 'O que você verificou para aprovar este código?',
      required: true,
    },
  },
  ignore: {
    title: 'Ignorar aviso',
    description:
      'O ReviewHub registrará a decisão no histórico e gerará uma notificação por e-mail para o líder técnico.',
    confirm: 'Ignorar e continuar',
    icon: 'mail',
    style: 'secondary',
    comment: {
      label: 'Motivo',
      placeholder: 'Por que o PR pode seguir com este aviso?',
      required: false,
    },
  },
  fix: {
    title: 'Revisar correção',
    description:
      'A CI e a IA vão revisar o commit com a correção. Avisos e exceções serão avaliados novamente.',
    confirm: 'Revisar correção',
    icon: 'git-commit-horizontal',
    style: 'secondary',
  },
  commit: {
    title: 'Analisar novo commit',
    description:
      'O ReviewHub vai revisar a versão mais recente da branch. As decisões anteriores valem apenas para o commit original.',
    confirm: 'Iniciar análise',
    icon: 'git-commit-horizontal',
    style: 'secondary',
  },
  retry: {
    title: 'Repetir análise',
    description: 'O ReviewHub vai tentar concluir a análise interrompida neste mesmo commit.',
    confirm: 'Repetir análise',
    icon: 'refresh-cw',
    style: 'primary',
  },
};

export function initials(name: string): string {
  const [first, second] = name.trim().split(/\s+/);
  return ((first?.at(0) ?? '') + (second?.at(0) ?? '')).toUpperCase();
}
