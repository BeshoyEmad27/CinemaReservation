namespace CinemaReservation

open System

/// Discriminated Union representing the state of a cinema seat
type SeatStatus =
    | Available
    | Reserved of ticketId: string

/// Immutable Record representing a single seat in the 2D layout
type Seat = {
    Row: int
    Col: int
    Label: string
    IsVip: bool
    Price: decimal
    Status: SeatStatus
}

/// Immutable Record representing a movie with its poster and metadata
type MovieInfo = {
    Title: string
    Genre: string
    Duration: string
    Rating: string
    PosterFile: string
}

/// Immutable Record representing a booked cinema ticket (supports multi-seat booking)
type Ticket = {
    TicketId: string
    CustomerName: string
    MovieTitle: string
    ShowDate: string
    Showtime: string
    SeatsSummary: string
    SeatCount: int
    TotalPrice: decimal
    BookedAt: string
}

/// Discriminated Union for Pattern Matching booking outcomes
type BookingResult =
    | BookingSuccess of Ticket
    | SeatAlreadyReserved of string
    | InvalidSeatSelection of string
    | InvalidCustomerInput of string
    | StorageError of string
