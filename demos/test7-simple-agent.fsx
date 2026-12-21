#load "../Load.fsx"

open System
open Agents
open Types
open Constants
open Controls
open Game
open GnuplotDisplay


let readKeyboard () = Console.ReadKey true |> _.Key

let getDispachers (update: Msg -> Model -> Model) (initState: Model) =
    let agent = getSyncAgent update initState id
    {|
        keyPressedHandler = fun k -> agent.PostAndAsyncReply (fun rc -> SyncMsg (KeyPressed k, rc))
        tickHandler = fun tetros -> agent.PostAndAsyncReply (fun rc -> SyncMsg (Tick tetros, rc))
        fetchState = fun () -> agent.PostAndAsyncReply SyncFetchState
    |}


let resp = getDispachers update (getInitState <| Helper.randomTetros ())
let handleKeyPressed = resp.keyPressedHandler
let handleTick = resp.tickHandler
let fetchState = resp.fetchState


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
