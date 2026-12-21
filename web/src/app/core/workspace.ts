import { HttpClient, HttpErrorResponse, HttpStatusCode } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
  AccountInput,
  ConnectionTest,
  Project,
  ProjectInput,
  ProjectRule,
  Review,
  ReviewAction,
  Role,
  User,
  WorkspaceData,
} from './models';

interface SessionInfo {
  authenticated: boolean;
  localAccounts: Pick<User, 'id' | 'name' | 'role'>[];
}

const TOAST_DURATION = 4200;
const DEFAULT_LOCAL_USER = 'lucas';
const SIGNED_OUT = 'reviewhub.signed-out';

export const roleNames: Record<Role, string> = {
  admin: 'Administrador',
  author: 'Solicitante',
  manager: 'Gestão',
};

export function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Não foi possível concluir a operação.';
}

@Injectable({ providedIn: 'root' })
export class Workspace {
  private readonly http = inject(HttpClient);
  private readonly snapshot = signal<WorkspaceData | null>(null);
  private refreshVersion = 0;
  private toastTimeout?: ReturnType<typeof setTimeout>;
  readonly loading = signal(true);
  readonly needsRefresh = signal(false);
  readonly loadError = signal('');
  readonly signedIn = computed(() => this.snapshot() !== null);
  readonly user = computed(() => this.snapshot()!.user);
  readonly localAccounts = signal<SessionInfo['localAccounts']>([]);
  readonly projectId = signal('');
  readonly projects = computed(() => this.snapshot()?.projects ?? []);
  readonly accounts = computed(() => this.snapshot()?.accounts ?? []);
  readonly allReviews = computed(() => this.snapshot()?.reviews ?? []);
  readonly reviews = computed(() =>
    this.allReviews().filter((pr) => !this.projectId() || pr.projectId === this.projectId()),
  );
  readonly activeReviews = computed(() => this.reviews().filter((review) => !review.closed));
  readonly closedReviews = computed(() => this.reviews().filter((review) => review.closed));
  readonly branches = computed(() => this.snapshot()?.branches ?? []);
  readonly jobs = computed(() => this.snapshot()?.jobs ?? []);
  readonly canCreate = computed(() => this.branches().length > 0 && this.projects().some((p) => p.local));
  readonly message = signal('');

  async start(): Promise<void> {
    this.loading.set(true);
    this.loadError.set('');
    try {
      const session = await this.request<SessionInfo>('GET', '/session');
      this.localAccounts.set(session.localAccounts);
      if (session.authenticated) {
        await this.refresh();
      } else if (
        !sessionStorage.getItem(SIGNED_OUT) &&
        session.localAccounts.some((person) => person.id === DEFAULT_LOCAL_USER)
      ) {
        await this.login({ localId: DEFAULT_LOCAL_USER });
      }
    } catch (error) {
      this.loadError.set(errorMessage(error));
    } finally {
      this.loading.set(false);
    }
  }

  async login(credentials: { localId: string } | { email: string; password: string }): Promise<void> {
    await this.request('POST', '/session', credentials);
    sessionStorage.removeItem(SIGNED_OUT);
    this.projectId.set('');
    this.snapshot.set(null);
    await this.refresh();
  }

  async logout(): Promise<void> {
    await this.request('DELETE', '/session');
    sessionStorage.setItem(SIGNED_OUT, 'true');
    this.refreshVersion++;
    this.snapshot.set(null);
    this.needsRefresh.set(false);
    this.projectId.set('');
  }

  async refresh(): Promise<void> {
    const version = ++this.refreshVersion;
    const current = await this.request<WorkspaceData>('GET', '/workspace');
    if (version !== this.refreshVersion) return;
    if (!current.projects.some((p) => p.id === this.projectId())) this.projectId.set('');
    if (current.user.isOwner && this.localAccounts().length) {
      this.localAccounts.set(
        current.accounts
          .filter((account) => account.local && account.active)
          .map(({ id, name, role }) => ({ id, name, role })),
      );
    }
    this.snapshot.set(current);
    this.needsRefresh.set(false);
  }

  create(input: { projectId: string; branch: string; title: string }): Promise<{ id: number }> {
    return this.save('POST', '/reviews', input);
  }

  act(review: Review, action: ReviewAction, findingId: string | null, reason: string): Promise<void> {
    return this.save('POST', `/reviews/${review.id}/actions`, {
      action,
      findingId,
      reason,
      sha: review.sha,
      version: review.version,
    });
  }

  saveAccount(id: string | null, input: AccountInput): Promise<void> {
    return id ? this.save('PUT', `/accounts/${id}`, input) : this.save('POST', '/accounts', input);
  }

  saveProject(input: ProjectInput): Promise<void> {
    return this.save('POST', '/projects', input);
  }

  testConnections(projectId: string): Promise<ConnectionTest[]> {
    return this.request('POST', `/projects/${projectId}/connections/test`);
  }

  saveRule(project: Project, rule: ProjectRule): Promise<void> {
    return this.save('PUT', `/projects/${project.id}/rules/${rule.code}`, {
      version: project.version,
      enabled: rule.enabled,
      description: rule.description,
    });
  }

  retry(id: number): Promise<void> {
    return this.save('POST', `/deliveries/${id}/retry`);
  }

  markRead(through: string): Promise<void> {
    return this.save('POST', '/notifications/read', { through });
  }

  notify(message: string): void {
    clearTimeout(this.toastTimeout);
    this.message.set(message);
    this.toastTimeout = setTimeout(() => this.message.set(''), TOAST_DURATION);
  }

  private async save<T = void>(method: 'POST' | 'PUT', path: string, body?: unknown): Promise<T> {
    const result = await this.request<T>(method, path, body);
    // O servidor já confirmou a gravação. Em caso de falha, repita apenas a leitura.
    try {
      await this.refresh();
    } catch {
      if (this.signedIn()) this.needsRefresh.set(true);
    }
    return result;
  }

  private async request<T>(method: string, path: string, body?: unknown): Promise<T> {
    try {
      return await firstValueFrom(
        this.http.request<T>(method, '/api' + path, {
          body,
          headers: { 'X-ReviewHub': 'web' },
        }),
      );
    } catch (error) {
      if (error instanceof HttpErrorResponse) {
        if (error.status === HttpStatusCode.Unauthorized) {
          if (path === '/session') throw new Error('Confira a conta e a senha.');
          this.snapshot.set(null);
          throw new Error('Sua sessão expirou. Entre novamente.');
        }
        if (error.status === HttpStatusCode.Conflict && method !== 'GET') await this.refresh();
        if (error.status === HttpStatusCode.TooManyRequests)
          throw new Error('Aguarde um minuto para tentar novamente.');
        if (error.error?.message) throw new Error(error.error.message);
      }
      throw new Error('Não foi possível acessar o ReviewHub. Verifique sua conexão e tente novamente.');
    }
  }
}
