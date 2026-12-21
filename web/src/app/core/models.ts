export type Role = 'admin' | 'author' | 'manager';
export type ReviewState = 'approved' | 'blocked' | 'pending' | 'warning';
export type ReviewAction =
  | 'request'
  | 'accept'
  | 'reject'
  | 'ignore'
  | 'fix'
  | 'commit'
  | 'retry'
  | 'manual';
export type EventKind = 'review' | 'exception' | 'approval' | 'warning' | 'email' | 'commit';

export interface User {
  id: string;
  name: string;
  role: Role;
  isOwner: boolean;
  readThrough: string | null;
}

export interface Account {
  id: string;
  name: string;
  role: Role;
  active: boolean;
  allProjects: boolean;
  projectIds: string[];
  email: string | null;
  gitLab: string | null;
  bitbucket: string | null;
  stamp: string | null;
  local: boolean;
}

export interface AccountInput extends Omit<Account, 'id' | 'email' | 'local'> {
  email: string;
  password: string | null;
}

export interface ProjectRule {
  code: string;
  title: string;
  source: 'CI' | 'IA';
  blocking: boolean;
  enabled: boolean;
  description: string;
}

export interface ProjectInput {
  id: string;
  name: string;
  platform: string;
  repository: string;
  pipeline: string;
  tech: string;
  leadEmail: string;
  version: string | null;
}

export interface Connections {
  repository: boolean;
  ai: boolean;
  pipeline: boolean;
  email: boolean;
}

export interface ConnectionTest {
  name: string;
  ok: boolean;
  message: string;
}

export interface Project extends Omit<ProjectInput, 'leadEmail' | 'version'> {
  leadEmail: string | null;
  version: string;
  local: boolean;
  canAdmin: boolean;
  rules: ProjectRule[];
  connections: Connections | null;
}

export interface ReviewBranch {
  branch: string;
  title: string;
  authorId: string;
  authorName: string;
}

export interface Finding {
  id: string;
  source: 'CI' | 'IA';
  level: ReviewState;
  rule: string;
  title: string;
  detail: string;
  file: string | null;
  line: number | null;
  code: string | null;
  suggestion: string | null;
  resolution: 'requested' | 'accepted' | 'rejected' | 'ignored' | 'manual' | null;
  reason: string | null;
  decision: string | null;
  actions: ReviewAction[];
}

export interface ReviewEvent {
  at: string;
  actor: string;
  actorName: string;
  text: string;
  kind: EventKind;
  action: ReviewAction | null;
}

export interface Review {
  id: number;
  projectId: string;
  authorId: string;
  authorName: string;
  title: string;
  branch: string;
  target: string;
  sha: string;
  updated: string;
  checks: Finding[];
  history: ReviewEvent[];
  externalId: number | null;
  url: string | null;
  closed: boolean;
  state: ReviewState;
  ciState: ReviewState;
  aiState: ReviewState;
  hasRequest: boolean;
  actions: ReviewAction[];
  version: number;
}

export interface DeliveryJob {
  id: number;
  kind: 'sync' | 'analyze' | 'status' | 'email';
  state: 'waiting' | 'delivered' | 'failed' | 'local' | 'superseded';
  projectId: string;
  reviewId: number | null;
  externalId: number | null;
  createdUtc: string;
  attempts: number;
  error: string | null;
}

export interface WorkspaceData {
  user: User;
  projects: Project[];
  accounts: Account[];
  branches: ReviewBranch[];
  reviews: Review[];
  jobs: DeliveryJob[];
}
