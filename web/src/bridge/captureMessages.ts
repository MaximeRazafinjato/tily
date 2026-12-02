export type CaptureHostMessage =
  | { type: 'capture.taken'; request: number; png: string }
  | { type: 'capture.saved'; request: number; path: string }
  | { type: 'capture.read'; request: number; png: string }
  | { type: 'capture.failed'; request: number; message: string }

export type CaptureWebMessage =
  | { type: 'capture.window'; request: number }
  | { type: 'capture.save'; request: number; content: string }
  | { type: 'capture.read'; request: number; name: string }
