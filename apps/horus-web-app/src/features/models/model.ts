// Types shared by every model slice (mirrors XAPI).

export type DownloadState = 'Downloading' | 'Completed' | 'Failed' | 'Cancelled'

/** Progress of one model download; status is the runtime's own step text, e.g. "pulling manifest". */
export interface Download {
  state: DownloadState
  status: string
  completedBytes: number
  totalBytes: number
  error: string | null
}
