#r "nuget: FSharp.Control.AsyncSeq"
#load "../Load.fsx"

open System
open System.Threading.Tasks
open FSharp.Control
open Types
open Constants
open Controls
open Game
open GnuplotDisplay


// fonte 1: gravidade
let ticks = AsyncSeq.intervalMs 1000 |> AsyncSeq.map (fun _ -> Tick <| Helper.randomTetros ())

// fonte 2: teclado — ReadKey bloqueante embrulhado numa Task
let keys =
    AsyncSeq.unfoldAsync
        (fun () -> async {
            let! k = Async.AwaitTask <| Task.Run(fun _ -> Console.ReadKey(true).Key)
            return Some (k, ()) })
        ()
    |> AsyncSeq.choose (fun k -> Map.tryFind k ACTION_MAP |> Option.map KeyPressed)

// o loop: merge -> scan -> takeWhile -> iter
AsyncSeq.merge ticks keys
|> AsyncSeq.scan (Utils.flip update) (getInitState <| Helper.randomTetros ())
|> AsyncSeq.takeWhile (fun s -> not <| Seq.contains s.status [Quit; GameOver])
|> AsyncSeq.iter (render << getViewParams)
|> Async.RunSynchronously
