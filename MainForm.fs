namespace CinemaReservation

open System
open System.IO
open System.Drawing
open System.Drawing.Drawing2D
open System.Diagnostics
open System.Windows.Forms

/// Custom cinema armchair button with rounded backrest, armrests, and smooth hover/selection rendering
type CinemaSeatButton(rowIdx: int, colIdx: int, labelText: string, isVip: bool) as this =
    inherit Button()

    let mutable seatVisualState = 0 // 0 = Available, 1 = Selected, 2 = Reserved
    let mutable isHovered = false

    do
        this.Size <- Size(72, 62)
        this.FlatStyle <- FlatStyle.Flat
        this.FlatAppearance.BorderSize <- 0
        this.Cursor <- Cursors.Hand
        this.DoubleBuffered <- true

    member _.RowIndex = rowIdx
    member _.ColIndex = colIdx
    member _.SeatLabel = labelText

    member _.SetVisualState(state: int) =
        seatVisualState <- state
        this.Invalidate()

    override _.OnMouseEnter(e) =
        base.OnMouseEnter(e)
        isHovered <- true
        this.Invalidate()

    override _.OnMouseLeave(e) =
        base.OnMouseLeave(e)
        isHovered <- false
        this.Invalidate()

    override _.OnPaint(e: PaintEventArgs) =
        let g = e.Graphics
        g.SmoothingMode <- SmoothingMode.AntiAlias
        g.Clear(Color.FromArgb(24, 30, 44))

        let mainColor, trimColor, textColor =
            match seatVisualState with
            | 2 ->
                Color.FromArgb(185, 28, 28), Color.FromArgb(248, 113, 113), Color.White
            | 1 ->
                Color.FromArgb(245, 197, 24), Color.FromArgb(254, 240, 138), Color.FromArgb(15, 23, 42)
            | _ ->
                if isVip then
                    let baseC = if isHovered then Color.FromArgb(147, 51, 234) else Color.FromArgb(126, 34, 206)
                    baseC, Color.FromArgb(216, 180, 254), Color.White
                else
                    let baseC = if isHovered then Color.FromArgb(22, 163, 74) else Color.FromArgb(21, 128, 61)
                    baseC, Color.FromArgb(134, 239, 172), Color.White

        use bodyBrush = new SolidBrush(mainColor)
        use trimPen = new Pen(trimColor, 1.8f)
        use textBrush = new SolidBrush(textColor)

        let backRect = new Rectangle(12, 5, this.Width - 24, 30)
        use backPath = new GraphicsPath()
        let r = 8
        backPath.AddArc(backRect.X, backRect.Y, r, r, 180.0f, 90.0f)
        backPath.AddArc(backRect.Right - r, backRect.Y, r, r, 270.0f, 90.0f)
        backPath.AddArc(backRect.Right - r, backRect.Bottom - r, r, r, 0.0f, 90.0f)
        backPath.AddArc(backRect.X, backRect.Bottom - r, r, r, 90.0f, 90.0f)
        backPath.CloseFigure()
        g.FillPath(bodyBrush, backPath)
        g.DrawPath(trimPen, backPath)

        let cushionRect = new Rectangle(10, 36, this.Width - 20, 16)
        g.FillRectangle(bodyBrush, cushionRect)
        g.DrawRectangle(trimPen, cushionRect)

        g.FillRectangle(bodyBrush, new Rectangle(4, 22, 6, 32))
        g.DrawRectangle(trimPen, new Rectangle(4, 22, 6, 32))
        g.FillRectangle(bodyBrush, new Rectangle(this.Width - 10, 22, 6, 32))
        g.DrawRectangle(trimPen, new Rectangle(this.Width - 10, 22, 6, 32))

        use fntLabel = new Font("Segoe UI", 9.0f, FontStyle.Bold)
        use fntSub = new Font("Segoe UI", 6.8f, FontStyle.Bold)
        let sf = new StringFormat(Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center)
        g.DrawString(labelText, fntLabel, textBrush, RectangleF(12.0f, 6.0f, float32 (this.Width - 24), 26.0f), sf)

        let subText =
            match seatVisualState with
            | 2 -> "LOCKED"
            | 1 -> "SELECTED"
            | _ -> if isVip then "VIP" else "OPEN"
        g.DrawString(subText, fntSub, textBrush, RectangleF(10.0f, 36.0f, float32 (this.Width - 20), 16.0f), sf)


