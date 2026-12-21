#load "../Load.fsx"

open System
open Types
open Constants
open Controls
open Game
open GnuplotDisplay


let msgs (nextKey: unit -> ConsoleKey option) (tickMs: int) : Msg seq =
    seq {
        let sw = Diagnostics.Stopwatch.StartNew()
        let mutable nextTick = int64 tickMs
        while true do
            match nextKey () with
            | Some k -> yield! Map.tryFind k ACTION_MAP |> Option.map KeyPressed |> Option.toList
            | None ->
                if sw.ElapsedMilliseconds >= nextTick then
                    nextTick <- nextTick + int64 tickMs
                    yield Tick <| Helper.randomTetros ()
                else Threading.Thread.Sleep 5
    }

let nextKey () = if Console.KeyAvailable then Some (Console.ReadKey(true).Key) else None

msgs nextKey 1000
|> Seq.scan (Utils.flip update) (getInitState <| Helper.randomTetros ())
|> Seq.takeWhile (fun s -> not <| Seq.contains s.status [Quit; GameOver])
|> Seq.iter (render << getViewParams)
