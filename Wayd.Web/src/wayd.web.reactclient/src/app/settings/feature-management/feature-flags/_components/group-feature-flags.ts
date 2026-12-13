import type {
  FeatureFlagDto,
  FeatureFlagModuleDto,
} from '@/src/services/api/wayd.schemas'
import { caseInsensitiveCompare } from '@/src/components/common/wayd-grid'

/** One module's card on the Feature Flags page. */
export interface FeatureFlagModuleGroup {
  module: FeatureFlagModuleDto
  /**
   * Whether the module the flags belong to is off, on the Modules page. Its
   * flags then read as off whatever their own state.
   */
  moduleOff: boolean
  /** The module's flags, by display name. */
  flags: FeatureFlagDto[]
}

const contains = (text: string | undefined | null, term: string) =>
  !!text && text.toLowerCase().includes(term)

/**
 * Groups flags into their modules, in module order, leaving out modules with
 * no flags. A search term keeps a flag whose name, key or description holds
 * it; a term in the module's name keeps all of the module's flags.
 */
export const groupFeatureFlags = (
  modules: FeatureFlagModuleDto[],
  flags: FeatureFlagDto[],
  search = '',
): FeatureFlagModuleGroup[] => {
  const term = search.trim().toLowerCase()
  const flagMatches = (flag: FeatureFlagDto) =>
    contains(flag.displayName, term) ||
    contains(flag.name, term) ||
    contains(flag.description, term)

  return [...modules]
    .sort((a, b) => a.order - b.order)
    .map((module): FeatureFlagModuleGroup => {
      const inModule = flags
        .filter((f) => f.module === module.code)
        .sort((a, b) => caseInsensitiveCompare(a.displayName, b.displayName))
      const moduleOff = inModule.some((f) => !f.isModuleEnabled)

      return {
        module,
        moduleOff,
        flags:
          !term || contains(module.name, term)
            ? inModule
            : inModule.filter(flagMatches),
      }
    })
    .filter((group) => group.flags.length > 0)
}
