[<RequireQualifiedAccessAttribute>]
module TUI
#load "../tetris/Utils.fsx"
#load "../tetris/Constants.fsx"
#load "../tetris/Helper.fsx"

open System
open Types
open Constants

// Truecolor (\x1b[38;2;R;G;Bm) em vez do 256-cores: a cor precisa vir como
// hex para que lighten/darken possam fatiar o RGB do bevel. Mesmos hex do
// GnuplotDisplay, de proposito — as duas views mostram o mesmo jogo.
let private COLOR_MAP =
    [ I, "#00FFFF"
      O, "#FFFF00"
      T, "#800080"
      Z, "#00FF00"
      S, "#FF0000"
      J, "#3B82F6"
      L, "#FFA500"
    ] |> Map.ofSeq

let private BG_COLOR = "#1C1C1C"        // celula vazia do tabuleiro
let private WALL_COLOR = "#444444"
let private RESET_COLOR = "\x1b[0m"

let private rgb (hex: string) i = Convert.ToInt32(hex.Substring(i, 2), 16)
let private esc code hex = $"\x1b[{code};2;{rgb hex 1};{rgb hex 3};{rgb hex 5}m"
let private fgOf = esc 38
let private bgOf = esc 48

// O ANSI nao tem RGBA, mas alpha sobre um fundo constante e' um lerp: da
// para pre-misturar a cor e chegar no mesmo resultado visual. Mesma funcao
// (e mesmos fatores do MakieObs.jl) do experimento arquivado no gnuplot.
let private mix (alpha: float) (bg: string) (fg: string) =
    let lerp i = int (alpha * float (rgb fg i) + (1.0 - alpha) * float (rgb bg i))
    sprintf "#%02X%02X%02X" (lerp 1) (lerp 3) (lerp 5)

let private lighten = mix 0.85 "#FFFFFF"
let private darken = mix 0.62 "#000000"

let private hideCursor () = printf "\x1b[?25l"
let private showCursor () = printf "\x1b[?25h"
let private goHome () = printf "\x1b[H"
let private enterAltScreen () = printf "\x1b[?1049h"
let private leaveAltScreen () = printf "\x1b[?1049l"

let private S = 3
let private SY = S
let private SX = 2 * SY

let private colorFrom = function | Wall -> WALL_COLOR | Piece t | Shadow t -> COLOR_MAP[t]

// O bg explicito nao e' redundante: o '░' e' vazado, e sem ele a sombra
// ditheriza contra o bg que sobrou da celula anterior da linha.
let private flatSprite hex ch = Array2D.create SY SX $"{fgOf hex}{bgOf BG_COLOR}{ch}"

// Meio-bloco: o glyph ▀ pinta a metade de cima da celula com a cor de
// frente e a de baixo com a de fundo — cada caractere vira 2 subpixels
// verticais. Como SX = 2*SY, o grid de subpixels do bloco fica quadrado
// ((2*SY) x SX) e a diagonal sai em 45 graus: e' o mesmo sprite bicolor do
// experimento arquivado no GnuplotDisplay (claro se i >= j, triangulo claro
// em cima/a direita), so que com 2*SY degraus em vez dos 16 de la. Para
// inverter a diagonal (claro embaixo/a direita), trocar por `i + j >= SX-1`.
// NAO e' o default: com 4 (S=2) ou 6 (S=3) degraus a serrilha cansa a vista
// — 16 degraus e' o minimo aceitavel, e no terminal isso exigiria S=8, ou
// seja, um tabuleiro de 192 x 168 celulas. Fica como opt-in
// (renderWithBevel) ate existir uma view com rendering proprio.
let private bevelSprite hex =
    let light, dark = lighten hex, darken hex
    let sub j i = if i >= j then light else dark        // j = linha de subpixel
    Array2D.init SY SX (fun y x -> $"{fgOf (sub (2 * y) x)}{bgOf (sub (2 * y + 1) x)}▀")

// A sombra e' sempre chapada (o '░' ja e' o efeito); o bevel so vale para
// parede e peca, e o glyph nesse caso e' irrelevante — o bloco bicolor e'
// feito de ▀ por construcao. Um memoize por modo: a chave do Utils.memoize
// e' o par (cell, char) e nao distinguiria os dois.
let private slowGetSprite bevel cell ch =
    match cell with
    | Shadow t -> flatSprite COLOR_MAP[t] ch
    | _ when bevel -> bevelSprite (colorFrom cell)
    | _ -> flatSprite (colorFrom cell) ch

let private getFlatSprite = Utils.memoize (slowGetSprite false)
let private getBevelSprite = Utils.memoize (slowGetSprite true)

// init/shutdown: uma vez antes/depois do loop de render. O alt screen
// preserva o terminal do usuario; o render por frame so reposiciona o
// cursor no home e sobrescreve — nada de Clear, nada de mexer em cursor.

let init =
    enterAltScreen >> hideCursor 

let shutdown =
    leaveAltScreen >> showCursor

let private renderWith getSprite ({ board = board; shadowMap = shadowMap; pieceMap = pieceMap }: ViewParams) =

    let m = Array2D.create ((ROWS + 1) * SY) ((COLS + 2) * SX) $"{fgOf BG_COLOR}{bgOf BG_COLOR}█"

    [ board, '█'; shadowMap, '░'; pieceMap, '█' ]           // z-order explícita
    |> List.iter (fun (layer, ch) ->
        layer |> Map.iter (fun (x, y) cell ->
            m[y*SY .. y*SY + SY - 1, x*SX .. x*SX + SX - 1] <- getSprite cell ch))

    goHome ()

    // RESET no fim do frame: senao o bg da ultima celula vaza para o que o
    // terminal imprimir depois (o resumo pos-shutdown, o prompt)
    [ for j in 0 .. Array2D.length1 m - 1 ->
        String.concat "" m[j, *]]
    |> String.concat "\n"
    |> fun frame -> printf $"{frame}{RESET_COLOR}"

let renderWithShadow = renderWith getFlatSprite      // default
let renderWithBevel = renderWith getBevelSprite      // ver bevelSprite
