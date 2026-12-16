namespace CinemaReservation

open System

/// Custom Computation Expression builder.
/// It chains validation steps that return Result<'T, BookingResult>:
/// the first step that returns Error stops the whole workflow (short-circuit),
/// so we avoid deeply nested if / match blocks.
type BookingBuilder() =

    /// let!  and  do!  -> run the next step only if the previous one is Ok
    member _.Bind(m: Result<'a, BookingResult>, f: 'a -> Result<'b, BookingResult>) : Result<'b, BookingResult> =
        Result.bind f m

    /// return x  -> wrap a value in Ok
    member _.Return(x: 'a) : Result<'a, BookingResult> = Ok x

    /// return! m  -> return an existing Result as it is
    member _.ReturnFrom(m: Result<'a, BookingResult>) : Result<'a, BookingResult> = m

    /// Used when a branch has no value (for example: if ... then ...)
    member _.Zero() : Result<unit, BookingResult> = Ok ()

    /// Delay / Run make the body lazy and run it exactly once
    member _.Delay(f: unit -> Result<'a, BookingResult>) : unit -> Result<'a, BookingResult> = f
    member _.Run(f: unit -> Result<'a, BookingResult>) : Result<'a, BookingResult> = f ()

    /// Sequencing two steps inside the same expression
    member _.Combine(m: Result<unit, BookingResult>, f: unit -> Result<'a, BookingResult>) : Result<'a, BookingResult> =
        Result.bind f m

module BookingWorkflow =

    /// The computation expression instance: booking { ... }
    let booking = BookingBuilder()

    // ---------- Small validation steps (each one returns a Result) ----------

    let private validateCustomer (name: string) : Result<string, BookingResult> =
        if String.IsNullOrWhiteSpace(name) then
            Error (InvalidCustomerInput "Please enter the customer's full name first.")
        else
            Ok (name.Trim())

    let private validateSelection (coords: (int * int) list) : Result<(int * int) list, BookingResult> =
        if List.isEmpty coords then
            Error (InvalidSeatSelection "Please select at least one seat from the auditorium map (or add by Row & Column).")
        else
            Ok coords

    let private validateRange (coords: (int * int) list) : Result<unit, BookingResult> =
        let outOfRange =
            coords
            |> List.tryFind (fun (r, c) ->
                r < 0 || r >= BookingEngine.RowsCount || c < 0 || c >= BookingEngine.ColsCount)

        match outOfRange with
        | Some (r, c) ->
            Error (InvalidSeatSelection (sprintf "Seat coordinates (Row %d, Col %d) are out of range." (r + 1) (c + 1)))
        | None -> Ok ()

    let private validateAvailability (grid: Seat[,]) (coords: (int * int) list) : Result<unit, BookingResult> =
        let conflict =
            coords
            |> List.tryPick (fun (r, c) ->
                match grid.[r, c].Status with
                | Reserved existingId -> Some (grid.[r, c].Label, existingId)
                | Available -> None)

        match conflict with
        | Some (label, existingId) ->
            Error (SeatAlreadyReserved (sprintf "Seat %s is already booked (Ticket ID: %s). Please deselect it." label existingId))
        | None -> Ok ()

    // ---------- The workflow ----------

    /// Validates the request and builds the Ticket. It is PURE: no file access and the grid is not changed.
    /// Returns Ok (ticket, orderedSeatCoordinates) or Error with the matching BookingResult case.
    let prepareBooking
        (grid: Seat[,])
        (selectedCoords: (int * int) list)
        (customerName: string)
        (movieTitle: string)
        (showDate: string)
        (showtime: string) : Result<Ticket * (int * int) list, BookingResult> =

        booking {
            let! name = validateCustomer customerName
            let! selected = validateSelection selectedCoords
            do! validateRange selected
            do! validateAvailability grid selected

            let ordered = selected |> List.distinct |> List.sort
            let seats = ordered |> List.map (fun (r, c) -> grid.[r, c])

            let ticket = {
                TicketId = BookingEngine.generateUniqueTicketId ()
                CustomerName = name
                MovieTitle = movieTitle
                ShowDate = BookingEngine.normalizeShowDate showDate
                Showtime = showtime
                SeatsSummary = seats |> List.map (fun s -> s.Label) |> String.concat "; "
                SeatCount = seats.Length
                TotalPrice = seats |> List.sumBy (fun s -> s.Price)
                BookedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            }

            return ticket, ordered
        }
