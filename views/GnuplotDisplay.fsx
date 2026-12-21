#load "../tetris/Constants.fsx"
// Display puro via gnuplot: nenhum NuGet, só o processo `gnuplot` (sudo apt install gnuplot-qt)
open System
open System.Threading
open System.Diagnostics
open Constants
open Types

let COLOR_MAP = 
    [ I, "#00FFFF"
      O, "#FFFF00"
      T, "#800080"
      Z, "#00FF00"
      S, "#FF0000"
      J, "#3B82F6"
      L, "#FFA500"
    ] |> Map.ofSeq

let gp =
    ProcessStartInfo("gnuplot",
    RedirectStandardInput = true,
    RedirectStandardOutput = true,
    UseShellExecute = false)
    |> Process.Start

let send (s: string) =
    gp.StandardInput.WriteLine s
    gp.StandardInput.Flush()

/// Envia a matriz de indices de paleta como BINARIO, nao como o texto do
/// `plot '-' matrix`. Motivo, medido a S=16 (ver EXPERIMENTO ARQUIVADO
/// abaixo): em ASCII sao 159 KB e 82 ms/frame, porque o gnuplot reparseia
/// 64 mil inteiros decimais; em binario, 64 KB e 3,6 ms — 23x. O custo
/// nunca esteve do nosso lado (serializar custava ~1 ms), estava no parse
/// do consumidor.
/// Detalhes que precisaram de verificacao (renderizando ASCII e binario
/// para PNG e comparando: saida byte a byte identica):
///  - SEM `flipy`. Os bytes vao row-major com y=0 na primeira linha, que e'
///    o mesmo que o `matrix` textual faz; com `flipy` a imagem inverte.
///  - `send` da Flush no StreamWriter, entao escrever no BaseStream logo
///    depois nao ultrapassa o cabecalho preso em buffer.
let private sendMatrix (m: byte[,]) =
    let h, w = Array2D.length1 m, Array2D.length2 m
    send $"plot '-' binary array=({w},{h}) format='%%uchar' with image"
    let raw = Array.zeroCreate<byte> (h * w)
    Buffer.BlockCopy(m, 0, raw, 0, raw.Length)   // Array2D e' row-major contiguo
    let s = gp.StandardInput.BaseStream
    s.Write(raw, 0, raw.Length)
    s.Flush()

/// Teclas pressionadas na propria janela do gnuplot: `bind` faz o gnuplot
/// executar um `print "KEY <nome>"` a cada tecla, que sai pelo stdout dele
/// e é lido aqui. `keys` usa os nomes do gnuplot ("Left", "Down", "space",
/// "z"...). A assinatura (callback -> IDisposable) é a mesma de uma
/// subscrição Elmish de propósito, mas serve igual a agentes/AsyncSeq.
let listenKeys (keys: string seq) (onKey: string -> unit) : IDisposable =
    send "set print '-'"   // print do gnuplot vai para o stdout do processo
    for k in keys do
        send $"bind all \"{k}\" \"print \\\"KEY {k}\\\"\""
    let cts = new CancellationTokenSource()
    let rec loop () = async {
        let! line = gp.StandardOutput.ReadLineAsync() |> Async.AwaitTask
        match line with
        | null -> ()   // gnuplot encerrou
        | line ->
            if line.StartsWith "KEY " then onKey (line.Substring 4)
            return! loop ()
    }
    Async.Start(loop (), cts.Token)
    { new IDisposable with member _.Dispose() = cts.Cancel() }

// indices na paleta: 0 = fundo, 1 = parede, 2.. = tetrominos (ordem de
// COLOR_MAP), 2+N.. = sombras (projecao de queda), mesma ordem
let private BG_COLOR = "#101010"
// hex, nao o nome 'gray': lighten/darken fatiam o RGB com Substring, entao
// um colorname quebraria o mix. #BEBEBE e' exatamente a 'gray' do gnuplot
// (show colornames), logo o modo chapado nao muda de aparencia.
let private WALL_COLOR = "#BEBEBE"

