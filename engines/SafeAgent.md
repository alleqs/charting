# SafeAgent

Duas variantes de `MailboxProcessor` embrulhado ao estilo `gen_server`
(Erlang/OTP), pensadas para consertar o ponto mais frágil do padrão
"agente" mais comum em F#: **um crash dentro do loop mata o
`MailboxProcessor` em silêncio**, e qualquer `PostAndAsyncReply`
pendente ou futuro trava para sempre (ou estoura um `TimeoutException`
genérico, sem indicar a causa real).

Arquivo: `SafeAgent.fsx`.

## O princípio de design

O reply de um `Call` é sempre `Result<'Reply, exn>`, nunca `'Reply` cru.
Isso garante que o `AsyncReplyChannel` é respondido **sempre**, mesmo
quando o handler lança exceção — o erro vira dado, não um travamento.
`agent.Call(...)` relança a exceção original no chamador (`raise e`),
então o comportamento observado por quem chama é idêntico ao de uma
chamada síncrona comum que falhou: a exceção certa, na hora certa, sem
timeout mascarando a causa.

Prova do problema que isso evita: com um `try/with` ingênuo em volta de
um handler de `Call` que não garante `rc.Reply` em todos os caminhos,
um crash faz o chamador ficar esperando uma resposta que nunca chega.

## `SafeAgent.Basic`

```fsharp
Basic<'Cast, 'Call, 'Reply, 'Model>(
    handleCast: 'Cast -> 'Model -> 'Model,
    handleCall: 'Call -> 'Model -> 'Reply * 'Model,
    init: 'Model,
    ?onCastError: exn -> 'Model -> unit)
```

- `Cast`/`Call` unificados num único `MailboxProcessor` (sem dois
  construtores paralelos para fire-and-forget e request/reply).
- A resposta do `Call` vem do `handleCall`, não de um `selector` fixo
  aplicado a toda mensagem — cada chamada pode devolver algo diferente,
  como o `handle_call` do OTP (`{:reply, reply, new_state}`).
- Crash em `Cast`: capturado, estado anterior preservado, hook opcional
  `onCastError` (logar e seguir). O agente continua respondendo depois.
- Crash em `Call`: capturado, relançado no chamador via `raise`, estado
  anterior preservado, agente segue vivo e funcional.
- Timeout por chamada é opcional e por-chamada
  (`agent.Call(msg, timeoutMs = 500)`), não um padrão global — mais
  parecido com o terceiro argumento do `GenServer.call/3` do Erlang do
  que com um timeout fixo.

Membros:

```fsharp
member Cast: 'Cast -> unit
member Call: 'Call * ?timeoutMs: int -> Async<'Reply>
```

Use esta camada quando um crash isolado (bug de lógica, dado
inesperado) não deve tirar o processo do ar, mas reinício automático
não é necessário — o estado "congela" no ponto anterior ao erro e o
sistema segue operando com ele.

## `SafeAgent.Supervised`

```fsharp
Supervised<'Cast, 'Call, 'Reply, 'Model>(
    handleCast: 'Cast -> 'Model -> 'Model,
    handleCall: 'Call -> 'Model -> 'Reply * 'Model,
    init: 'Model,
    ?strategy: RestartStrategy<'Model>,
    ?maxRestarts: int)

type RestartStrategy<'Model> =
    | KeepState           // reinicia o loop com o ultimo estado bom
    | ResetToInit of 'Model
```

Mesma API pública do `Basic`, mas o `MailboxProcessor` interno pode ser
**substituído** silenciosamente atrás de uma referência mutável — um
crash (em `Cast` ou `Call`) dispara um restart "one-for-one" ao estilo
supervisor OTP:

- Evento `Crashed: IEvent<exn>` dispara a cada crash, antes do restart
  (ou antes de desistir, se o teto foi atingido).
- `RestartCount: int` — quantos restarts já ocorreram.
- `maxRestarts` (padrão 5): depois do teto, o supervisor "desiste" — o
  agente fica parado (mailbox morta acumula mensagens sem processar),
  análogo a um supervisor OTP esgotado, sem derrubar o processo host.
- `strategy`: `KeepState` retoma do último estado bom antes do crash;
  `ResetToInit m` sempre volta a um estado fixo (tipicamente o `init`).
