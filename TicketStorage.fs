namespace CinemaReservation

open System
open System.Globalization
open System.IO
open System.Text

module TicketStorage =

    let private csvFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tickets.csv")
    let private readableLogPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tickets_receipts.txt")
    let private csvHeader = "TicketId|CustomerName|MovieTitle|ShowDate|Showtime|SeatsSummary|SeatCount|TotalPrice|BookedAt"
    let private legacyCsvHeader = "TicketId,CustomerName,MovieTitle,ShowDate,Showtime,SeatsSummary,SeatCount,TotalPrice,BookedAt"

    let private normalizeShowDate (showDate: string) =
        if isNull showDate then String.Empty
        else showDate.Replace(",", "").Trim()

    let private cleanField (value: string) =
        if isNull value then String.Empty
        else value.Replace("|", " ").Replace("\r", " ").Replace("\n", " ")

    let private serializeTicket (ticket: Ticket) =
        [|
            cleanField ticket.TicketId
            cleanField ticket.CustomerName
            cleanField ticket.MovieTitle
            normalizeShowDate ticket.ShowDate
            cleanField ticket.Showtime
            cleanField ticket.SeatsSummary
            ticket.SeatCount.ToString(CultureInfo.InvariantCulture)
            ticket.TotalPrice.ToString("0.00", CultureInfo.InvariantCulture)
            cleanField ticket.BookedAt
        |]
        |> String.concat "|"

    let private parseTicketFields (parts: string[]) : Result<Ticket, string> =
        if parts.Length <> 9 then
            Error "Expected 9 fields."
        else
            match
                Int32.TryParse(parts.[6], NumberStyles.Integer, CultureInfo.InvariantCulture),
                Decimal.TryParse(parts.[7], NumberStyles.Number, CultureInfo.InvariantCulture)
            with
            | (true, count), (true, price) ->
                Ok {
                    TicketId = parts.[0]
                    CustomerName = parts.[1]
                    MovieTitle = parts.[2]
                    ShowDate = normalizeShowDate parts.[3]
                    Showtime = parts.[4]
                    SeatsSummary = parts.[5]
                    SeatCount = count
                    TotalPrice = price
                    BookedAt = parts.[8]
                }
            | _ -> Error "Seat count or total price is invalid."

    let private parsePipeRow (line: string) =
        line.Split('|') |> parseTicketFields

    let private parseLegacyCommaRow (line: string) =
        let parts = line.Split(',')
        let normalizedParts =
            match parts.Length with
            | 9 -> Some parts
            | 10 ->
                Some [|
                    parts.[0]
                    parts.[1]
                    parts.[2]
                    parts.[3] + parts.[4]
                    parts.[5]
                    parts.[6]
                    parts.[7]
                    parts.[8]
                    parts.[9]
                |]
            | _ -> None

        match normalizedParts with
        | Some fields -> parseTicketFields fields
        | None -> Error "Legacy row has an unexpected number of fields."

    let private parseRows (parser: string -> Result<Ticket, string>) (lines: string[]) =
        lines
        |> Array.skip 1
        |> Array.mapi (fun index line -> index + 2, line)
        |> Array.choose (fun (lineNumber, line) ->
            if String.IsNullOrWhiteSpace(line) then
                None
            else
                match parser line with
                | Ok ticket -> Some ticket
                | Error reason ->
                    raise (InvalidDataException(sprintf "Invalid ticket data on line %d: %s" lineNumber reason)))
        |> Array.toList

    let private backupLegacyFile () =
        let defaultBackupPath = csvFilePath + ".legacy.bak"
        let backupPath =
            if File.Exists(defaultBackupPath) then
                let timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture)
                csvFilePath + "." + timestamp + ".legacy.bak"
            else
                defaultBackupPath

        File.Copy(csvFilePath, backupPath, false)

    let initializeStorage () =
        if not (File.Exists(csvFilePath)) then
            File.WriteAllText(csvFilePath, csvHeader + Environment.NewLine, Encoding.UTF8)

    let clearAllBookings () =
        File.WriteAllText(csvFilePath, csvHeader + Environment.NewLine, Encoding.UTF8)
        File.WriteAllText(readableLogPath, String.Empty)

    /// Loads tickets and migrates legacy comma-separated rows while keeping a backup.
    let loadAllTickets () : Ticket list =
        initializeStorage ()
        let lines = File.ReadAllLines(csvFilePath)

        if lines.Length = 0 then
            File.WriteAllText(csvFilePath, csvHeader + Environment.NewLine, Encoding.UTF8)
            []
        elif lines.[0] = csvHeader then
            parseRows parsePipeRow lines
        elif lines.[0] = legacyCsvHeader then
            let tickets = parseRows parseLegacyCommaRow lines
            backupLegacyFile ()
            let migratedLines =
                Array.append
                    [| csvHeader |]
                    (tickets |> List.map serializeTicket |> List.toArray)
            File.WriteAllLines(csvFilePath, migratedLines, Encoding.UTF8)
            tickets
        else
            raise (InvalidDataException("The ticket file header is not recognized."))

    /// Saves a booking to the pipe-delimited ticket file and the readable receipt log.
    let saveTicket (ticket: Ticket) =
        initializeStorage ()
        loadAllTickets () |> ignore

        let normalizedTicket = { ticket with ShowDate = normalizeShowDate ticket.ShowDate }
        File.AppendAllText(csvFilePath, serializeTicket normalizedTicket + Environment.NewLine, Encoding.UTF8)

        let receiptLines = [
            "===================================================="
            "CAPITAL CINEMA — OFFICIAL E-TICKET"
            "----------------------------------------------------"
            sprintf "TICKET ID   : %s" normalizedTicket.TicketId
            sprintf "CUSTOMER    : %s" normalizedTicket.CustomerName
            sprintf "MOVIE       : %s" normalizedTicket.MovieTitle
            sprintf "DATE & TIME : %s  |  %s" normalizedTicket.ShowDate normalizedTicket.Showtime
            sprintf "SEATS (%d)   : %s" normalizedTicket.SeatCount normalizedTicket.SeatsSummary
            sprintf "TOTAL PAID  : %.2f EGP" normalizedTicket.TotalPrice
            sprintf "BOOKED AT   : %s" normalizedTicket.BookedAt
            "===================================================="
            ""
        ]
        File.AppendAllText(readableLogPath, String.Join(Environment.NewLine, receiptLines) + Environment.NewLine, Encoding.UTF8)

    let getStorageFilePath () = readableLogPath
