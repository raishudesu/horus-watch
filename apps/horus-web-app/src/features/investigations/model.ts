// Types shared by every investigation slice (mirrors XAPI enums).

export type Channel = 'Sms' | 'Email' | 'Url'
export type Status = 'Pending' | 'Completed' | 'Failed'

/** Undetermined means "no signals found", never "safe". */
export type RiskLevel = 'Undetermined' | 'Low' | 'Medium' | 'High'
