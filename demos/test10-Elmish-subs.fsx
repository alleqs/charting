#r "nuget: Elmish"
#load "../Load.fsx"

open System
open System.Threading
open Elmish
open Types
open Constants
open Controls
open Game
open GnuplotDisplay

let timer onTick dispatch =
    async {
        while true do
            do! Async.Sleep 1000
            dispatch <| onTick (Helper.randomTetros ())
    } |> Async.StartImmediate
    { new IDisposable with member _.Dispose() = () }

// o bug original era um `while true` SINCRONO que nunca devolvia o
// IDisposable, travando o Elmish para sempre ao tentar "iniciar" esta
// subscricao. Correcao: Async.Start + CancellationTokenSource, devolvendo
// o IDisposable na hora; Dispose() cancela o loop de fundo.
// let keyboard (nextKey: unit -> ConsoleKey option) onMsg dispatch =
//     let cts = new CancellationTokenSource()
//     Async.Start(
//         async {
//             while not cts.IsCancellationRequested do
//                 match nextKey () with
//                 | Some k -> Map.tryFind k ACTION_MAP |> Option.iter (onMsg >> dispatch)
//                 | None -> do! Async.Sleep 5
//         },
//         cts.Token)
//     { new IDisposable with member _.Dispose() = cts.Cancel() }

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
    Sub.batch [
        [ ["timer"], timer Tick ]
        [ ["keyboard"], keyboard nextKey KeyPressed ]
    ]

// "segurador" do processo que NAO compete por stdin com o `keyboard` acima
// (um Console.ReadKey aqui roubaria a primeira tecla digitada pelo
// jogador, terminando o script no primeiro input). So libera quando o
// jogo de fato termina.
let gate = new ManualResetEventSlim false

let view (s: Model) _ =
    render <| getViewParams s
    if s.status = Quit || s.status = GameOver then gate.Set()

Program.mkProgram
    (fun _ -> getInitState <| Helper.randomTetros (), Cmd.none)
    (fun m s -> update m s, Cmd.none)
    view
|> Program.withSubscription subscribe
|> Program.run

gate.Wait()
