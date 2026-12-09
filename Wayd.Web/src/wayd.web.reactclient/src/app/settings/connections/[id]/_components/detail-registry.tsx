'use client'

import { ConnectionDetailsDto } from '@/src/services/api/wayd.schemas'
import { ConnectorType } from '@/src/types/connectors'
import type { ItemType } from 'antd/es/menu/interface'
import { ComponentType, ReactNode } from 'react'
import { azureDevOpsDetailEntry } from '../azure-devops'
import { azureOpenAIDetailEntry } from '../azure-openai'
import { entraDetailEntry } from '../entra'
import { teamsDetailEntry } from '../teams'
import { workdayDetailEntry } from '../workday'

export interface ConnectionSectionDefinition {
  /**
   * Stable identifier. This appears in the URL as `?section={key}`, so it is a
   * public contract — renaming one breaks links people have already shared.
   */
  key: string
  label: string
  /**
   * Renders the section body. Receives the base `ConnectionDetailsDto`, so a
   * connector narrows it to its own DTO.
   */
  render: (connection: ConnectionDetailsDto) => ReactNode
}

export interface ConnectionActionContext {
  connectionId: string
  connection: ConnectionDetailsDto
  reload: () => void
  canUpdate: boolean
}

export interface DetailEntry {
  /** Component that renders the Overview section — the connector's own config. */
  Details: ComponentType<{ connection: ConnectionDetailsDto }>
  /**
   * Sections beyond Overview (e.g. AzDO Projects). A
   * connector with none renders a record page with no rail.
   */
  extraSections?: ConnectionSectionDefinition[]
  /**
   * Optional component that renders nothing and pushes connector-specific menu
   * actions (sync toggle, etc.) up through `setItems` from an effect.
   *
   * A component, not a hook, so the page shell can mount it conditionally
   * without violating the Rules of Hooks.
   */
  ExtraActions?: ComponentType<{
    ctx: ConnectionActionContext
    setItems: (items: ItemType[]) => void
  }>
  /**
   * Optional connector-specific wrapper rendered around the page body —
   * used by AzDO to provide its connection context to child components.
   */
  Wrapper?: ComponentType<{
    connection: ConnectionDetailsDto
    reload: () => void
    children: ReactNode
  }>
  /**
   * Optional URL to launch the connection's external system (e.g. AzDO org URL).
   * If provided, an "open in external system" icon renders next to the title.
   */
  getExternalUrl?: (connection: ConnectionDetailsDto) => string | undefined
  /**
   * Override the default edit form for connectors that need custom UI.
   * If omitted, the registry-driven generic edit form is used.
   */
  EditForm?: ComponentType<{
    id: string
    connection: ConnectionDetailsDto
    onFormUpdate: () => void
    onFormCancel: () => void
  }>
}

export const DETAIL_REGISTRY: Partial<Record<ConnectorType, DetailEntry>> = {
  [ConnectorType.AzureDevOps]: azureDevOpsDetailEntry,
  [ConnectorType.AzureOpenAI]: azureOpenAIDetailEntry,
  [ConnectorType.Entra]: entraDetailEntry,
  [ConnectorType.Workday]: workdayDetailEntry,
  [ConnectorType.Teams]: teamsDetailEntry,
}

const NAME_TO_TYPE: Record<string, ConnectorType> = {
  'Azure DevOps': ConnectorType.AzureDevOps,
  'Azure OpenAI': ConnectorType.AzureOpenAI,
  Entra: ConnectorType.Entra,
  Workday: ConnectorType.Workday,
  'Microsoft Teams': ConnectorType.Teams,
}

/**
 * The registry entry for a connection, or undefined for a connector the client
 * does not know. The API sends the connector as `{ id, name }`, so it is matched
 * by name through `NAME_TO_TYPE`; a new connector needs an entry there and in
 * `DETAIL_REGISTRY`.
 */
export const getDetailEntry = (
  connection: ConnectionDetailsDto | undefined,
): DetailEntry | undefined => {
  const name = connection?.connector?.name
  if (!name) return undefined
  const type = NAME_TO_TYPE[name]
  return type !== undefined ? DETAIL_REGISTRY[type] : undefined
}
