namespace CinemaReservation

open System

module BookingEngine =

    let RowsCount = 6
    let ColsCount = 8

    let Movies : MovieInfo list = [
        { Title = "Dune: Part Three"; Genre = "Sci-Fi • Adventure • IMAX"; Duration = "2h 48m"; Rating = "PG-13"; PosterFile = "dune3.png" }
        { Title = "Avengers: Doomsday"; Genre = "Action • Sci-Fi • Marvel"; Duration = "2h 55m"; Rating = "PG-13"; PosterFile = "avengers.png" }
        { Title = "Jumanji 3"; Genre = "Action • Comedy • Fantasy"; Duration = "2h 12m"; Rating = "PG-13"; PosterFile = "jumanji3.png" }
        { Title = "Hadouta (حدوتة)"; Genre = "Drama • Mystery • Arabic"; Duration = "2h 05m"; Rating = "PG"; PosterFile = "hadouta.png" }
    ]

    let normalizeShowDate (showDate: string) =
        if String.IsNullOrWhiteSpace(showDate) then String.Empty
        else showDate.Replace(",", "").Trim()

    let rowToLetter (row: int) =
        char (int 'A' + row) |> string

    let formatSeatLabel (row: int) (col: int) =
        sprintf "%s%d" (rowToLetter row) (col + 1)

    /// Parses a seat label like "B4" back into (rowIndex, colIndex)
    let tryParseSeatLabel (label: string) : (int * int) option =
        let clean = label.Trim().ToUpper()
        if clean.Length >= 2 then
            let r = int clean.[0] - int 'A'
            match Int32.TryParse(clean.Substring(1)) with
            | true, cOneBased when r >= 0 && r < RowsCount && cOneBased >= 1 && cOneBased <= ColsCount ->
                Some (r, cOneBased - 1)
            | _ -> None
        else None

    /// Creates a 2D array of seats for a specific Movie + Date + Showtime and restores matching bookings
    let createCinemaGridForShow (movieTitle: string) (showDate: string) (showtime: string) (allTickets: Ticket list) : Seat[,] =
        let normalizedShowDate = normalizeShowDate showDate
        let grid =
            Array2D.init RowsCount ColsCount (fun r c ->
                let isVip = (r >= 4) // Last 2 rows (E & F) are VIP Recliner seats
                {
                    Row = r
                    Col = c
                    Label = formatSeatLabel r c
                    IsVip = isVip
                    Price = if isVip then 220M else 150M
                    Status = Available
                })

        allTickets
        |> List.filter (fun t -> t.MovieTitle = movieTitle && normalizeShowDate t.ShowDate = normalizedShowDate && t.Showtime = showtime)
        |> List.iter (fun t ->
            t.SeatsSummary.Split(';')
            |> Array.iter (fun rawSeat ->
                match tryParseSeatLabel rawSeat with
                | Some (r, c) ->
                    grid.[r, c] <- { grid.[r, c] with Status = Reserved t.TicketId }
                | None -> ()
            )
        )
        grid

    let generateUniqueTicketId () =
        let datePart = DateTime.Now.ToString("yyyyMMdd")
        let randomPart = Guid.NewGuid().ToString("N").Substring(0, 6).ToUpper()
        sprintf "TKT-%s-%s" datePart randomPart

    /// Higher-order function to count seats matching a predicate across the 2D array
    let countSeats (predicate: Seat -> bool) (grid: Seat[,]) : int =
        let mutable count = 0
        grid |> Array2D.iter (fun seat -> if predicate seat then count <- count + 1)
        count

    /// Books multiple selected seats in a single transaction with Pattern Matching validation
    let bookMultipleSeats
        (grid: Seat[,])
        (selectedCoords: (int * int) list)
        (customerName: string)
        (movieTitle: string)
        (showDate: string)
        (showtime: string) : BookingResult =

        if String.IsNullOrWhiteSpace(customerName) then
            InvalidCustomerInput "Please enter the customer's full name first."
        elif List.isEmpty selectedCoords then
            InvalidSeatSelection "Please select at least one seat from the auditorium map (or add by Row & Column)."
        else
            let invalidCoord =
                selectedCoords
                |> List.tryFind (fun (r, c) -> r < 0 || r >= RowsCount || c < 0 || c >= ColsCount)

            match invalidCoord with
            | Some (r, c) ->
                InvalidSeatSelection (sprintf "Seat coordinates (Row %d, Col %d) are out of range." (r + 1) (c + 1))
            | None ->
                let conflictSeat =
                    selectedCoords
                    |> List.tryPick (fun (r, c) ->
                        match grid.[r, c].Status with
                        | Reserved existingId -> Some (grid.[r, c].Label, existingId)
                        | Available -> None)

                match conflictSeat with
                | Some (label, existingId) ->
                    SeatAlreadyReserved (sprintf "Seat %s is already booked (Ticket ID: %s). Please deselect it." label existingId)
                | None ->
                    let orderedCoords = selectedCoords |> List.distinct |> List.sort
                    let newTicketId = generateUniqueTicketId ()
                    let seatObjects = orderedCoords |> List.map (fun (r, c) -> grid.[r, c])
                    let totalPrice = seatObjects |> List.sumBy (fun s -> s.Price)
                    let seatsSummary = seatObjects |> List.map (fun s -> s.Label) |> String.concat "; "

                    let ticket = {
                        TicketId = newTicketId
                        CustomerName = customerName.Trim()
                        MovieTitle = movieTitle
                        ShowDate = normalizeShowDate showDate
                        Showtime = showtime
                        SeatsSummary = seatsSummary
                        SeatCount = seatObjects.Length
                        TotalPrice = totalPrice
                        BookedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
                    }

                    orderedCoords
                    |> List.iter (fun (r, c) ->
                        grid.[r, c] <- { grid.[r, c] with Status = Reserved newTicketId }
                    )

                    TicketStorage.saveTicket ticket
                    BookingSuccess ticket
