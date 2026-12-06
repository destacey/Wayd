import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import PlanVersionForm from './plan-version-form'
import type { UseModalFormOptions } from '@/src/hooks'

const planVersion = vi.fn()
const cutVersion = vi.fn()
const markReleased = vi.fn()
const errorMessage = vi.fn()
const successMessage = vi.fn()

vi.mock('@/src/components/contexts/messaging', () => ({
  useMessage: () => ({ error: errorMessage, success: successMessage }),
}))

vi.mock('@/src/store/features/product-management/versions-api', () => ({
  usePlanVersionMutation: () => [planVersion],
  useCutVersionMutation: () => [cutVersion],
  useMarkVersionReleasedMutation: () => [markReleased],
}))

vi.mock('@/src/store/features/product-management/products-api', () => ({
  useGetProductsQuery: () => ({
    data: [{ id: 'product-1', key: 7, name: 'Wayd API', isReleasable: true }],
    isLoading: false,
  }),
}))

// Not spread from the real barrel: it re-exports store-bound hooks, and pulling those in
// initialises a store this form never touches. The form instance is real, though — antd's Form
// binds to it, and a stub breaks on render.
vi.mock(import('@/src/hooks'), async () => {
  const { Form } = await vi.importActual<typeof import('antd')>('antd')
  return {
    useModalForm: <TValues,>({ onSubmit }: UseModalFormOptions<TValues>) => {
      const [form] = Form.useForm<TValues>()
      return {
        form,
        isOpen: true,
        isValid: true,
        isSaving: false,
        handleOk: async () => {
          await onSubmit(form.getFieldsValue(), form)
        },
        handleCancel: vi.fn(),
      }
    },
  }
})

const renderForm = () =>
  render(<PlanVersionForm onFormComplete={() => {}} onFormCancel={() => {}} />)

const save = async () => {
  await userEvent.click(screen.getByRole('button', { name: 'Add' }))
}

const typeDate = async (label: string, value: string) => {
  const input = screen.getByLabelText(label)
  await userEvent.click(input)
  await userEvent.type(input, value)
  await userEvent.keyboard('{Enter}')
}

describe('PlanVersionForm', () => {
  beforeEach(() => {
    planVersion
      .mockReset()
      .mockReturnValue({ unwrap: () => Promise.resolve({ id: 'r1', key: 4 }) })
    cutVersion.mockReset().mockResolvedValue({ data: undefined })
    markReleased.mockReset().mockResolvedValue({ data: undefined })
    errorMessage.mockReset()
    successMessage.mockReset()
  })

  it('records only the version when no dates are given', async () => {
    // Arrange — a version genuinely being planned has neither date yet.
    renderForm()

    // Act
    await save()

    // Assert
    expect(planVersion).toHaveBeenCalledTimes(1)
    expect(cutVersion).not.toHaveBeenCalled()
    expect(markReleased).not.toHaveBeenCalled()
  })

  it('walks the lifecycle for a version entered after it shipped', async () => {
    // Arrange — the case this exists for: someone recording what already happened.
    renderForm()
    await typeDate('Cut At', '2026-04-10 09:00:00')
    await typeDate('Released At', '2026-04-20 21:30:00')

    // Act
    await save()

    // Assert
    expect(planVersion).toHaveBeenCalledTimes(1)
    expect(cutVersion).toHaveBeenCalledTimes(1)
    expect(markReleased).toHaveBeenCalledTimes(1)
    // Moments, not days: the times entered reach the API.
    expect(markReleased).toHaveBeenCalledWith(
      expect.objectContaining({
        request: expect.objectContaining({
          releasedAt: new Date(2026, 3, 20, 21, 30).toISOString(),
        }),
      }),
    )
  })

  it('reports the version it created when a later step fails', async () => {
    // Arrange — the version exists by then, so telling someone it failed would invite a second one.
    cutVersion.mockResolvedValue({ error: { status: 400 } })
    renderForm()
    await typeDate('Cut At', '2026-04-10 09:00:00')

    // Act
    await save()

    // Assert
    expect(markReleased).not.toHaveBeenCalled()
    expect(errorMessage).toHaveBeenCalledWith(
      expect.stringContaining('Version 4 was created'),
    )
    expect(successMessage).not.toHaveBeenCalled()
  })
})
