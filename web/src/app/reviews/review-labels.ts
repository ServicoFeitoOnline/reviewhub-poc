import type { ReviewAction, ReviewState } from '../core/models';

export const states: Record<ReviewState, { label: string; plural: string; icon: string }> = {
  approved: { label: 'Aprovado', plural: 'Aprovados', icon: 'circle-check' },
  warning: { label: 'Com aviso', plural: 'Com avisos', icon: 'triangle-alert' },
  blocked: { label: 'Bloqueado', plural: 'Bloqueados', icon: 'circle-x' },
  pending: { label: 'Em análise', plural: 'Em análise', icon: 'clock-3' },
};

interface ActionLabel {
  title: string;
  description: string;
  confirm: string;
  icon: string;
  style: 'primary' | 'secondary' | 'positive' | 'danger-outline';
  comment?: { label: string; placeholder: string; required: boolean };
}

const opinion = {
  label: 'Parecer',
  placeholder: 'Registre os motivos da decisão.',
  required: false,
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
