#r "nuget: Magick.NET-Q8-AnyCPU, 14.6.0"
#load "../tetris/Constants.fsx"
#load "../tetris/Helper.fsx"

open ImageMagick
open System
open System.Text
open Types
open Constants

let private W = 360
let H = W * 22 / 12

[<Literal>]
let private CHUNK_SIZE = 4096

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

let private goHome () = printf "\x1b[H"

let private rasterize (svg: string): byte array =
    // BackgroundColor = Transparent: preserva o canal alpha real no PNG (testado —
    // sem isso o Magick.NET achata para opaco). Nao muda o visual atual porque o
    // board pinta seu proprio fundo solido por baixo, mas e' o correto para RGBA.
    let settings = MagickReadSettings(Format = MagickFormat.Svg, BackgroundColor = MagickColors.Transparent)
    use img = new MagickImage(Encoding.UTF8.GetBytes svg, settings)
    img.ToByteArray MagickFormat.Png
let private colorFrom = function | Wall -> WALL_COLOR | Piece t | Shadow t -> COLOR_MAP[t]
// RGBA de verdade via fill-opacity, e nao hex de 8 digitos: SVG/librsvg nao
// entende "#RRGGBBAA" (e' sintaxe CSS Color 4, nao SVG) — "#00FFFF20" virava
// "#FFFF20" opaco, testado. fill-opacity e' o mecanismo real de alpha do SVG,
// e librsvg faz o blend de verdade: nao precisa do truque `mix`/lerp manual
// que TUI.fsx e GnuplotDisplay.fsx usam por nao terem alpha nativo.
let private opacityFrom = function | Shadow _ -> "0.25" | _ -> "1"


let private display svg = 
    let b64 = svg |> rasterize |> Convert.ToBase64String
    let b64Length = b64.Length
    // Keys do protocolo grafico do kitty, e por que cada uma importa no loop do jogo:
    //   a=T   transmite e exibe numa tacada so (a=t minusculo apenas armazena, nao desenha)
    //   f=100 payload em PNG
    //   i=1   id FIXO da imagem: retransmitir com um id que ja existe apaga a imagem
    //         anterior E todas as placements dela antes de carregar a nova. E' isso que
    //         impede o frame N+1 de empilhar em cima do N. Sem i=, cada frame vira uma
    //         imagem nova e o kitty acumula ate a cota de armazenamento.
    //   p=1   id da placement: o mesmo par (i, p) faz a segunda substituir a primeira.
    //         Com o i=1 fixo ja e' redundante (a retransmissao limpa as placements), mas
    //         deixa a intencao explicita e protege o dia em que o frame for transmitido
    //         uma vez (a=t) e so reexibido (a=p) — ai a limpeza nao acontece sozinha.
    //   q=2   silencio. A resposta do terminal so passa a existir porque demos i=; ela
    //         voltaria pelo stdin e brigaria com a leitura de teclado (ver CLAUDE.md,
    //         regra do leitor unico de stdin). q=1 cala so o OK, q=2 cala tambem os erros.
    //   m     chunking: 1 = tem mais vindo, 0 = ultimo. Chunks 2..n so aceitam m e q.
    // p e q existem desde a 0.19.3, C desde a 0.20.0 — o kitty daqui e' 0.21.2, tudo ok.
    // C=1 (nao usado) suprimiria o movimento do cursor; dispensavel se o loop reposicionar
    // no home ("\x1b[H") antes de cada frame, como ja faz o views/TUI.fsx.
    let head i = if i = 0 then "a=T,f=100,i=1,p=1," else ""
    let more i = if (i + 1) * CHUNK_SIZE < b64Length then 1 else 0

    b64
    |> Seq.chunkBySize CHUNK_SIZE
    |> Seq.iteri (fun i c -> printf $"\x1b_G{head i}q=2,m={more i};{String c}\x1b\\")


let render ({ board = board; shadowMap = shadowMap; pieceMap = pieceMap }: ViewParams) = 
    let rects = 
        board::shadowMap::pieceMap::[] 
        |> List.map (
            Map.filter (fun _ -> function | Wall -> false |_ -> true)
            >> Map.map (fun (x, y) cell ->
                $"<rect x='{x}' y='{y}' width='1' height='1' fill='{colorFrom cell}' fill-opacity='{opacityFrom cell}'/>")
            >> Map.values)
        |> Seq.concat 
        |> String.concat ""

    goHome ()
    
    $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {COLS + 2} {ROWS + 2}" width="{W}" height="{H}">
        <defs>
            <!-- Patterns de gerador vem em coordenadas de PIXEL (tile de 40 = 40px numa
                 pagina 800x600). Aqui a unidade de usuario e' a CELULA do tabuleiro
                 (viewBox {COLS+2} x {ROWS+2}), entao "width=40" com patternUnits=
                 userSpaceOnUse pedia um tile de 40 CELULAS — 3x o tabuleiro inteiro, e
                 o scale(2) dobrava para 80. Dai so aparecer um naco de um unico tile.
                 O viewBox no proprio <pattern> resolve: mapeia o desenho 40x40 para o
                 tile declarado em width/height, que vao em unidades do SVG externo —
                 1 = uma celula. Trocar esse 1 muda a densidade do motivo.
                 (viewBox so vale em elemento que estabelece viewport: svg, pattern,
                 symbol, marker, image, view. Num <g> e' ignorado em silencio.) -->
            <pattern id="a" viewBox="0 0 40 40" width="1" height="1" patternUnits="userSpaceOnUse">
                <rect width="40" height="40" fill="#2b2b31"/>
                <path fill="#ecc94b" d="M20 0 0 10v10l20-10zm0 10v10l20 10V20z"/>
                <path fill="#f44034" d="M20-10V0l20 10V0zm0 30L0 30v10l20-10zm0 10v10l20 10V40z"/>
            </pattern>
        </defs>
        <rect x="0" y="0" width="{COLS + 2}" height="{ROWS + 2}" fill="url(#a)"/>
        <g transform="translate(0, 1)">
            <rect x="1" y="0" width="{COLS}" height="{ROWS}" fill="{BG_COLOR}"/>
            {rects}
        </g>
    </svg>
    """
    |> display