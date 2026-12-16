namespace CinemaReservation

open System
open System.Threading
open System.Threading.Tasks

/// Async / Task versions of the file operations, so the UI never freezes while files are read or written.
module AsyncStorage =

    /// Only one file operation at a time (prevents two saves from writing the same file together)
    let private fileLock = new SemaphoreSlim(1, 1)

    /// Waits for the lock (async), runs blocking file work on a thread-pool thread, then releases the lock.
    let private runExclusive (work: unit -> 'T) : Async<'T> =
        async {
            do! fileLock.WaitAsync() |> Async.AwaitTask
            try
                return! Task.Run<'T>(fun () -> work ()) |> Async.AwaitTask
            finally
                fileLock.Release() |> ignore
        }

    /// Async version of TicketStorage.loadAllTickets
    let loadAllTicketsAsync () : Async<Ticket list> =
        runExclusive TicketStorage.loadAllTickets

    /// Async version of TicketStorage.saveTicket
    let saveTicketAsync (ticket: Ticket) : Async<unit> =
        runExclusive (fun () -> TicketStorage.saveTicket ticket)

    /// Async + Result: any exception (corrupted file, locked file...) becomes Error instead of crashing the app
    let tryLoadAllTicketsAsync () : Async<Result<Ticket list, string>> =
        async {
            let! outcome = loadAllTicketsAsync () |> Async.Catch
            match outcome with
            | Choice1Of2 tickets -> return Ok tickets
            | Choice2Of2 ex -> return Error ex.Message
        }

    /// Task-returning wrapper (for code that expects Task<T>, e.g. C# or await-based APIs)
    let loadAllTicketsTask () : Task<Ticket list> =
        Async.StartAsTask (loadAllTicketsAsync ())

    /// Sales summary per movie: (title, ticketsCount, revenue).
    /// Tickets are loaded once, then every movie is processed in parallel with Async.Parallel.
    let salesSummaryAsync () : Async<(string * int * decimal) list> =
        async {
            let! tickets = loadAllTicketsAsync ()

            let! rows =
                BookingEngine.Movies
                |> List.map (fun movie ->
                    async {
                        let own = tickets |> List.filter (fun t -> t.MovieTitle = movie.Title)
                        return movie.Title, own |> List.sumBy (fun t -> t.SeatCount), own |> List.sumBy (fun t -> t.TotalPrice)
                    })
                |> Async.Parallel

            return List.ofArray rows
        }

/// Async booking: validation comes from the booking { } computation expression, saving is async.
module AsyncBooking =

    let private setStatus (grid: Seat[,]) (coords: (int * int) list) (status: SeatStatus) =
        coords |> List.iter (fun (r, c) -> grid.[r, c] <- { grid.[r, c] with Status = status })

    /// Same inputs as BookingEngine.bookMultipleSeats but returns Async<BookingResult>.
    /// Seats are marked as reserved BEFORE the first await, so a second click can't double-book them.
    /// If saving fails, the seats are released again and StorageError is returned.
    let bookSeatsAsync
        (grid: Seat[,])
        (selectedCoords: (int * int) list)
        (customerName: string)
        (movieTitle: string)
        (showDate: string)
        (showtime: string) : Async<BookingResult> =

        async {
            match BookingWorkflow.prepareBooking grid selectedCoords customerName movieTitle showDate showtime with
            | Error failure -> return failure
            | Ok (ticket, ordered) ->
                setStatus grid ordered (Reserved ticket.TicketId)
                let! saved = AsyncStorage.saveTicketAsync ticket |> Async.Catch
                match saved with
                | Choice1Of2 () -> return BookingSuccess ticket
                | Choice2Of2 ex ->
                    setStatus grid ordered Available
                    return StorageError ex.Message
        }