// Map.toList itera em ordem de chave (ordem dos casos da union), estavel
// entre tetroIdx e palette por derivarem da mesma lista
let private tetroColors = Map.toList COLOR_MAP
let private numTetros = List.length tetroColors

// byte, nao int: a matriz vai crua para o gnuplot como '%uchar' (ver sendMatrix).
// Cabe folgado — o maior indice e' 2*numTetros+1 = 15.
let private tetroIdx: Map<Tetro, byte> =
    tetroColors |> List.mapi (fun i (t, _) -> t, byte (i + 2)) |> Map.ofList

let private shadowIdx: Map<Tetro, byte> =
    tetroColors |> List.mapi (fun i (t, _) -> t, byte (i + 2 + numTetros)) |> Map.ofList

let private cellIdx = function
    | Wall -> 1uy
    | Piece t -> tetroIdx[t]
    | Shadow t -> shadowIdx[t]

// A paleta do `with image` é RGB puro — alpha em '#AARRGGBB' é ignorado
// (testado no 5.4). Como a sombra só aparece sobre o fundo, que é fixo,
// pré-misturar aqui dá o mesmo resultado visual que alpha de verdade.
let private mix (alpha: float) (bg: string) (fg: string) =
    let ch (s: string) i = System.Convert.ToInt32(s.Substring(i, 2), 16)
    let lerp i = int (alpha * float (ch fg i) + (1.0 - alpha) * float (ch bg i))
    sprintf "#%02X%02X%02X" (lerp 1) (lerp 3) (lerp 5)

let private lighten = mix 0.85 "#FFFFFF"   // fatores do MakieObs.jl
let private darken = mix 0.62 "#000000"

// Indices do bevel ficam ACIMA dos chapados (0..2N+1), nunca colidindo com
// eles. Assim uma unica paleta serve aos dois modos e trocar de render nao
// exige reenviar palette/cbrange — o que importa porque eles sao mandados
// uma vez so, na configuracao da janela.
let private lightWallIdx = 2 + 2 * numTetros            // 16
let private darkWallIdx = lightWallIdx + 1              // 17
let private lightIdx i = lightWallIdx + 2 + i           // 18..24
let private darkIdx i = lightIdx numTetros + i          // 25..31
let private MAX_IDX = darkIdx (numTetros - 1)           // 31

let private palette =
    [ $"0 '{BG_COLOR}'"
      $"1 '{WALL_COLOR}'"
      yield! tetroColors |> List.mapi (fun i (_, color) -> $"{i + 2} '{color}'")
      yield! tetroColors
             |> List.mapi (fun i (_, color) -> $"{i + 2 + numTetros} '{mix 0.25 BG_COLOR color}'")
      // pares claro/escuro do bevel
      $"{lightWallIdx} '{lighten WALL_COLOR}'"
      $"{darkWallIdx} '{darken WALL_COLOR}'"
      yield! tetroColors |> List.mapi (fun i (_, color) -> $"{lightIdx i} '{lighten color}'")
      yield! tetroColors |> List.mapi (fun i (_, color) -> $"{darkIdx i} '{darken color}'") ]
    |> String.concat ", "

// configuração da janela, uma vez; a faixa de baixo (bmargin) fica fora
// do plot e recebe as 2 linhas de texto (level/next e score/status)
send "set term qt size 360,700 title 'Tetris' font 'Sans,10' noraise"
send "unset key; unset colorbox; unset tics; unset border"
// o term qt 5.4 nao tem opcao 'background'; retangulo 'behind' cobre o canvas
send $"set object 1 rectangle from screen 0,0 to screen 1,1 behind fc rgb '{BG_COLOR}' fillstyle solid noborder"
send "set lmargin at screen 0; set rmargin at screen 1"
send "set tmargin at screen 1; set bmargin at screen 0.1"
send $"set palette defined ({palette})"
send $"set cbrange [0:{MAX_IDX}]"   // cobre os indices chapados E os do bevel
send "set yrange [*:*] reverse"   // y = 0 no topo, como no Tetris

