import { configureStore } from '@reduxjs/toolkit'
import { render } from '@testing-library/react'
import type { ReactNode } from 'react'
import { Provider } from 'react-redux'
import type { ApiResponseError } from '@/src/services/api-response-error'
import { apiSlice } from '@/src/store/features/apiSlice'

/**
 * Stands in for antd's `Modal` in the team form suites. Under jsdom,
 * `Form.useWatch` does not refire after typing, so the forms never enable OK;
 * this OK button is always enabled and submits whatever the form holds. It
 * renders no cancel button, title or loading state.
 */
export const ModalStandIn = ({
  open,
  okText,
  onOk,
  children,
}: {
  open?: boolean
  okText?: ReactNode
  onOk?: () => void
  children?: ReactNode
}) =>
  open ? (
    <div>
      {children}
      <button type="button" onClick={onOk}>
        {okText}
      </button>
    </div>
  ) : null

/** Renders a form inside a store running the real API slice. */
export const renderWithStore = (ui: ReactNode) => {
  const store = configureStore({
    reducer: { [apiSlice.reducerPath]: apiSlice.reducer },
    middleware: (getDefault) => getDefault().concat(apiSlice.middleware),
  })
  return render(<Provider store={store}>{ui}</Provider>)
}

/** A response the server refused with the given problem details. */
export const refused = (
  problem: Pick<ApiResponseError, 'status' | 'detail' | 'errors'>,
): ApiResponseError => ({
  kind: 'api-response',
  url: '/api/organization/teams',
  headers: {},
  ...problem,
})
