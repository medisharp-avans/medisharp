export interface ConnectIcalRequest {
  icalUrl: string
}

export interface ConnectIcalResponse {
  message: string
}

export interface CalendarStatus {
  connected: boolean
}
