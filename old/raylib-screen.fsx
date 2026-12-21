#r "nuget: Raylib-cs, 7.0.1"

open Raylib_cs
open System
open System.Threading

let cols, rows, cell = 12, 21, 30   // BOARD_WIDTH+2, BOARD_HEIGHT+1 do seu exemplo

// ---- a "tela": o loop de fundo apenas desenha o que estiver aqui ----
let mutable screen : Color[,] = Array2D.create cols rows Color.Black
let mutable running = true

// equivalente ao seu `cells[] = m`: monta uma matriz nova e publica
let render (poss: (int * int) list) (board: (int * int) list) =
    let m = Array2D.create cols rows Color.Black
    for (x, y) in board do
        if y >= 0 && x >= 0 && x < cols && y < rows then m[x, y] <- Color.Gray
    for (x, y) in poss do
        if y >= 0 && x >= 0 && x < cols && y < rows then m[x, y] <- Color.Red
    screen <- m

// ---- thread de fundo: só display, nenhuma lógica nem input ----
let private loop () =
    Raylib.InitWindow(cols * cell, rows * cell, "tela")
    Raylib.SetTargetFPS 60
    while running && not (Raylib.WindowShouldClose()) do
        Raylib.BeginDrawing()
        Raylib.ClearBackground Color.DarkGray
        let s = screen                       // snapshot: render pode trocar a ref
        for i in 0 .. cols - 1 do
            for j in 0 .. rows - 1 do
                Raylib.DrawRectangle(i * cell, j * cell, cell - 1, cell - 1, s[i, j])
        Raylib.EndDrawing()
    Raylib.CloseWindow()

Thread(loop, IsBackground = true).Start()

// ---- exemplo: input pelo TERMINAL (fsi), nao pela janela ----
let play () =
    let mutable x = cols / 2
    let mutable quit = false
    printfn "a/d move, q sai (foco no terminal)"
    while not quit do
        while Console.KeyAvailable do
            let k = Console.ReadKey true
            match k.Key with
            | ConsoleKey.A | ConsoleKey.LeftArrow  -> x <- max 0 (x - 1)
            | ConsoleKey.D | ConsoleKey.RightArrow -> x <- min (cols - 1) (x + 1)
            | ConsoleKey.Q | ConsoleKey.Escape     -> quit <- true
            | _ -> ()
        render [ (x, 5); (x, 6) ] [ (0, 20); (11, 20) ]
        Thread.Sleep 16
    printfn "saiu do play, posicao final x=%d" x

printfn "tela aberta; use render / play no REPL"
