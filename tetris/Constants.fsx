#load "Types.fsx"

open System
open Types

[<Literal>]
let COLS = 10

[<Literal>]
let ROWS = 20

// [<Literal>]
// let TICK = 800


let allTetros: Tetro list = [ L; J; S; Z; O; T; I ]

let NUM_TETROS = allTetros.Length

let INIT_TETRO_POS: Pos = COLS / 2, -2

let ACTION_MAP = 
    [ ConsoleKey.DownArrow , Action.Down
      ConsoleKey.RightArrow , Action.Right
      ConsoleKey.LeftArrow , Action.Left
      ConsoleKey.UpArrow , Action.SpinCW
      ConsoleKey.Z , Action.SpinACW
      ConsoleKey.P, Action.Pause
      ConsoleKey.Escape, Action.Quit
      ConsoleKey.Q, Action.Quit
    ] |> Map.ofList

// teclas lidas na propria janela do gnuplot (nomes de tecla do gnuplot),
// nada de stdin: o foco que a janela ganha ao abrir ja é o foco certo
let GNUPLOT_ACTION_MAP =
    [ "Left", Action.Left
      "Right", Action.Right
      "Down", Action.Down
      "Up", Action.SpinCW
      "z", Action.SpinACW
      "p", Action.Pause
      "q", Action.Quit
    ] |> Map.ofList
    
let rec private getTetrosMap () =
    let options = Text.Json.JsonSerializerOptions()
    options.PropertyNameCaseInsensitive <- true
    // __SOURCE_DIRECTORY__: o json fica ao lado deste arquivo, independente
    // de qual seja o diretorio de trabalho de quem rodou `dotnet fsi`
    let json = IO.File.ReadAllText (IO.Path.Combine(__SOURCE_DIRECTORY__, "tetro_poss_map.json"))
    Text.Json.JsonSerializer.Deserialize<Collections.Generic.Dictionary<string, int array array array>>(json, options)
    |> Seq.map (|KeyValue|)
    |> Seq.map (fun (k, v) -> parseTetro k, v)     // <- a conversão acontece aqui
    |> Map.ofSeq
    |> Map.map (fun _ v -> Array.map (fun v1 -> Array.map (fun (v2: int array) -> v2[0], v2[1]) v1) v)

and private parseTetro (s: string) : Tetro =
    match s with
    | "L" -> L | "J" -> J | "S" -> S | "Z" -> Z
    | "O" -> O | "T" -> T | "I" -> I
    | _ -> failwithf "Tetro invalido: %s" s

let TETRO_POSS_MAP : TetroMap = getTetrosMap ()


