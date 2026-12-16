export const earlyWarningKeys = {
  all: ['early-warnings'] as const,
  list: () => [...earlyWarningKeys.all, 'list'] as const,
  detail: (episodeId: string) => [...earlyWarningKeys.all, 'detail', episodeId] as const,
  reports: (episodeId: string) => [...earlyWarningKeys.all, 'reports', episodeId] as const,
  report: (episodeId: string, version: number) =>
    [...earlyWarningKeys.reports(episodeId), version] as const,
};
