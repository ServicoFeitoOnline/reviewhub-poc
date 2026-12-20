import type { Role } from '../core/models';
import { roleNames } from '../core/workspace';

interface RoleSummary {
  label: string;
  description: string;
  icon: string;
}

export const roles: Record<Role, RoleSummary> = {
  author: {
    label: roleNames.author,
    description: 'Acompanha os próprios PRs, resolve avisos e pode solicitar exceções.',
    icon: 'git-pull-request',
  },
  admin: {
    label: roleNames.admin,
    description: 'Configura regras e decide pedidos de exceção nos projetos que administra.',
    icon: 'shield-check',
  },
  manager: {
    label: roleNames.manager,
    description: 'Consulta os PRs, o histórico e os indicadores dos projetos aos quais tem acesso.',
    icon: 'chart-column',
  },
};
