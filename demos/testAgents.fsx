#load "../Load.fsx"

open System
open SafeAgent
open Types
open Constants
open Controls
open Game
open GnuplotDisplay


let readKeyboard () = Console.ReadKey true |> _.Key

// envelope so do agente: Msg continua sendo so o protocolo do jogo.
// Peek existe porque nem toda leitura de estado deve avancar o jogo
// (equivalente ao antigo SyncFetchState).
type GameCall =
    | Advance of Msg
    | Peek

let agent =
    Basic(
        (fun () model -> model),   // este jogo nao usa cast; so Call
        (fun call model ->
            match call with
            | Advance msg -> let model' = update msg model in model', model'
            | Peek -> model, model),
        getInitState <| Helper.randomTetros ())

let handleKeyPressed key = (agent.Call << Advance << KeyPressed) key
let handleTick tetros = agent.Call <| Advance (Tick tetros)
let fetchState () = agent.Call Peek


let rec timeLoop () =
    async {
        do! Async.Sleep 1000
        let! state = handleTick <| Helper.randomTetros ()
        render <| getViewParams state
        if state.status <> GameOver then
            return! timeLoop ()
    }

Async.StartImmediate <| timeLoop ()

let rec keyboardLoop () =
    async {
        let key = readKeyboard ()
        if Map.containsKey key ACTION_MAP then
            let! state = handleKeyPressed ACTION_MAP[key]
            if state.status = Running then
                render <| getViewParams state
                return! keyboardLoop ()
            elif state.status = Paused then
                return! keyboardLoop ()
            else
                return GameOver
        else
            return! keyboardLoop ()
    }

let status = Async.RunSynchronously <| keyboardLoop ()

printfn $"{status}"
