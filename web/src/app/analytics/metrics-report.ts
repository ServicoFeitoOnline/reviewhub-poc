import type { Project, Review, ReviewState } from '../core/models';
import { states } from '../reviews/review-labels';

const PERCENT = 100;
const MILLISECONDS_PER_SECOND = 1_000;
const SECONDS_PER_MINUTE = 60;
const MINUTES_PER_HOUR = 60;

export const columns = [
  { state: 'approved', heading: 'Aprov.', color: '#14a574' },
  { state: 'warning', heading: 'Avisos', color: '#ea991b' },
  { state: 'blocked', heading: 'Bloq.', color: '#ee5164' },
  { state: 'pending', heading: 'Análise', color: '#85718e' },
] as const;

function duration(milliseconds: number): string {
  const seconds = Math.round(milliseconds / MILLISECONDS_PER_SECOND);
  if (!seconds) return '< 1 s';
  if (seconds < SECONDS_PER_MINUTE) return seconds + ' s';
  const minutes = Math.floor(seconds / SECONDS_PER_MINUTE);
  if (minutes < MINUTES_PER_HOUR) return minutes + ' min ' + (seconds % SECONDS_PER_MINUTE) + ' s';
  const hours = Math.floor(minutes / MINUTES_PER_HOUR);
  return hours + ' h ' + (minutes % MINUTES_PER_HOUR) + ' min';
}

function approvalTime(reviews: Review[]): string {
  const durations: number[] = [];
  for (const review of reviews) {
    if (review.state !== 'approved') continue;
    const opened = review.history.at(0);
    const approval = review.history.filter((event) => event.kind === 'approval').at(-1);
    if (!opened || !approval) continue;
    const elapsed = Date.parse(approval.at) - Date.parse(opened.at);
    if (elapsed >= 0) durations.push(elapsed);
  }
  if (!durations.length) return '—';
  return duration(durations.reduce((sum, elapsed) => sum + elapsed, 0) / durations.length);
}

function totals(reviews: Review[]) {
  const counts: Record<ReviewState, number> = { approved: 0, warning: 0, blocked: 0, pending: 0 };
  for (const review of reviews) counts[review.state]++;
  return columns.map((column) => ({
    ...column,
    title: states[column.state].plural,
    count: counts[column.state],
    percent: reviews.length ? (PERCENT * counts[column.state]) / reviews.length : 0,
  }));
}

function ring(slices: ReturnType<typeof totals>): string {
  let boundary = 0;
  const segments = slices
    .filter((slice) => slice.count)
    .map((slice) => {
      const start = boundary;
      boundary += slice.percent;
      return slice.color + ' ' + start + '% ' + boundary + '%';
    });
  return segments.length ? 'conic-gradient(' + segments.join(', ') + ')' : 'none';
}

export function metricsReport(projects: Project[], reviews: Review[], start: number) {
  const byProject = new Map<string, Review[]>();
  for (const project of projects) byProject.set(project.id, []);
  for (const review of reviews) {
    if (Date.parse(review.updated) >= start) byProject.get(review.projectId)?.push(review);
  }
  const groups = projects
    .flatMap((project) => {
      const rows = byProject.get(project.id) ?? [];
      if (!rows.length) return [];
      rows.sort((a, b) => Date.parse(b.updated) - Date.parse(a.updated));
      return [{ project, rows, totals: totals(rows) }];
    })
    .sort((a, b) => b.rows.length - a.rows.length || a.project.name.localeCompare(b.project.name, 'pt-BR'));

  const selected = groups.flatMap((group) => group.rows);
  const events = selected
    .flatMap((review) => review.history)
    .filter((event) => Date.parse(event.at) >= start);
  const slices = totals(selected);
  const approved = slices.find((slice) => slice.state === 'approved');
  return {
    groups,
    slices,
    ring: ring(slices),
    approvalRate: Math.round(approved?.percent ?? 0),
    total: selected.length,
    average: approvalTime(selected),
    ignored: events.filter((event) => event.action === 'ignore').length,
    accepted: events.filter((event) => event.action === 'accept').length,
  };
}
