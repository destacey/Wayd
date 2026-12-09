// @vitest-environment jsdom
import type { Mock } from 'vitest'
import html2canvas from 'html2canvas'
import { saveElementAsImage } from './save-element-as-image'

vi.mock('html2canvas', () => ({ default: vi.fn() }))

describe('saveElementAsImage', () => {
  let element: HTMLElement

  beforeEach(() => {
    element = document.createElement('div')
    element.id = 'test-element'
    document.body.appendChild(element)

    const canvas = document.createElement('canvas')
    canvas.toDataURL = vi.fn(() => 'data:image/png;base64,dummy')
    ;(html2canvas as Mock).mockResolvedValue(canvas)
  })

  afterEach(() => {
    document.body.innerHTML = ''
    vi.clearAllMocks()
  })

  test('calls html2canvas with the provided element', async () => {
    await saveElementAsImage(element)

    expect(html2canvas).toHaveBeenCalledWith(element, expect.any(Object))
  })

  test('triggers a download with the correct filename', async () => {
    const createElementSpy = vi.spyOn(document, 'createElement')
    const appendChildSpy = vi.spyOn(document.body, 'appendChild')
    const removeChildSpy = vi.spyOn(document.body, 'removeChild')

    await saveElementAsImage(element, 'custom-filename.png')

    expect(createElementSpy).toHaveBeenCalledWith('a')

    expect(appendChildSpy).toHaveBeenCalled()

    expect(removeChildSpy).toHaveBeenCalled()

    const link = appendChildSpy.mock.calls[0][0] as HTMLAnchorElement
    expect(link.download).toBe('custom-filename.png')
    expect(link.href).toBe('data:image/png;base64,dummy')
  })

  test('handles missing element gracefully', async () => {
    const consoleErrorSpy = vi
      .spyOn(console, 'error')
      .mockImplementation(() => {})

    await saveElementAsImage(null as any)

    expect(html2canvas).not.toHaveBeenCalled()

    expect(consoleErrorSpy).toHaveBeenCalledWith(
      'No element provided to capture.',
    )

    consoleErrorSpy.mockRestore()
  })

  test('uses minimum 2x scale for crisp images', async () => {
    // jsdom defaults devicePixelRatio to undefined
    await saveElementAsImage(element)

    expect(html2canvas).toHaveBeenCalledWith(
      element,
      expect.objectContaining({ scale: 2 }),
    )
  })

  test('uses devicePixelRatio when greater than 2', async () => {
    const descriptor = Object.getOwnPropertyDescriptor(
      window,
      'devicePixelRatio',
    )
    Object.defineProperty(window, 'devicePixelRatio', {
      value: 3,
      writable: true,
      configurable: true,
    })

    try {
      await saveElementAsImage(element)

      expect(html2canvas).toHaveBeenCalledWith(
        element,
        expect.objectContaining({ scale: 3 }),
      )
    } finally {
      if (descriptor) {
        Object.defineProperty(window, 'devicePixelRatio', descriptor)
      } else {
        delete (window as any).devicePixelRatio
      }
    }
  })

  test('allows custom options to override scale', async () => {
    await saveElementAsImage(element, 'image.png', { scale: 4 })

    expect(html2canvas).toHaveBeenCalledWith(
      element,
      expect.objectContaining({ scale: 4 }),
    )
  })

  test('logs an error if html2canvas fails', async () => {
    ;(html2canvas as Mock).mockRejectedValue(new Error('Canvas error'))
    const consoleErrorSpy = vi
      .spyOn(console, 'error')
      .mockImplementation(() => {})

    await saveElementAsImage(element)

    expect(consoleErrorSpy).toHaveBeenCalledWith(
      'Failed to save the element as an image:',
      expect.any(Error),
    )

    consoleErrorSpy.mockRestore()
  })
})