// ---------------------------------------------------------------------
// SPRITES BICOLORES COM DIVISAO DIAGONAL (estilo MakieObs.jl do Tetris em
// Julia). Ficou arquivado por muito tempo porque a S=16 o frame custava
// ~38ms e o auto-repeat de teclado (~30/s) enfileirava frames no pipe: o
// display atrasava e a peca seguinte "nascia em queda livre".
// DESARQUIVADO: o custo nunca foi nosso (montar a matriz custa ~1ms) —
// era o gnuplot reparseando 64 mil inteiros DECIMAIS. Com o envio binario
// (ver sendMatrix) o mesmo frame a S=16 caiu de 89,8ms para 11,5ms
// (medido com pngcairo, ja incluindo rasterizacao real): 86 fps, folga
// suficiente para o auto-repeat. Nao precisou de Eto.Forms.
[<Literal>]
let private S = 16   // pixels por celula; a diagonal do sprite tem S degraus

let private sprite light dark =
    Array2D.init S S (fun j i -> if i >= j then light else dark)

// dominio fechado: eager, sem cache
let private SPRITES: Map<Cell, byte[,]> =
    [ yield Wall, sprite (byte lightWallIdx) (byte darkWallIdx)
      yield! tetroColors
             |> List.mapi (fun i (t, _) -> Piece t, sprite (byte (lightIdx i)) (byte (darkIdx i))) ]
    |> Map.ofList

// sombra continua chapada: o bevel so faz sentido em bloco solido
let private SHADOW_SPRITES: Map<Tetro, byte[,]> =
    tetroColors |> List.mapi (fun i (t, _) -> t, Array2D.create S S (byte (i + 2 + numTetros))) |> Map.ofList

let private stamp (m: byte[,]) (spr: byte[,]) ((x, y): Pos) =
    m[y*S .. y*S + S - 1, x*S .. x*S + S - 1] <- spr
// ---------------------------------------------------------------------

// labels com tag fixa sao substituidos a cada frame, nao acumulam
let private sendLabels ({ nextTetro = nextTetro; status = status
                          level = level; score = score }: ViewParams) =
    send $"set label 1 'Level: {level}' at screen 0.03, 0.065 left front tc rgb 'white'"
    send $"set label 2 'Next: {nextTetro}' at screen 0.97, 0.065 right front tc rgb '{COLOR_MAP[nextTetro]}'"
    send $"set label 3 'Score: %g{score}' at screen 0.03, 0.025 left front tc rgb 'white'"
    send $"set label 4 '{status}' at screen 0.97, 0.025 right front tc rgb 'white'"

// publica o estado: camadas pintadas em z-order (board -> sombra -> peça,
// a peça vence onde sobrepõe a sombra); a cor sai da própria Cell, que
// distingue Piece de Shadow — o tetro em queda não precisa vir à parte
let renderWithShadow ({ board = board; shadowMap = shadowMap; pieceMap = pieceMap } as vp: ViewParams) =
    let m = Array2D.zeroCreate (ROWS + 1) (COLS + 2)
    board::shadowMap::pieceMap::[]
    |> List.iter (Map.iter (fun (x, y) cell -> m[y, x] <- cellIdx cell))
    sendLabels vp
    sendMatrix m

/// Mesmo estado, mas cada celula vira um sprite S x S com divisao diagonal
/// (triangulo claro em cima/a direita). Mesma z-order do renderWithShadow.
let renderWithBevel ({ board = board; shadowMap = shadowMap; pieceMap = pieceMap } as vp: ViewParams) =
    let m = Array2D.zeroCreate ((ROWS + 1) * S) ((COLS + 2) * S)
    board |> Map.iter (fun pos cell -> stamp m SPRITES[cell] pos)
    shadowMap |> Map.iter (fun pos cell ->
        match cell with Shadow t -> stamp m SHADOW_SPRITES[t] pos | _ -> ())
    pieceMap |> Map.iter (fun pos cell -> stamp m SPRITES[cell] pos)
    sendLabels vp
    sendMatrix m

let render viewParams =
    renderWithShadow {viewParams with shadowMap=Map.empty}

let closeDisplay () =
    send "exit"
    gp.WaitForExit 2000 |> ignore



