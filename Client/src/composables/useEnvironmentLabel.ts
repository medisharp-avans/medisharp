export interface EnvironmentLabel {
  text: string
  classes: string
}

const LABELS: Record<string, EnvironmentLabel> = {
  staging: {
    text: 'Acceptance',
    classes: 'bg-blue-50 text-blue-700 ring-blue-200',
  },
  test: {
    text: 'Testing',
    classes: 'bg-red-50 text-red-700 ring-red-200',
  },
}

/** Geeft het label voor deze omgeving, of null op productie en lokaal. */
export function getEnvironmentLabel(
  environment: string | undefined = import.meta.env.VITE_APP_ENVIRONMENT,
): EnvironmentLabel | null {
  return LABELS[environment?.trim().toLowerCase() ?? ''] ?? null
}
