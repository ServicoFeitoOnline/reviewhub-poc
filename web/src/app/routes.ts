import { Routes } from '@angular/router';
import { HistoryPage } from './analytics/history';
import { MetricsPage } from './analytics/metrics';
import { ReviewDetail } from './reviews/review-detail';
import { ReviewList } from './reviews/review-list';
import { AccessPage } from './settings/accesses';
import { ProjectsPage } from './settings/projects';
import { ConfiguracaoProjeto } from './settings/configuracao-projeto';
import { RulesPage } from './settings/rules';

export const routes: Routes = [
  { path: 'pull-requests', component: ReviewList, title: 'Pull requests · ReviewHub' },
  { path: 'pull-requests/:id', component: ReviewDetail, title: 'Revisão · ReviewHub' },
  { path: 'excecoes', component: ReviewList, data: { exceptions: true }, title: 'Exceções · ReviewHub' },
  { path: 'historico', component: HistoryPage, title: 'Histórico · ReviewHub' },
  { path: 'indicadores', component: MetricsPage, title: 'Indicadores · ReviewHub' },
  { path: 'regras', component: RulesPage, title: 'Regras de revisão · ReviewHub' },
  { path: 'acessos', component: AccessPage, title: 'Perfis de acesso · ReviewHub' },
  { path: 'projetos', component: ProjectsPage, title: 'Projetos e integrações · ReviewHub' },
  { path: 'projetos/:id/configuracao', component: ConfiguracaoProjeto, title: 'Configuração do projeto · ReviewHub' },
  { path: '**', redirectTo: 'pull-requests' },
];
