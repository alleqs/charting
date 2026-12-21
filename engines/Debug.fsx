open System.Threading

// "breakpoint" para fsi: pausa so a thread que chama, o prompt continua livre
// para inspecionar `probe` e depois liberar com `resumeHere ()`.
let mutable probe : obj = null
let private gate = new SemaphoreSlim(0)

let breakHere (locals: 'a) =
    probe <- box locals
    gate.Wait()

let resumeHere () = gate.Release() |> ignore
