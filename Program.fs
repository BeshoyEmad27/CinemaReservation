namespace CinemaReservation

open System
open System.Windows.Forms

module Program =
    // STAThread ensures the application runs in a Single-Threaded Apartment
    // which is required for Windows Forms UI components
    [<STAThread>]
    [<EntryPoint>]
    let main _ =
        Application.EnableVisualStyles()
        Application.SetCompatibleTextRenderingDefault(false)
        Application.Run(new MainForm())
        0
