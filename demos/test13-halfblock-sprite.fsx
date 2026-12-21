// Teste visual (rodar no Kitty): bevel diagonal claro/escuro usando o
// meio-bloco ▀ — cada caractere vira 2 subpixels verticais (fg pinta a
// metade de cima, bg a de baixo), dobrando a resolucao vertical. So o ▀
// basta; o ▄ seria o mesmo truque com os papeis invertidos.
// Na escala atual do TUI (bloco = 2 linhas x 4 colunas) o grid de
// subpixels do bloco fica 4x4 e a diagonal tem 4 degraus; a escala 3
// (6x6) vem junto para comparar. Precisa de truecolor (Kitty tem).
//
//   dotnet fsi demos/test13-halfblock-sprite.fsx

open System

let RESET = "\x1b[0m"

let TETRO_COLORS =   // mesmos hex do GnuplotDisplay.fsx
    [ "I", "#00FFFF"
      "O", "#FFFF00"
      "T", "#800080"
      "Z", "#00FF00"
      "S", "#FF0000"
      "J", "#3B82F6"
      "L", "#FFA500" ]

let rgb (s: string) =
    let ch i = Convert.ToInt32(s.Substring(i, 2), 16)
    ch 1, ch 3, ch 5

// mix/lighten/darken identicos ao experimento arquivado do gnuplot
let mix alpha (br, bg, bb) (fr, fg, fb) =
    let lerp b f = int (alpha * float f + (1.0 - alpha) * float b)
    lerp br fr, lerp bg fg, lerp bb fb

let lighten = mix 0.85 (255, 255, 255)
let darken  = mix 0.62 (0, 0, 0)

let fgOf (r, g, b) = $"\x1b[38;2;{r};{g};{b}m"
let bgOf (r, g, b) = $"\x1b[48;2;{r};{g};{b}m"

/// bloco de sy linhas x 2*sy colunas de ▀; subpixel (j, i) claro se i >= j
/// (triangulo claro em cima/direita — mesma orientacao do MakieObs.jl)
let block sy bevel color =
    let light, dark = lighten color, darken color
    let pix j i = if bevel && i < j then dark else light
    [ for r in 0 .. sy - 1 ->
        String.concat "" [ for c in 0 .. 2 * sy - 1 -> $"{fgOf (pix (2*r) c)}{bgOf (pix (2*r + 1) c)}▀" ] ]

/// peca montada: grade rows x cols do mesmo bloco, sem separacao
let piece sy bevel color rows cols =
    [ for _ in 1 .. rows do yield! block sy bevel color |> List.map (String.replicate cols) ]

/// imprime blocos/pecas de mesma altura lado a lado
let printRow sep (items: string list list) =
    for j in 0 .. List.head items |> List.length |> (+) -1 do
        items |> List.map (List.item j) |> String.concat sep |> fun l -> printfn $"{l}{RESET}"

let colors = TETRO_COLORS |> List.map (snd >> rgb)

printfn "flat, escala 2 (referencia — como e hoje):"
printRow " " [ for c in colors -> block 2 false c ]
printfn ""
printfn "bevel diagonal, escala 2 (4 degraus):"
printRow " " [ for c in colors -> block 2 true c ]
printfn ""
printfn "bevel diagonal, escala 3 (6 degraus):"
printRow " " [ for c in colors -> block 3 true c ]
printfn ""
printfn "pecas montadas, escala 2 — flat vs bevel (o bevel ladrilha?):"
printRow "   " [ piece 2 false (rgb "#FFFF00") 2 2; piece 2 true (rgb "#FFFF00") 2 2 ]
printfn ""
printRow "   " [ piece 2 false (rgb "#00FFFF") 1 4; piece 2 true (rgb "#00FFFF") 1 4 ]
printfn ""
printfn "pecas montadas, escala 3:"
printRow "" [ piece 3 true (rgb "#FFFF00") 2 2 ]
printfn ""
printRow "" [ piece 3 true (rgb "#00FFFF") 1 4 ]


let S = 3
let lim = 2 * S - 1
let ESC = "\x1b"
let BG_RED = 41
let FG_RED = 31
let BG_YELLOW = 43
let FG_YELLOW = 33

let str = 
    [for j in 0..2..lim -> 
        String.concat "" <| Seq.init (lim + 1) (fun i -> 
            if i + j < lim then $"{ESC}[{FG_RED}m█" 
            elif i + j = lim then $"{ESC}[{BG_YELLOW}m▀" 
            else $"{ESC}[{FG_YELLOW}m█"            
    )]
    |> String.concat "\n"


System.Console.Clear()
printf $"{ESC}[?25l" //hide cursor    
printfn "%s" str
printfn "%s" RESET