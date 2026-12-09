import type { Options } from 'html2canvas'

/**
 * Downloads a DOM element as a PNG image, captured at no less than 2x for crisp output.
 * @param {HTMLElement} element - The DOM element to capture.
 * @param {string} [fileName='image.png'] - The name of the saved image file.
 * @param {Partial<Options>} [options={}] - Additional options for html2canvas.
 */
export const saveElementAsImage = async (
  element: HTMLElement,
  fileName: string = 'image.png',
  options: Partial<Options> = {},
) => {
  if (!element) {
    console.error('No element provided to capture.')
    return
  }

  try {
    const { default: html2canvas } = await import('html2canvas')

    const canvas = await html2canvas(element, {
      backgroundColor: null, // transparent
      scale: Math.max(window.devicePixelRatio || 1, 2),
      ...options,
    })

    const image = canvas.toDataURL('image/png')

    const link = document.createElement('a')
    link.href = image
    link.download = fileName

    document.body.appendChild(link)
    link.click()

    document.body.removeChild(link)
  } catch (error) {
    console.error('Failed to save the element as an image:', error)
  }
}
