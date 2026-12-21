#r "nuget: Elmish"
#load "../Load.fsx"

open System.Threading
open Elmish
open Types
open Constants
open Scoring
open Controls
open Game
open GnuplotDisplay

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


let keyboard dispatch =
    listenKeys (Map.keys GNUPLOT_ACTION_MAP) (fun k ->
        Map.tryFind k GNUPLOT_ACTION_MAP |> Option.iter (KeyPressed >> dispatch))

let subscribe _ =
    [ ["keyboard"], keyboard ]

let gate = new ManualResetEventSlim false

let view (s: Model) _ =
    renderWithBevel <| getViewParams s      // renderWithShadow = blocos chapados
    if s.status = Quit || s.status = GameOver then gate.Set()

let initState = getInitState <| Helper.randomTetros ()
Program.mkProgram
    (fun _ -> initState, Cmd.OfAsync.perform wait initState.scoring Tick)
    updateWithCmd
    view
|> Program.withSubscription subscribe
|> Program.run

gate.Wait()