- Mensagens na fila do agente morto **se perdem no restart** — é
  proposital e fiel ao OTP (um processo Erlang reiniciado também começa
  com mailbox vazia).
- `Call` sempre lê a referência "atual" no momento da chamada, então
  não há corrida mesmo que um restart aconteça no meio de um `await`.

Membros:

```fsharp
member Crashed: IEvent<exn>
member RestartCount: int
member Cast: 'Cast -> unit
member Call: 'Call * ?timeoutMs: int -> Async<'Reply>
```

Use esta camada quando quiser que o sistema sobreviva a bugs de lógica
sem intervenção manual — ao custo de, dependendo da estratégia, perder
o estado do momento do crash.

## Encaixe no Tetris (`testAgents.fsx`)

O jogo só usa `Call` (toda mensagem devolve o `Model` inteiro); `Cast`
fica de fora. Um envelope local (`GameCall`) separa "o que pode
acontecer no jogo" (`Msg`, em `Types.fsx`) de "como o agente lida com
pedidos" (a necessidade de uma leitura que não avança o jogo):

```fsharp
type GameCall = Advance of Msg | Peek

let agent =
    Basic(
        (fun () model -> model),     // este jogo nao usa cast
        (fun call model ->
            match call with
            | Advance msg -> let model' = update msg model in model', model'
            | Peek -> model, model),
        getInitState <| Helper.randomTetros ())

let handleKeyPressed = agent.Call << Advance << KeyPressed
let handleTick = agent.Call << Advance << Tick
let fetchState () = agent.Call Peek
```

`timeLoop`/`keyboardLoop` não mudam: como já falavam com o agente só
através de `Msg -> Async<Model>`, trocar o que há por trás dessa
fronteira não vaza para quem consome.

Nota conceitual: `fetchState`/`Peek` não *avança o domínio* (não chama
`update`), mas **não é livre de efeito** — o tipo `Async<Model>` já
denuncia isso: invocá-lo cruza a fronteira da mailbox (posta numa fila
mutável, troca de thread, sincroniza via canal de resposta). A
distinção correta é command/query separation aplicada a um mundo com
efeito: `Advance` é comando (muta o que os próximos consumidores veem),
`Peek` é consulta (não muta) — mas ambos são operações efetivas.

## Sugestões de uso

**1. Depuração via `Peek`, sem avançar o jogo.** Chame do prompt a
qualquer momento sem "gastar" um tick ou tecla:

```fsharp
fetchState () |> Async.RunSynchronously
```

**2. Reproduzir uma sequência de bug determinística.** Como toda
entrada passa por `Advance`, dá para isolar um crash relatado e
re-simular no REPL sem depender do timing real do jogo:

```fsharp
[ KeyPressed SpinCW; KeyPressed SpinCW; Tick (Helper.randomTetros ()) ]
|> List.map (Advance >> agent.Call >> Async.RunSynchronously)
|> List.last
```

**3. Trocar para `Supervised` quando quiser "o jogo nunca trava, mesmo
com bug":**

```fsharp
let agent =
    Supervised(
        (fun () model -> model),
        (fun call model ->
            match call with
            | Advance msg -> let m' = update msg model in m', m'
            | Peek -> model, model),
        getInitState <| Helper.randomTetros (),
        strategy = KeepState)   // crash nao reseta a partida

agent.Crashed.Add(fun e -> eprintfn "bug no update: %s" e.Message)
```

Com `KeepState`, um `Tick`/tecla que exponha um bug de lógica é
descartado e o jogo continua da posição anterior — útil para não
perder uma partida em andamento por causa de um bug a investigar
depois, já que `Crashed` avisa exatamente quando isso acontece.

**4. Timeout no `Call`**, hábito defensivo mesmo quando o handler é
puro e rápido:

```fsharp
let handleTick tetros = agent.Call (Advance (Tick tetros), timeoutMs = 500)
```

## O que isto não é

Ambas as camadas continuam sendo um único processo lógico — sem árvore
de supervisão (supervisor de supervisores), sem distribuição entre
máquinas, sem persistência de estado entre reinícios do host .NET. Para
produção nesse nível, o caminho é **Akka.NET** (ou **Akkling**, o
wrapper F# idiomático). `SafeAgent` cobre "um ator confiável dentro de
um processo" — não tenta ser um substituto de framework de atores
distribuído.
