// Types
export type {
  FilterOption,
  FilterOptionsPage,
  FilterOptionsRequest,
  FilterOptionsSource,
  WaydGridColumnMeta,
  WaydGridProps,
  WaydGridHandle,
  GridColumnContext,
  GroupHeaderContext,
  RowReorderEvent,
  WaydGridServerSource,
} from './types'
export type {
  ServerPage,
  ServerPageRequest,
} from '../wayd-grid-core/server/server-page-cache'

// Tree-mode types + utilities (re-exported from the shared grid core so
// consumers have a single import surface)
export type {
  TreeNode,
  FlattenedTreeNode,
  DragProjection,
  MoveValidator,
} from '../wayd-grid-core/dnd/tree-projection'
export { defaultMoveValidator } from '../wayd-grid-core/dnd/tree-projection'
export type { DraftItem } from '../wayd-grid-core/draft-utils'
export {
  buildTree,
  countTreeNodes,
  findNodeById,
  flattenTree,
  rowAfterRemoving,
} from '../wayd-grid-core/tree-utils'
export {
  DragHandleCell,
  useGridDragHandle,
} from '../wayd-grid-core/dnd/grid-dnd'

// Filter functions (re-exported from the shared grid core so wayd-grid
// consumers have a single import surface)
export {
  stringContainsFilter,
  setContainsFilter,
  numberRangeFilter,
} from '../wayd-grid-core/grid-filters'

// Sorting utilities
export {
  caseInsensitiveCompare,
  dateSortBy,
  sortEmptyLast,
  workItemKeySort,
  workStatusCategorySort,
} from '../wayd-grid-core/grid-sorting'

// Set filter options for a column on a closed set (an enum), listed without a
// request — the counterpart of meta.filterOptionsSource for open sets.
export { enumFilterOptions } from '../wayd-grid-core/filter-options'

// Multi-value set filter (set panel over individual values, e.g. a Roles column
// whose accessor is the comma-joined names). Pair with meta.filterOptions.
export { createMultiValueSetFilter } from '../wayd-grid-core/filters'

// Multi-value ("CSV") column factory — builds a tag-list cell + multi-value set
// filter for a column whose data is comma-separated values or an array. The set
// panel's checkbox list is faceted from live data (via meta.multiValues), so
// no option list is passed. Prefer this over wiring those pieces by hand.
// The hidden `Id` column the grid appends so users can export record ids for
// imports. Exported for grids that need to reference it by id.
export { ID_COLUMN_ID } from '../wayd-grid-core/id-column'

export { createCsvColumn, splitCsv } from '../wayd-grid-core/csv-column'
export type { CsvColumnOptions } from '../wayd-grid-core/csv-column'
export { default as TagListCell } from '../wayd-grid-core/tag-list-cell'
export type { TagListCellProps } from '../wayd-grid-core/tag-list-cell'

// Column types (declarative via meta.columnType) + helpers, re-exported from
// the shared grid core so consumers keep a single import surface
export {
  applyColumnType,
  formatDateOnly,
  formatDateTime,
  YES,
  NO,
} from '../wayd-grid-core/column-types'
export type { WaydColumnType } from './types'

// Reusable row-actions column (⋯ dropdown, per-row getItems)
export {
  createActionsColumn,
  ACTIONS_COLUMN_SIZE,
} from '../wayd-grid-core/actions-column'
export type { ActionsColumnOptions } from '../wayd-grid-core/actions-column'

// Cell renderers (link builders taking the domain object)
export {
  renderTeamLink,
  renderPlanningIntervalLink,
  renderProjectLink,
  renderPortfolioLink,
  renderProgramLink,
  renderWorkspaceLink,
  renderProductLink,
  renderVersionLink,
  renderReleaseLink,
  renderSprintLink,
  renderUserLink,
  renderWorkItemLink,
  renderAssignedToLink,
  renderEmployeeLink,
  renderWorkStatusTag,
  renderDependencyHealthTag,
} from '../wayd-grid-core/cell-renderers'
export type {
  TeamLinkTarget,
  NavLinkTarget,
  SprintLinkTarget,
  UserLinkTarget,
  WorkItemLinkTarget,
  AssignedToLinkTarget,
  EmployeeLinkTarget,
  WorkStatusTagTarget,
  DependencyHealthTarget,
} from '../wayd-grid-core/cell-renderers'

// Column layout persistence (opt-in via WaydGrid's persistStateKey prop) —
// the account-page controls live outside the grid, hence the re-export
export {
  GRID_PERSISTENCE_ENABLED_KEY,
  clearAllGridColumnState,
} from '../wayd-grid-core/use-grid-persistence'

// Components (the toolbar lives in the shared grid core; re-exported under
// its WaydGrid* names)
export { default as WaydGridToolbar } from '../wayd-grid-core/grid-toolbar'
export type { GridToolbarProps as WaydGridToolbarProps } from '../wayd-grid-core/grid-toolbar'
export { default as WaydGrid } from './wayd-grid'

// Page controls for a grid over a server-paged list (PagedResponse)
export {
  default as WaydGridPager,
  useGridPaging,
  GRID_PAGE_SIZE_OPTIONS,
} from './wayd-grid-pager'
export type { GridPaging, WaydGridPagerProps } from './wayd-grid-pager'

// Cell editing: editor factories for meta.editor, and the keyboard help the
// grid shows by default once it edits.
export {
  textEditor,
  numberEditor,
  selectEditor,
  dateEditor,
  pairedEditors,
} from '../wayd-grid-core/cell-editing/editors'
export type { SelectEditorOption } from '../wayd-grid-core/cell-editing/editors'
export type {
  CellEditor,
  CellEditorProps,
  CellMark,
} from '../wayd-grid-core/cell-editing/types'
export { WaydGridKeyboardHelp } from '../wayd-grid-core/cell-editing/grid-keyboard-help'
export { GRID_KEYMAP } from '../wayd-grid-core/cell-editing/grid-keymap'
