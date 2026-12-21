#r "nuget: Elmish"
#load "../Load.fsx"

open System
open System.Threading
open Elmish
open Types
open Constants
open Scoring
open Controls
open Game
// open SvgKittyDisplay

let wait (scoring: Scoring) = 
    async { 
        do! Async.Sleep (period scoring)
        return Helper.randomTetros ()
    }

let updateWithCmd (msg: Msg) (state: Model) =
    match msg with
    | Tick tetros ->
        update (Tick tetros) state, Cmd.OfAsync.perform wait state.scoring Tick
    | msg -> update msg state, Cmd.none


let keyboard (nextKey: unit -> ConsoleKey option) onKeyPressed dispatch =
    async {
        while true do
            match nextKey () with
            | Some k -> Map.tryFind k ACTION_MAP |> Option.iter (onKeyPressed >> dispatch)
            | None -> do! Async.Sleep 5
    } |> Async.StartImmediate
    { new IDisposable with member _.Dispose() = () }  

let nextKey () = if Console.KeyAvailable then Some <| Console.ReadKey(true).Key else None

let subscribe _ =
    [ (["keyboard"], keyboard nextKey KeyPressed) ]

let gate = new ManualResetEventSlim false
let mutable finalState = None

let view (s: Model) _ =
    SvgKittyDisplay.render <| getViewParams s
    if s.status = Quit || s.status = GameOver then
        finalState <- Some s
        gate.Set()

TUI.init()

let initState = getInitState <| Helper.randomTetros ()
Program.mkProgram
    (fun _ -> initState, Cmd.OfAsync.perform wait initState.scoring Tick)
    updateWithCmd
    view
|> Program.withSubscription subscribe
|> Program.run

gate.Wait()
TUI.shutdown ()   // sai do alt screen — o frame final some, dai o resumo abaixo
finalState |> Option.iter (fun s ->
    printfn "%A — Score: %d, Level: %d" s.status s.scoring.score (Helper.getLevel s.scoring.clears))


