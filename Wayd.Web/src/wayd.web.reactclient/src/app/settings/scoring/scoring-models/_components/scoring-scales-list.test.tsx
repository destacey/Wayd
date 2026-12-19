import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import type { ModalFuncProps } from 'antd'
import type { ApiResponseError } from '@/src/services/api-fetch'
import { ScoringModelDetailsDto } from '@/src/services/api/wayd.schemas'
import ScoringScalesList from './scoring-scales-list'

const mockSuccess = vi.fn()
const mockError = vi.fn()
// Only the toasts the component shows; the rest of the message API is unused.
vi.mock(import('@/src/components/contexts/messaging'), () => ({
  useMessage: (() => ({
    success: mockSuccess,
    error: mockError,
  })) as unknown as typeof import('@/src/components/contexts/messaging').useMessage,
}))

// The levels grid has its own suite; this one covers the scale card's actions.
vi.mock(
  import('@/src/components/common/wayd-grid'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    WaydGrid: (() =>
      null) as unknown as typeof import('@/src/components/common/wayd-grid').WaydGrid,
  }),
)

// Captures the confirm dialog's options so a test can run what OK does.
const confirmed: { props?: ModalFuncProps } = {}
vi.mock(import('antd'), async (importOriginal) => {
  const antd = await importOriginal()
  return {
    ...antd,
    App: Object.assign(antd.App, {
      useApp: () => ({
        modal: {
          confirm: (props: ModalFuncProps) => {
            confirmed.props = props
          },
        },
      }),
    }) as typeof antd.App,
  }
})

type Api = typeof import('@/src/store/features/scoring/scoring-models-api')

const mockRemoveScale = vi.fn()
vi.mock(
  import('@/src/store/features/scoring/scoring-models-api'),
  async (importOriginal) => ({
    ...(await importOriginal()),
    useRemoveScoringScaleMutation: (() => [
      mockRemoveScale,
    ]) as unknown as Api['useRemoveScoringScaleMutation'],
    useRemoveScoringScaleLevelMutation: (() => [
      vi.fn(),
    ]) as unknown as Api['useRemoveScoringScaleLevelMutation'],
    useReorderScoringScaleLevelsMutation: (() => [
      vi.fn(),
    ]) as unknown as Api['useReorderScoringScaleLevelsMutation'],
  }),
)

const model = {
  id: 'model-1',
  versionId: 'model-1-v1',
  scales: [{ id: 'scale-1', name: 'Impact', order: 1, levels: [] }],
} as unknown as ScoringModelDetailsDto

const refused = (status: number, detail: string): ApiResponseError => ({
  kind: 'api-response',
  status,
  url: '/api/scoring-models/model-1/scales/scale-1',
  headers: {},
  detail,
})

const confirmDelete = async () => {
  render(<ScoringScalesList scoringModel={model} canManage />)
  await userEvent.click(screen.getByRole('button', { name: 'Delete' }))
  await confirmed.props!.onOk!()
}

describe('ScoringScalesList', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    confirmed.props = undefined
  })

  describe('deleting a scale', () => {
    it('removes the scale from its model', async () => {
      // Arrange
      mockRemoveScale.mockResolvedValue({ data: null })

      // Act
      await confirmDelete()

      // Assert
      expect(mockRemoveScale).toHaveBeenCalledWith({
        versionId: 'model-1-v1',
        scaleId: 'scale-1',
      })
      expect(mockSuccess).toHaveBeenCalledWith('Scale deleted successfully.')
      expect(mockError).not.toHaveBeenCalled()
    })

    it.each([
      [
        'a 400 shows its detail',
        refused(400, 'A scale used by a criterion cannot be deleted.'),
        'A scale used by a criterion cannot be deleted.',
      ],
      [
        "a 500 shows the list's message",
        refused(500, 'NullReferenceException'),
        'An unexpected error occurred while deleting the scale.',
      ],
    ])('%s', async (_, error, shown) => {
      // Arrange
      mockRemoveScale.mockResolvedValue({ error })

      // Act
      await confirmDelete()

      // Assert
      expect(mockError).toHaveBeenCalledWith(shown)
      expect(mockError).toHaveBeenCalledTimes(1)
      expect(mockSuccess).not.toHaveBeenCalled()
    })
  })
})
