export enum SettingsSection {
  Shells = 'shells',
  Terminals = 'terminals',
  Appearance = 'appearance',
  Ambiance = 'ambiance',
  Shortcuts = 'shortcuts',
  Projects = 'projects',
  Notifications = 'notifications',
  Agents = 'agents',
  Sync = 'sync',
  Achievements = 'achievements',
  Admin = 'admin',
  Updates = 'updates',
  ReleaseNotes = 'releaseNotes',
}

export const SETTINGS_SECTION_LABELS: Record<SettingsSection, string> = {
  [SettingsSection.Shells]: 'Shells et éditeur',
  [SettingsSection.Terminals]: 'Terminaux',
  [SettingsSection.Appearance]: 'Apparence',
  [SettingsSection.Ambiance]: 'Ambiance',
  [SettingsSection.Shortcuts]: 'Raccourcis clavier',
  [SettingsSection.Projects]: 'Projets et Git',
  [SettingsSection.Notifications]: 'Notifications',
  [SettingsSection.Agents]: 'Agents et MCP',
  [SettingsSection.Sync]: 'Synchronisation',
  [SettingsSection.Updates]: 'Mises à jour',
  [SettingsSection.ReleaseNotes]: 'Notes de version',
  [SettingsSection.Achievements]: 'Stats et Succès',
  [SettingsSection.Admin]: 'Admin',
}

export const PUBLIC_SETTINGS_SECTIONS = Object.values(SettingsSection).filter((section) => section !== SettingsSection.Admin)

export const settingsTabId = (section: SettingsSection): string => `settings-tab-${section}`