type MainForm() as this =
    inherit Form()

    let bgDark = Color.FromArgb(14, 18, 28)
    let panelDark = Color.FromArgb(24, 30, 44)
    let cardDark = Color.FromArgb(32, 40, 58)
    let accentGold = Color.FromArgb(245, 197, 24)
    let textLight = Color.FromArgb(241, 245, 249)
    let textMuted = Color.FromArgb(148, 163, 184)

    let mutable cinemaGrid : Seat[,] = Array2D.zeroCreate BookingEngine.RowsCount BookingEngine.ColsCount
    let mutable selectedSeats : Set<int * int> = Set.empty
    let seatButtons = Array2D.zeroCreate<CinemaSeatButton> BookingEngine.RowsCount BookingEngine.ColsCount

    let picPoster = new PictureBox(SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(14, 18, 28))
    let lblMovieMeta = new Label(Font = new Font("Segoe UI", 9.0f, FontStyle.Bold), ForeColor = accentGold, AutoSize = false)
    let cmbMovie = new ComboBox(Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), DropDownStyle = ComboBoxStyle.DropDownList, BackColor = cardDark, ForeColor = textLight)
    let cmbDate = new ComboBox(Font = new Font("Segoe UI", 10.0f), DropDownStyle = ComboBoxStyle.DropDownList, BackColor = cardDark, ForeColor = textLight)
    let cmbShowtime = new ComboBox(Font = new Font("Segoe UI", 10.0f), DropDownStyle = ComboBoxStyle.DropDownList, BackColor = cardDark, ForeColor = textLight)
    let txtCustomerName = new TextBox(Font = new Font("Segoe UI", 10.5f), BackColor = cardDark, ForeColor = textLight, BorderStyle = BorderStyle.FixedSingle)

    let numRow = new NumericUpDown(Minimum = 1M, Maximum = decimal BookingEngine.RowsCount, Value = 1M, Font = new Font("Segoe UI", 10.0f), BackColor = cardDark, ForeColor = textLight)
    let numCol = new NumericUpDown(Minimum = 1M, Maximum = decimal BookingEngine.ColsCount, Value = 1M, Font = new Font("Segoe UI", 10.0f), BackColor = cardDark, ForeColor = textLight)

    let lblStats = new Label(Font = new Font("Segoe UI", 10.0f, FontStyle.Bold), ForeColor = accentGold, AutoSize = true)
    let lblSelectedSummary = new Label(Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = Color.FromArgb(125, 211, 252), AutoSize = false)
    let lblTotalPrice = new Label(Font = new Font("Segoe UI", 12.0f, FontStyle.Bold), ForeColor = accentGold, AutoSize = false)
    let txtReceiptPreview = new RichTextBox(Font = new Font("Consolas", 9.0f), BackColor = Color.FromArgb(12, 15, 24), ForeColor = Color.FromArgb(167, 243, 208), ReadOnly = true, BorderStyle = BorderStyle.None)

    let getCurrentMovie () =
        let idx = max 0 cmbMovie.SelectedIndex
        BookingEngine.Movies.[idx]

    let updatePosterDisplay () =
        let movie = getCurrentMovie ()
        let movieMeta = sprintf "%s  |  %s  |  %s" movie.Genre movie.Duration movie.Rating
        let posterPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "posters", movie.PosterFile)
        let previousImage = picPoster.Image
        picPoster.Image <- null
        if previousImage <> null then previousImage.Dispose()

        let reportPosterIssue (details: string) =
            lblMovieMeta.Text <- sprintf "%s  |  Poster unavailable" movieMeta
            Trace.TraceWarning(sprintf "Could not load poster '%s': %s" posterPath details)

        if not (File.Exists(posterPath)) then
            reportPosterIssue "File not found."
        else
            try
                let image =
                    use imageStream = new MemoryStream(File.ReadAllBytes(posterPath))
                    use sourceImage = new Bitmap(imageStream)
                    new Bitmap(sourceImage)
                picPoster.Image <- image
                lblMovieMeta.Text <- movieMeta
            with
            | :? ArgumentException as ex -> reportPosterIssue ex.Message
            | :? OutOfMemoryException as ex -> reportPosterIssue ex.Message
            | :? IOException as ex -> reportPosterIssue ex.Message
            | :? UnauthorizedAccessException as ex -> reportPosterIssue ex.Message

    let refreshSeatMap () =
        for r in 0 .. BookingEngine.RowsCount - 1 do
            for c in 0 .. BookingEngine.ColsCount - 1 do
                let seat = cinemaGrid.[r, c]
                let btn = seatButtons.[r, c]
                match seat.Status with
                | Reserved _ -> btn.SetVisualState(2)
                | Available ->
                    if selectedSeats.Contains((r, c)) then
                        btn.SetVisualState(1)
                    else
                        btn.SetVisualState(0)

        let availableCount = BookingEngine.countSeats (fun s -> s.Status = Available) cinemaGrid
        let reservedCount = BookingEngine.countSeats (fun s -> match s.Status with Reserved _ -> true | _ -> false) cinemaGrid
        lblStats.Text <- sprintf "Available: %d   |   Reserved: %d   |   Selected: %d" availableCount reservedCount selectedSeats.Count

        if selectedSeats.IsEmpty then
            lblSelectedSummary.Text <- "Selected Seats: None (Click seats or use Row/Col)"
            lblTotalPrice.Text <- "Total: 0.00 EGP"
        else
            let ordered = selectedSeats |> Set.toList |> List.sort
            let labels = ordered |> List.map (fun (r, c) -> cinemaGrid.[r, c].Label) |> String.concat ", "
            let total = ordered |> List.sumBy (fun (r, c) -> cinemaGrid.[r, c].Price)
            lblSelectedSummary.Text <- sprintf "Selected (%d): %s" ordered.Length labels
            lblTotalPrice.Text <- sprintf "Total Price: %.2f EGP" total

    let reloadShowGrid () =
        selectedSeats <- Set.empty
        let movie = getCurrentMovie ()
        let showDate = if cmbDate.SelectedItem <> null then cmbDate.SelectedItem.ToString() else "Today"
        let showtime = if cmbShowtime.SelectedItem <> null then cmbShowtime.SelectedItem.ToString() else "07:30 PM"
        let allTickets = TicketStorage.loadAllTickets ()
        cinemaGrid <- BookingEngine.createCinemaGridForShow movie.Title showDate showtime allTickets
        updatePosterDisplay ()
        refreshSeatMap ()

    let toggleSeatSelection (r: int) (c: int) =
        let seat = cinemaGrid.[r, c]
        match seat.Status with
        | Reserved existingId ->
            MessageBox.Show(
                sprintf "Seat %s is already booked (Ticket ID: %s)." seat.Label existingId,
                "Seat Locked",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning) |> ignore
        | Available ->
            if selectedSeats.Contains((r, c)) then
                selectedSeats <- selectedSeats.Remove((r, c))
            else
                selectedSeats <- selectedSeats.Add((r, c))
            refreshSeatMap ()

    let handleBookButtonClick () =
        let movie = getCurrentMovie ()
        let showDate = cmbDate.SelectedItem.ToString()
        let showtime = cmbShowtime.SelectedItem.ToString()
        let customer = txtCustomerName.Text
        let coordsList = selectedSeats |> Set.toList

        match BookingEngine.bookMultipleSeats cinemaGrid coordsList customer movie.Title showDate showtime with
        | BookingSuccess ticket ->
            selectedSeats <- Set.empty
            refreshSeatMap ()
            let previewLines = [
                "✅ BOOKING CONFIRMED!"
                "----------------------------------"
                sprintf "Ticket ID : %s" ticket.TicketId
                sprintf "Customer  : %s" ticket.CustomerName
                sprintf "Movie     : %s" ticket.MovieTitle
                sprintf "Date/Time : %s @ %s" ticket.ShowDate ticket.Showtime
                sprintf "Seats (%d) : %s" ticket.SeatCount ticket.SeatsSummary
                sprintf "Total Paid: %.2f EGP" ticket.TotalPrice
            ]
            txtReceiptPreview.Text <- String.Join(Environment.NewLine, previewLines)
            txtCustomerName.Clear()
            MessageBox.Show(
                sprintf "Booking Confirmed for %s!\nSeats: %s\nTotal: %.2f EGP\nTicket ID: %s" ticket.CustomerName ticket.SeatsSummary ticket.TotalPrice ticket.TicketId,
                "Ticket Generated",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information) |> ignore

        | SeatAlreadyReserved msg ->
            MessageBox.Show(msg, "Double-Booking Prevented", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore

        | InvalidSeatSelection msg ->
            MessageBox.Show(msg, "No Seats Selected", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore

        | InvalidCustomerInput msg ->
            MessageBox.Show(msg, "Missing Name", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
            txtCustomerName.Focus() |> ignore

    let handleResetAllBookingsClick () =
        let result =
            MessageBox.Show(
                "Are you sure you want to delete all saved bookings and reset every seat across all movies, dates, and showtimes?",
                "Reset All Bookings",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning)

        if result = DialogResult.Yes then
            TicketStorage.clearAllBookings ()
            selectedSeats <- Set.empty
            txtReceiptPreview.Clear()
            reloadShowGrid ()

    do
        this.Text <- "🎬 Capital Cinema — Premium Seat Reservation System (F#)"
        this.Size <- Size(1340, 790)
        this.MinimumSize <- Size(1280, 750)
        this.StartPosition <- FormStartPosition.CenterScreen
        this.BackColor <- bgDark
        this.ForeColor <- textLight

        let headerPanel = new Panel(Dock = DockStyle.Top, Height = 64, BackColor = panelDark)
        let lblTitle = new Label(
            Text = "🎬  CAPITAL CINEMA — VIP BOOKING LOUNGE",
            Font = new Font("Segoe UI", 16.0f, FontStyle.Bold),
            ForeColor = accentGold,
            Location = Point(24, 16),
            AutoSize = true)
        lblStats.Location <- Point(860, 22)
        headerPanel.Controls.Add(lblTitle)
        headerPanel.Controls.Add(lblStats)
        this.Controls.Add(headerPanel)

        // COLUMN 1 (LEFT): Movie Poster Showcase & Show Selection
        let posterPanel = new Panel(Location = Point(20, 82), Size = Size(310, 645), BackColor = panelDark)

        let lblNowShowing = new Label(Text = "🍿 NOW SHOWING", Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = accentGold, Location = Point(18, 14), AutoSize = true)
        posterPanel.Controls.Add(lblNowShowing)

        picPoster.Location <- Point(25, 46)
        picPoster.Size <- Size(260, 365)
        posterPanel.Controls.Add(picPoster)

        lblMovieMeta.Location <- Point(18, 418)
        lblMovieMeta.Size <- Size(274, 24)
        lblMovieMeta.TextAlign <- ContentAlignment.MiddleCenter
        posterPanel.Controls.Add(lblMovieMeta)

        let addLeftLabel (text: string) (y: int) =
            let lbl = new Label(Text = text, Font = new Font("Segoe UI", 9.0f, FontStyle.Bold), ForeColor = textMuted, Location = Point(18, y), AutoSize = true)
            posterPanel.Controls.Add(lbl)

        addLeftLabel "Select Movie:" 448
        BookingEngine.Movies |> List.iter (fun m -> cmbMovie.Items.Add(box m.Title) |> ignore)
        cmbMovie.SelectedIndex <- 0
        cmbMovie.Location <- Point(18, 470)
        cmbMovie.Size <- Size(274, 28)
        cmbMovie.SelectedIndexChanged.Add(fun _ -> reloadShowGrid ())
        posterPanel.Controls.Add(cmbMovie)

        addLeftLabel "Select Date:" 510
        for d in 0 .. 4 do
            let dt = DateTime.Now.AddDays(float d).ToString("ddd dd MMM yyyy")
            cmbDate.Items.Add(box dt) |> ignore
        cmbDate.SelectedIndex <- 0
        cmbDate.Location <- Point(18, 532)
        cmbDate.Size <- Size(274, 28)
        cmbDate.SelectedIndexChanged.Add(fun _ -> reloadShowGrid ())
        posterPanel.Controls.Add(cmbDate)

        addLeftLabel "Select Showtime:" 572
        cmbShowtime.Items.AddRange([| box "03:30 PM (Matinee)"; box "07:00 PM (Prime)"; box "10:30 PM (Late Night)"; box "01:00 AM (Midnight)" |])
        cmbShowtime.SelectedIndex <- 1
        cmbShowtime.Location <- Point(18, 594)
        cmbShowtime.Size <- Size(274, 28)
        cmbShowtime.SelectedIndexChanged.Add(fun _ -> reloadShowGrid ())
        posterPanel.Controls.Add(cmbShowtime)

        this.Controls.Add(posterPanel)

        // COLUMN 2 (CENTER): Curved Cinema Screen & Armchair Grid
        let cinemaPanel = new Panel(Location = Point(346, 82), Size = Size(640, 645), BackColor = panelDark)

        let screenBanner = new Label(
            Text = "══════════════════   I M A X   L A S E R   S C R E E N   ══════════════════",
            Font = new Font("Segoe UI", 10.0f, FontStyle.Bold),
            ForeColor = bgDark,
            BackColor = accentGold,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = Point(35, 18),
            Size = Size(570, 30))
        cinemaPanel.Controls.Add(screenBanner)

        let lblHint = new Label(
            Text = "Tip: Click multiple seats directly to select/deselect them (Rows E & F are VIP Recliners)",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
            ForeColor = textMuted,
            TextAlign = ContentAlignment.MiddleCenter,
            Location = Point(35, 54),
            Size = Size(570, 20))
        cinemaPanel.Controls.Add(lblHint)

        let startX = 46
        let startY = 86
        let btnW = 68
        let btnH = 60
        let gapX = 5
        let gapY = 12

        for r in 0 .. BookingEngine.RowsCount - 1 do
            let rowLbl = new Label(
                Text = sprintf "R%d (%s)" (r + 1) (BookingEngine.rowToLetter r),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = (if r >= 4 then Color.FromArgb(216, 180, 254) else textMuted),
                Location = Point(4, startY + r * (btnH + gapY) + 20),
                Size = Size(42, 22))
            cinemaPanel.Controls.Add(rowLbl)

            for c in 0 .. BookingEngine.ColsCount - 1 do
                let label = BookingEngine.formatSeatLabel r c
                let isVip = (r >= 4)
                let btn = new CinemaSeatButton(r, c, label, isVip)
                btn.Size <- Size(btnW, btnH)
                let aisleOffset = if c >= 4 then 14 else 0
                btn.Location <- Point(startX + c * (btnW + gapX) + aisleOffset, startY + r * (btnH + gapY))

                let capturedR = r
                let capturedC = c
                btn.Click.Add(fun _ ->
                    numRow.Value <- decimal (capturedR + 1)
                    numCol.Value <- decimal (capturedC + 1)
                    toggleSeatSelection capturedR capturedC
                )

                seatButtons.[r, c] <- btn
                cinemaPanel.Controls.Add(btn)

        let addLegendItem (color: Color) (label: string) (x: int) =
            let swatch = new Panel(BackColor = color, Size = Size(16, 16), Location = Point(x, 545))
            let lbl = new Label(Text = label, ForeColor = textLight, Font = new Font("Segoe UI", 8.8f), Location = Point(x + 22, 544), AutoSize = true)
            cinemaPanel.Controls.Add(swatch)
            cinemaPanel.Controls.Add(lbl)

        addLegendItem (Color.FromArgb(21, 128, 61)) "Standard (150 EGP)" 28
        addLegendItem (Color.FromArgb(126, 34, 206)) "VIP (220 EGP)" 188
        addLegendItem accentGold "Selected" 315
        addLegendItem (Color.FromArgb(185, 28, 28)) "Reserved" 415

        let btnClearSel = new Button(
            Text = "Clear Selection",
            Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
            BackColor = cardDark,
            ForeColor = textLight,
            FlatStyle = FlatStyle.Flat,
            Location = Point(505, 538),
            Size = Size(112, 28),
            Cursor = Cursors.Hand)
        btnClearSel.FlatAppearance.BorderSize <- 0
        btnClearSel.Click.Add(fun _ ->
            selectedSeats <- Set.empty
            refreshSeatMap ()
        )
        cinemaPanel.Controls.Add(btnClearSel)

        let lblManual = new Label(Text = "Or Toggle by Row/Col:", Font = new Font("Segoe UI", 9.0f, FontStyle.Bold), ForeColor = textMuted, Location = Point(28, 592), AutoSize = true)
        cinemaPanel.Controls.Add(lblManual)

        numRow.Location <- Point(185, 589)
        numRow.Size <- Size(65, 26)
        cinemaPanel.Controls.Add(numRow)

        numCol.Location <- Point(260, 589)
        numCol.Size <- Size(65, 26)
        cinemaPanel.Controls.Add(numCol)

        let btnToggleSeat = new Button(
            Text = "+ / - Toggle Seat",
            Font = new Font("Segoe UI", 9.0f, FontStyle.Bold),
            BackColor = Color.FromArgb(37, 99, 235),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = Point(338, 587),
            Size = Size(145, 30),
            Cursor = Cursors.Hand)
        btnToggleSeat.FlatAppearance.BorderSize <- 0
        btnToggleSeat.Click.Add(fun _ ->
            toggleSeatSelection (int numRow.Value - 1) (int numCol.Value - 1)
        )
        cinemaPanel.Controls.Add(btnToggleSeat)

        this.Controls.Add(cinemaPanel)

        // COLUMN 3 (RIGHT): Customer Checkout & E-Ticket Receipt
        let checkoutPanel = new Panel(Location = Point(1002, 82), Size = Size(305, 645), BackColor = panelDark)

        let lblCheckout = new Label(Text = "🎟️ TICKET CHECKOUT", Font = new Font("Segoe UI", 12.0f, FontStyle.Bold), ForeColor = accentGold, Location = Point(18, 14), AutoSize = true)
        checkoutPanel.Controls.Add(lblCheckout)

        let lblCust = new Label(Text = "Customer Full Name:", Font = new Font("Segoe UI", 9.0f, FontStyle.Bold), ForeColor = textMuted, Location = Point(18, 52), AutoSize = true)
        checkoutPanel.Controls.Add(lblCust)

        txtCustomerName.Location <- Point(18, 74)
        txtCustomerName.Size <- Size(268, 28)
        checkoutPanel.Controls.Add(txtCustomerName)

        let summaryBox = new Panel(Location = Point(18, 118), Size = Size(268, 96), BackColor = cardDark)
        lblSelectedSummary.Location <- Point(12, 12)
        lblSelectedSummary.Size <- Size(244, 42)
        lblTotalPrice.Location <- Point(12, 58)
        lblTotalPrice.Size <- Size(244, 28)
        summaryBox.Controls.Add(lblSelectedSummary)
        summaryBox.Controls.Add(lblTotalPrice)
        checkoutPanel.Controls.Add(summaryBox)

        let btnConfirm = new Button(
            Text = "CONFIRM & BOOK SEATS",
            Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
            BackColor = accentGold,
            ForeColor = bgDark,
            FlatStyle = FlatStyle.Flat,
            Location = Point(18, 230),
            Size = Size(268, 46),
            Cursor = Cursors.Hand)
        btnConfirm.FlatAppearance.BorderSize <- 0
        btnConfirm.Click.Add(fun _ -> handleBookButtonClick ())
        checkoutPanel.Controls.Add(btnConfirm)

        let btnOpenReceipts = new Button(
            Text = "📄 Open All Saved Tickets",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = cardDark,
            ForeColor = textLight,
            FlatStyle = FlatStyle.Flat,
            Location = Point(18, 286),
            Size = Size(268, 36),
            Cursor = Cursors.Hand)
        btnOpenReceipts.FlatAppearance.BorderSize <- 0
        btnOpenReceipts.Click.Add(fun _ ->
            TicketStorage.initializeStorage ()
            let path = TicketStorage.getStorageFilePath ()
            if File.Exists(path) then
                Process.Start(new ProcessStartInfo(path, UseShellExecute = true)) |> ignore
        )
        checkoutPanel.Controls.Add(btnOpenReceipts)

        let btnResetAll = new Button(
            Text = "🗑️ Reset All Bookings",
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
            BackColor = Color.FromArgb(153, 27, 27),
            ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat,
            Location = Point(18, 332),
            Size = Size(268, 36),
            Cursor = Cursors.Hand)
        btnResetAll.FlatAppearance.BorderSize <- 0
        btnResetAll.Click.Add(fun _ -> handleResetAllBookingsClick ())
        checkoutPanel.Controls.Add(btnResetAll)

        let lblReceiptHdr = new Label(Text = "Latest Generated E-Ticket:", Font = new Font("Segoe UI", 9.0f, FontStyle.Bold), ForeColor = textMuted, Location = Point(18, 378), AutoSize = true)
        checkoutPanel.Controls.Add(lblReceiptHdr)

        txtReceiptPreview.Location <- Point(18, 402)
        txtReceiptPreview.Size <- Size(268, 222)
        txtReceiptPreview.Text <- "1. Choose Movie, Date & Showtime.\n2. Click one or multiple seats.\n3. Enter Customer Name & Confirm."
        checkoutPanel.Controls.Add(txtReceiptPreview)

        this.Controls.Add(checkoutPanel)

        reloadShowGrid ()
