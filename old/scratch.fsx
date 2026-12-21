#r "nuget: Magick.NET-Q8-AnyCPU, 14.6.0"

open ImageMagick
open System.Text
open System

let W, H = 400, 400
[<Literal>]
let CHUNK_SIZE = 4096

let svg = $"""
    <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100" width="{W}" height="{H}">
        <circle cx="25" cy="25" r="25" fill="red"/>
        <circle cx="75" cy="25" r="25" fill="red"/>
        <circle cx="25" cy="75" r="25" fill="red"/>
        <circle cx="75" cy="75" r="25" fill="red"/>
    </svg>
    """
let rasterize (svg: string): byte array =
    let settings = MagickReadSettings(Format = MagickFormat.Svg)
    use img = new MagickImage(Encoding.UTF8.GetBytes svg, settings)
    // img.Depth <- 8u
    img.ToByteArray MagickFormat.Png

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

// Console.Out.Flush()
printfn ""