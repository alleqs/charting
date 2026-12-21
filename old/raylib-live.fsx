#r "nuget: Raylib-cs, 7.0.1"

open Raylib_cs
open System.Threading

let cols, rows, cell = 10, 20, 30

// ---- estado e comportamento mutáveis: manipule tudo isso do REPL ----
let mutable grid = Array2D.zeroCreate<int> cols rows
let mutable onKey : KeyboardKey -> unit = fun _ -> ()
let mutable onTick : unit -> unit = fun () -> ()   // chamado a cada frame
let mutable running = true

let colors =
    [| Color.Black; Color.SkyBlue; Color.Yellow; Color.Purple
       Color.Green; Color.Red; Color.Blue; Color.Orange |]

let mutable draw : unit -> unit =
    fun () ->
        for i in 0 .. cols - 1 do
            for j in 0 .. rows - 1 do
                Raylib.DrawRectangle(i * cell, j * cell, cell - 1, cell - 1, colors[grid[i, j]])

// ---- loop de render em thread de fundo (todas as chamadas raylib nela) ----
let private loop () =
    Raylib.InitWindow(cols * cell, rows * cell, "Tetris fsx")
    Raylib.SetTargetFPS 60
    while running && not (Raylib.WindowShouldClose()) do
        try
            let mutable k = Raylib.GetKeyPressed()
            while k <> 0 do
                onKey (enum<KeyboardKey> k)
                k <- Raylib.GetKeyPressed()
            onTick ()
        with e -> eprintfn "erro em onKey/onTick: %s" e.Message
        Raylib.BeginDrawing()
        Raylib.ClearBackground Color.DarkGray
        (try draw () with e -> eprintfn "erro em draw: %s" e.Message)
        Raylib.EndDrawing()
    Raylib.CloseWindow()

Thread(loop, IsBackground = true).Start()
printfn "janela aberta; grid/draw/onKey/onTick sao mutaveis no REPL"
