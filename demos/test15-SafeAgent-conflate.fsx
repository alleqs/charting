#load "../Load.fsx"

open System
open System.Threading
open SafeAgent
open Types
open Constants
open Scoring
open Controls
open Game
open GnuplotDisplay

// =====================================================================
// SafeAgent com CONFLATION ("ultimo estado vence").
//
// Diferencas em relacao ao testAgents.fsx, e o porque de cada uma:
//
// 1. Cast, nao Call. La o teclado e o tick usam `Call` (request/reply),
//    entao quem produz o evento fica esperando o agente responder — a
//    fila nunca cresce, mas o produtor anda no ritmo do consumidor. Com
//    `Cast` (fire-and-forget) o auto-repeat do teclado pode passar na
//    frente do render, que e' a condicao necessaria para haver o que
//    conflacionar.
//
// 2. Quem renderiza e' um agente proprio. No testAgents.fsx o `render`
//    e' chamado pelo timeLoop E pelo keyboardLoop — duas threads
//    escrevendo no mesmo stdin do gnuplot. Aqui todo frame passa por um
//    unico agente, entao a serializacao vem de graca do proprio modelo
//    de ator (e um crash de render nao derruba a logica do jogo, porque
//    sao agentes separados).
//
// 3. A conflation em si e' UM `if`, dentro do handler de render:
//    se ja existe frame mais novo na fila, este seria sobrescrito na
//    tela em seguida — pular economiza o render inteiro sem nenhuma
//    perda visual. Compare com a versao Elmish, que precisa de flags
//    `rendering`/`dirty` no modelo para reconstruir essa informacao,
//    porque a fila do Elmish e' opaca.
// =====================================================================

/// Peso artificial do render, em ms. Com o bevel a ~11 ms/frame e o
/// auto-repeat do teclado a ~30/s (33 ms) ha folga de 3x, entao em jogo
/// normal NADA e' descartado — que e' o resultado certo: a conflation e'
/// seguro, nao acelerador. Suba isto (ex.: 60) para simular a view
/// pesada de SVG com filtros e ver a fila conflacionar de verdade.
let EXTRA_RENDER_MS = 0

// contadores de diagnostico: cada um tem UM unico escritor (o loop do
// agente correspondente), por isso ref simples basta
let produced, rendered, dropped = ref 0, ref 0, ref 0

// O handler precisa consultar a fila do PROPRIO agente, que so existe
// depois de construido — mesmo ovo-e-galinha do `dispatch` no Elmish,
// resolvido do mesmo jeito: um indireto preenchido logo apos.
let mutable pendingFrames : unit -> int = fun () -> 0

let renderAgent =
    Basic<ViewParams, unit, unit, unit>(
        (fun vp () ->
            if pendingFrames () > 0 then
                dropped.Value <- dropped.Value + 1              // ha frame mais novo atras: este morreria na tela
            else
                renderWithBevel vp
                if EXTRA_RENDER_MS > 0 then Thread.Sleep EXTRA_RENDER_MS
                rendered.Value <- rendered.Value + 1),
        (fun () () -> (), ()),
        (),
        onCastError = fun e _ -> eprintfn $"render falhou (jogo segue): {e.Message}")

pendingFrames <- fun () -> renderAgent.CurrentQueueLength

/// Peek: le o estado sem avancar o jogo (unit como 'Call fica
/// ambiguo com "chamar sem argumentos")
type GameCall = Peek

let initState = getInitState <| Helper.randomTetros ()

let gameAgent =
    Basic<Msg, GameCall, Model, Model>(
        (fun msg model ->
            let model' = update msg model
            produced.Value <- produced.Value + 1
            renderAgent.Cast <| getViewParams model'   // fire-and-forget: nao espera desenhar
            model'),
        (fun Peek model -> model, model),
        initState,
        onCastError = fun e _ -> eprintfn $"update falhou (estado preservado): {e.Message}")

let gate = new ManualResetEventSlim false

// teclado na propria janela do gnuplot (mesmo motivo do test11: resolve
// foco e nao disputa stdin com ninguem)
let keyboardSub =
    listenKeys (Map.keys GNUPLOT_ACTION_MAP) (fun k ->
        Map.tryFind k GNUPLOT_ACTION_MAP |> Option.iter (KeyPressed >> gameAgent.Cast))

let rec tickLoop () =
    async {
        let! state = gameAgent.Call Peek
        if state.status = Quit || state.status = GameOver then
            gate.Set()
        else
            do! Async.Sleep (period state.scoring)
            gameAgent.Cast <| Tick (Helper.randomTetros ())
            return! tickLoop ()
    }

renderAgent.Cast <| getViewParams initState     // primeiro frame
Async.Start <| tickLoop ()

gate.Wait()
keyboardSub.Dispose()

let final = Async.RunSynchronously <| gameAgent.Call Peek
closeDisplay ()

printfn $"status: {final.status} | score: {final.scoring.score}"
printfn $"estados produzidos : {produced.Value}"
printfn $"frames renderizados: {rendered.Value}"
printfn $"frames descartados : {dropped.Value}"
if produced.Value > 0 then
    printfn $"conflation descartou %.1f{100.0 * float dropped.Value / float produced.Value}%% dos estados"
