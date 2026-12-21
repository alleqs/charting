module SafeAgent

open System

// =====================================================================
// TIER 1 — cast + call unificados; a resposta do call vem do handler
// (nao de um selector fixo); o AsyncReplyChannel SEMPRE e respondido,
// mesmo se o handler lancar — senao quem chamou trava para sempre
// (ou estoura um TimeoutException generico, escondendo o erro real).
// Uso: quando um crash de call deve ser visivel para quem chamou, e um
// crash de cast so precisa nao matar o loop.
// =====================================================================

type private Msg<'Cast, 'Call, 'Reply> =
    | Cast of 'Cast
    | Call of 'Call * AsyncReplyChannel<Result<'Reply, exn>>

type Basic<'Cast, 'Call, 'Reply, 'Model>
    (handleCast: 'Cast -> 'Model -> 'Model,
     handleCall: 'Call -> 'Model -> 'Reply * 'Model,
     init: 'Model,
     ?onCastError: exn -> 'Model -> unit) =

    let onCastError = defaultArg onCastError (fun _ _ -> ())

    let mailbox =
        MailboxProcessor<Msg<'Cast, 'Call, 'Reply>>.Start(fun inbox ->
            let rec loop model =
                async {
                    let! msg = inbox.Receive()
                    match msg with
                    | Cast c ->
                        let next =
                            try handleCast c model
                            with e -> onCastError e model; model    // estado preservado
                        return! loop next
                    | Call (c, rc) ->
                        let next =
                            try
                                let reply, model' = handleCall c model
                                rc.Reply (Ok reply)
                                model'
                            with e ->
                                rc.Reply (Error e)                  // caller nunca trava
                                model
                        return! loop next
                }
            loop init)

    member _.Cast(c: 'Cast) = mailbox.Post (Cast c)

    /// Mensagens ainda na fila. Existe para permitir *conflation*: um
    /// handler pode consultar isto e pular trabalho caro (tipicamente
    /// render) quando ja ha mensagem mais nova esperando — o resultado
    /// seria sobrescrito em seguida de qualquer forma. E' a vantagem
    /// estrutural do agente sobre o Elmish, cuja fila e' opaca e por isso
    /// obriga a reconstruir essa informacao com flags dentro do modelo.
    /// Ver demos/test15-SafeAgent-conflate.fsx.
    member _.CurrentQueueLength = mailbox.CurrentQueueLength

    /// timeoutMs: como GenServer.call, mas sem valor default de 5s —
    /// omita para esperar indefinidamente.
    member _.Call(c: 'Call, ?timeoutMs: int) : Async<'Reply> =
        async {
            let! result =
                match timeoutMs with
                | Some t -> mailbox.PostAndAsyncReply((fun rc -> Call(c, rc)), t)
                | None -> mailbox.PostAndAsyncReply(fun rc -> Call(c, rc))
            return
                match result with
                | Ok reply -> reply
                | Error e -> raise e    // relanca a excecao REAL no chamador
        }


// =====================================================================
// TIER 2 — como o Basic, mas um crash pode reiniciar o agente
// (one-for-one, ao estilo supervisor OTP). A troca do mailbox interno
// fica atras de um indireto: a API publica (Cast/Call) nao muda mesmo
// apos um restart, porque sempre le o mailbox "atual" no momento da
// chamada.
// =====================================================================

type RestartStrategy<'Model> =
    /// reinicia o loop com o ultimo estado bom conhecido (antes do crash)
    | KeepState
    /// reinicia sempre a partir de um estado fixo (o `init`, tipicamente)
    | ResetToInit of 'Model

type Supervised<'Cast, 'Call, 'Reply, 'Model>
    (handleCast: 'Cast -> 'Model -> 'Model,
     handleCall: 'Call -> 'Model -> 'Reply * 'Model,
     init: 'Model,
     ?strategy: RestartStrategy<'Model>,
     ?maxRestarts: int) =

    let strategy = defaultArg strategy KeepState
    let maxRestarts = defaultArg maxRestarts 5
    let crashed = Event<exn>()
    let mutable restarts = 0
    let mutable current : MailboxProcessor<Msg<'Cast, 'Call, 'Reply>> = Unchecked.defaultof<_>

    let rec spawn model =
        MailboxProcessor<Msg<'Cast, 'Call, 'Reply>>.Start(fun inbox ->
            let rec loop model =
                async {
                    let! msg = inbox.Receive()
                    match msg with
                    | Cast c ->
                        match (try Ok (handleCast c model) with e -> Error e) with
                        | Ok next -> return! loop next
                        | Error e -> return! restart e model
                    | Call (c, rc) ->
                        match (try Ok (handleCall c model) with e -> Error e) with
                        | Ok (reply, next) ->
                            rc.Reply (Ok reply)
                            return! loop next
                        | Error e ->
                            rc.Reply (Error e)      // caller nunca trava, mesmo com restart a seguir
                            return! restart e model
                }
            and restart e model =
                async {
                    crashed.Trigger e
                    if restarts < maxRestarts then
                        restarts <- restarts + 1
                        let nextModel = match strategy with KeepState -> model | ResetToInit m -> m
                        current <- spawn nextModel   // mensagens na mailbox morta se perdem, como no OTP
                    // else: supervisor "desiste" — agente fica parado, mailbox acumula sem processar
                }
            loop model)

    do current <- spawn init

    /// dispara a cada crash (antes do restart, ou antes de desistir se o teto foi atingido)
    member _.Crashed = crashed.Publish
    member _.RestartCount = restarts

    member _.Cast(c: 'Cast) = current.Post (Cast c)

    /// Ver Basic.CurrentQueueLength. Aqui le sempre o mailbox atual, que
    /// um restart pode ter trocado (mensagens do mailbox morto se perdem,
    /// como no OTP — entao a contagem cai para 0 apos um crash).
    member _.CurrentQueueLength = current.CurrentQueueLength

    member _.Call(c: 'Call, ?timeoutMs: int) : Async<'Reply> =
        async {
            let mailbox = current   // snapshot: evita corrida se um restart trocar `current` durante o await
            let! result =
                match timeoutMs with
                | Some t -> mailbox.PostAndAsyncReply((fun rc -> Call(c, rc)), t)
                | None -> mailbox.PostAndAsyncReply(fun rc -> Call(c, rc))
            return
                match result with
                | Ok reply -> reply
                | Error e -> raise e
        }
