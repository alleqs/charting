# charting

## Objetivo

Não há um objetivo funcional final. Este é um projeto de prática de F#
e de REPL Driven Development (RDD) via `dotnet fsi` — scripts `.fsx`
soltos, sem `dotnet new console`, sem `.fsproj`. O Tetris que existe
aqui foi só o veículo do exercício (motores de game loop, agentes,
views trocáveis); a intenção é migrar depois para outro domínio (ex.:
leitura de arquivos da B3 e plotagem de candlesticks em tempo real).
Ao ler este repo, não assuma que "terminar o Tetris" é a meta.

**Status: em encerramento.** As views daqui (gnuplot, TUI ANSI,
Magick.NET com kitty e com gstreamer) cumpriram o papel de experimento e
ficam como registro — as conclusões, inclusive as erradas que foram
depois corrigidas por medição, estão nas seções abaixo. A continuação
prevista é um repo novo, com Photino (ver seção de webview) e views
"profissionais" como Eto.Forms.

O que vale carregar para lá, em duas categorias.

**Aplicável já no primeiro dia do repo novo** (é o desenho da view
Photino): **"Contrato da camada JS (`init`/`apply`/`onEvent`)"**, **"O
DOM não é o texto HTML"**, **"TypeScript no webview"**,
**"Blazor/Bolero não é caixa-preta no que importa"** e **"Views por
webview: Photino vs SharpWebview"**.

**Lições gerais, que sobrevivem à troca de stack:** **"Três gargalos
distintos, três consertos distintos"** (o erro de diagnóstico mais caro
desta sessão), **"Custo de ASCII"**, **"O que muda ao sair para um
webview"** e **"RDD não proíbe build; proíbe round-trip"**.

**Código que migra inteiro:** o domínio puro em `tetris/` —
`Game.fsx`/`Types.fsx` são independentes de view e de motor. Mais a
convenção de `#load`, se continuar em `.fsx`.

## Estrutura de diretórios

```
Load.fsx              -- unico ponto de #load do projeto (ver secao abaixo)
engines/               -- mecanismos de despacho ("motores"), independentes de dominio
  Agents.fsx              getAgent/getSyncAgent — implementacao ingenua original
  SafeAgent.fsx           Basic + Supervised — ver engines/SafeAgent.md
  SafeAgent.md
  Debug.fsx               breakHere/resumeHere — "breakpoint" via REPL (ver secao)
views/                 -- backends de renderizacao
  GnuplotDisplay.fsx      janela qt do gnuplot via pipe de texto — validado, usar
  TUI.fsx                 ANSI no proprio terminal, zero deps — validado, ver secao
  SvgGstDemo.fsx          SVG -> Magick.NET -> GStreamer — validado, ver secao
tetris/                -- dominio do jogo (candidato a virar b3/ ou outro no futuro)
  Types.fsx, Constants.fsx, Helper.fsx, Controls.fsx
  Game.fsx               update/getInitState/isNotGameOver — logica pura, unica copia
  tetro_poss_map.json
demos/                 -- entry points finos: dominio x motor x view
  test7-simple-agent.fsx  Agents (ingenuo)
  testAgents.fsx          SafeAgent.Basic
  test8-FRP.fsx           FRP com Seq.scan (polling puro, sem libs externas)
  test9-FRP-lib.fsx       FRP com FSharp.Control.AsyncSeq
  test10-Elmish-subs.fsx  Elmish com Program.withSubscription + Sub.batch
  test11-Elmish-cmd.fsx   Elmish com Tick via Cmd; teclado da janela gnuplot
  test12-Elmish-TUI.fsx   mesmo motor do test11, view TUI; teclado via Console
  test13-halfblock-sprite.fsx  teste visual do bevel diagonal com ▀ (autocontido)
  test15-SafeAgent-conflate.fsx  SafeAgent com conflation ("ultimo estado vence")
old/                   -- experimentos superados, preservados (nao usar como referencia)
```

## Convenção de `#load`: um só arquivo por cadeia de topo

**Regra:** só `Load.fsx` deve ser `#load`ado por um entry point (`demos/*.fsx`).
Nunca `#load` direto em `Types.fsx`, `Constants.fsx` etc. a partir de um
entry point. Cada arquivo de biblioteca continua `#load`ando suas
proprias dependencias diretas — isso mantém o linter/Ionide funcionando
quando você abre qualquer arquivo isolado no editor.

**Por que essa regra existe (bug real, já mordeu uma vez):** o `dotnet fsi`
não deduplica um arquivo `#load`ado quando ele é alcançado por **dois
`#load` de nível superior distintos** no mesmo entry point — mesmo
sendo o mesmo caminho. Cada `#load` de topo recompila sua cadeia de
dependências como uma interação nova, gerando tipos nominalmente
diferentes (`FSI_0002.Types.Tetro` ≠ `FSI_0003.Types.Tetro`) mesmo com
conteúdo idêntico. Sintoma: erro de tipo comparando um valor com "ele
mesmo" vindo de outro módulo `FSI_000N`.

O fix não é eliminar os `#load` internos — é garantir que todo o grafo
de dependências seja alcançado por **uma única cadeia** de `#load` de
topo. `Load.fsx` existe exatamente para isso: ele é o único `#load`
que um entry point faz, e dentro dele (e só dentro dele) os diamantes
de dependência (ex.: `Helper.fsx` e `Controls.fsx` ambos dependendo de
`Types.fsx`) são deduplicados corretamente pelo fsi, porque estão todos
dentro da mesma interação de topo.

Se algum dia precisar depurar isso de novo: o erro tem a forma
`This expression was expected to have type 'FSI_000N.X' but here has
type 'FSI_000M.X'` — é sempre esse bug, não um erro de lógica.

## Caminho de arquivos relativos ao script, não ao cwd

`IO.File.ReadAllText "arquivo.json"` resolve relativo ao **diretório de
trabalho de quem chamou `dotnet fsi`**, não ao arquivo `.fsx` que
contém a chamada. Isso quebra silenciosamente assim que o projeto ganha
subpastas ou é rodado de outro lugar. Use sempre:

```fsharp
IO.Path.Combine(__SOURCE_DIRECTORY__, "arquivo.json")
```

`__SOURCE_DIRECTORY__` é resolvido em tempo de compilação para o
diretório do arquivo que o contém, então funciona não importa de onde
o `dotnet fsi` seja invocado. Aplicado em `tetris/Constants.fsx`.

## Views validadas (rodaram de verdade nesta máquina)

- **Gnuplot** (`views/GnuplotDisplay.fsx`): processo `gnuplot` externo,
  `ProcessStartInfo` com `RedirectStandardInput`, comandos `plot '-'
  matrix with image` enviados por texto a cada frame. Paleta de cores
  construída dinamicamente a partir de `Map<Tetro, string>`. Zero
  NuGet — só o binário `gnuplot` no PATH (`sudo apt install
  gnuplot-qt`). Janela viva, atualiza por pipe, não abre aba nova a
  cada render (diferente de Plotly.NET). **Este é o view "de
  produção" atual do projeto.** A janela também serve de **fonte de
  teclado** (testado de verdade, inclusive com stdin do gnuplot vindo
  de pipe): `bind all "<tecla>" 'print "KEY <tecla>"'` + `set print
  "-"` fazem cada tecla pressionada na janela virar uma linha no
  stdout do gnuplot, que o F# lê com `RedirectStandardOutput`.
  Exposto como `listenKeys : string seq -> (string -> unit) ->
  IDisposable` — de propósito a mesma forma de uma subscrição Elmish,
  mas serve a qualquer motor. Elimina o problema de foco (jogava-se
  clicando de volta no terminal) e o de disputa por stdin. **Sombra da
  peça sem RGBA:** a paleta do `with image` é RGB puro — alpha em
  `'#AARRGGBB'` é aceito e silenciosamente ignorado (testado no 5.4:
  `show palette` → `Color-Model: RGB`). O efeito translúcido da
  projeção é falsificado pré-misturando a cor da peça com o fundo fixo
  na montagem da paleta (função `mix`): alpha sobre fundo constante é
  matematicamente um lerp, resultado visual idêntico. Alpha de verdade
  exigiria migrar para `with rgbalpha` (4 canais por célula — não
  compensa). Pelo mesmo motivo, o "fundo da janela" fora do plot é um
  `set object rectangle ... behind` cobrindo o canvas (o term qt 5.4
  não tem opção `background`). **Envio da matriz em binário, não em
  texto:** `sendMatrix` usa `plot '-' binary array=(w,h)
  format='%uchar'` e escreve os bytes crus no `BaseStream`, em vez do
  `plot '-' matrix` textual. Isso não é microotimização — ver a seção
  "Custo de ASCII" abaixo. Duas coisas que precisaram de verificação:
  **sem `flipy`** (os bytes vão row-major com y=0 na primeira linha,
  igual ao `matrix` textual; conferido renderizando os dois para PNG e
  comparando — saída byte a byte idêntica), e o `send` já dá `Flush` no
  `StreamWriter`, então escrever no `BaseStream` logo depois não
  ultrapassa o cabeçalho preso em buffer. Como os índices vão como
  `%uchar`, `cellIdx`/`tetroIdx`/`shadowIdx` são `byte`.
  **Sprites bicolores com divisão diagonal (MakieObs.jl) — ativos,
  em `renderWithBevel`:** ficaram arquivados por muito tempo porque a
  S=16 o frame custava ~38ms e o auto-repeat do teclado enfileirava
  frames no pipe. O diagnóstico estava errado: montar a matriz custa
  ~1ms, o custo era o **gnuplot reparseando 64 mil inteiros decimais**.
  Com envio binário o mesmo frame caiu de 89,8ms para **11,4ms** (88
  fps, medido com `pngcairo`, já incluindo rasterização real). Não
  precisou de Eto.Forms. `renderWithShadow` (blocos chapados) e
  `renderWithBevel` convivem: os índices do bevel ficam **acima** dos
  chapados numa paleta única (claro/escuro de parede em 16/17,
  tetrominós claros em 18-24, escuros em 25-31, `cbrange [0:31]`), de
  modo que trocar de modo não exige reenviar palette/cbrange — que são
  mandados uma vez só, na configuração da janela. Por isso `WALL_COLOR`
  teve de virar hex (`#BEBEBE`, a `gray` exata do gnuplot): `lighten`/
  `darken` fatiam o RGB com `Substring` e um colorname quebraria o
  `mix`. Cuidado ao
  mexer aí: **não** nomear nada de `KeyPressed` no `GnuplotDisplay` —
  sombreia o case `Msg.KeyPressed` de `Types.fsx` em todos os demos
  (o `open GnuplotDisplay` vem por último) e o erro parece vir do
  demo, não do view.
- **TUI ANSI** (`views/TUI.fsx`): render no próprio terminal — zero
  NuGet, zero processo externo, só `System.Console` e escapes ANSI.
  Célula do tabuleiro = bloco de 2 linhas × 4 colunas de caracteres
  (a célula de fonte tem proporção ~1:2, o dobro de colunas compensa e
  o bloco fica quadrado). Sprites são `string[,]` de "escape de cor +
  glyph", memoizados por `(Cell, char)` — o `Helper.memoize` já é
  chaveado pelos dois argumentos curried. Sombra da peça com o glyph
  `'░'`: mesmo raciocínio do `mix` do gnuplot (ANSI não tem RGBA, mas
  dithering sobre fundo escuro constante é um lerp visual — resultado
  equivalente). **Meio-bloco `▀` dobra a resolução vertical:** o glyph
  pinta a metade de cima da célula com a cor de frente e a de baixo com
  a de fundo, então cada caractere vale 2 subpixels verticais e o bloco
  vira um grid **quadrado** de `(2*SY) × SX` (com `SX = 2*SY`). Só o `▀`
  é necessário — o `▄` é o mesmo truque com os papéis invertidos. Com
  isso o sprite bicolor de divisão diagonal roda aqui de graça (no
  gnuplot ele chegou a ser arquivado por custo, mas o problema era
  codificação, não a stack — ver a seção "Custo de ASCII"): está em
  `renderWithBevel`, com `lighten`/`darken` nos mesmos fatores
  (0.85 branco / 0.62 preto) e um `mix` gêmeo do de `GnuplotDisplay`.
  **Mas o default continua sendo o bloco chapado (`renderWithShadow`),
  e por um motivo estético já verificado numa view de verdade: a
  diagonal só fica aceitável a partir de ~16 degraus.** Com 4 (escala 2)
  ou 6 (escala 3) a serrilha cansa a vista. 16 degraus no terminal
  exigiria escala 8 — tabuleiro de 192 × 168 células —, então o bevel
  fica como opt-in/curiosidade aqui; o lugar certo dele continua sendo
  uma view com rendering próprio (Eto.Forms). O `▀` em si vale por
  outros usos (qualquer coisa que precise de meia célula). A migração
  do `COLOR_MAP` de 256-cores para **truecolor hex**
  (`\x1b[38;2;R;G;Bm`) ficou, porque `lighten`/`darken` fatiam o RGB —
  mesmos hex do gnuplot. Consequência a não esquecer: agora **todo**
  sprite emite o bg explícito, senão o `'░'` da sombra ditheriza contra
  o bg que sobrou da célula anterior da linha; e o frame termina com
  `\x1b[0m` para o bg não vazar para o prompt. Custo medido: frame de
  ~71KB (escala 2) e **0,23ms** de montagem (200 frames, stdout em
  `/dev/null`) — longe da classe do problema do gnuplot.
  **Anti-flicker sem double-buffer:** como cada frame
  repinta todas as células, `Console.Clear()` é redundante e é ele que
  causa o flash em branco — o render só reposiciona o cursor no home
  (`\x1b[H`) e sobrescreve o frame anterior. `init()` entra no
  alternate screen (`\x1b[?1049h`) e esconde o cursor **uma vez**;
  `shutdown()` restaura (`?1049l` + cursor) — sem esse par o terminal
  do usuário fica sem cursor ao sair. Detalhe: restaurar o alt screen
  apaga o frame final (o Game Over some da tela), por isso o demo
  guarda o último estado e imprime um resumo score/status depois do
  `shutdown()`. **Teclado de graça:** a janela de render É o terminal,
  então `Console.ReadKey` no próprio processo resolve input sem
  problema de foco — a view que finalmente elimina a necessidade de
  janela/truque externo (vale a regra do leitor único de stdin). O
  módulo tem `[<RequireQualifiedAccess>]` de propósito: impede `open
  TUI` e, com isso, a classe de bug do `KeyPressed` (bindings da view
  sombreando cases de `Types.fsx` nos demos — ex.: a escala `S` vs o
  tetrominó `S`). Atenção: dentro do próprio arquivo o shadowing ainda
  existe abaixo da definição — o `COLOR_MAP` só escapa por vir antes.
  Demo: `demos/test12-Elmish-TUI.fsx`.
- **SVG -> Magick.NET -> GStreamer** (`views/SvgGstDemo.fsx`):
  a view é uma função pura `estado -> string SVG`; `Magick.NET`
  (`#r "nuget: Magick.NET-Q8-AnyCPU"`) rasteriza para RGB cru;
  `gst-launch-1.0 fdsrc ! rawvideoparse ! videoconvert ! autovideosink
  sync=false` exibe os bytes recebidos via stdin. Medido: ~9ms/frame
  no ciclo completo (SVG + raster + pipe). Vantagem sobre o gnuplot:
  SVG é dado declarativo (cantos arredondados, gradientes, texto),
  bom encaixe com estilo funcional. Requer `gstreamer1.0-tools` e
  Magick.NET; **não requer** os plugins `rsvgdec`/`rsvgoverlay` do
  gstreamer, porque a rasterização acontece no lado .NET, não no
  pipeline do gstreamer. **Ainda não tem solução de teclado**, e o
  truque do gnuplot (`bind` + `print` voltando pelo stdout) **não se
  transporta**: aqui o stdin já está 100% ocupado com bytes de pixel
  (não é um canal de texto/comando como o do gnuplot), e o
  `autovideosink` não tem mecanismo de bind nem canal de volta. Ou
  seja, ao retomar este view o problema original de foco (clicar de
  volta no terminal para o teclado funcionar) provavelmente reaparece
  e precisa de solução própria — cogitar janela auxiliar pequena
  (Eto.Forms/GTK só para capturar teclado) ou hook via X11
  (`xdotool`/similar), não copiar a solução do gnuplot.
- **Eto.Forms**: testado em sessão anterior (smoke test com janela
  GTK via `#r "nuget: Eto.Forms"` + `#r "nuget: Eto.Platform.Gtk"`),
  funcionou, mas não há arquivo `.fsx` no repo ainda — só validação
  pontual. `Eto.Drawing.Bitmap` é a alternativa correta a
  `System.Drawing.Bitmap` (que não funciona em Linux desde .NET 7).
- **Descartados por teste real, não por suposição:** ImageMagick
  sozinho como janela interativa (só tem opções baseadas em arquivo —
  `display -update N` ou `-remote`, latência ruim para jogar); VLC
  como sink de vídeo por pipe (feito para playback com buffer, não
  para injeção de frame sob demanda); Raylib-cs como "só tela" com
  input pelo terminal — funciona, mas foi superado pela família
  gnuplot/SVG por não precisar de binário nativo restrito a jogos.

## RGBA real em SVG: fill-opacity, não hex de 8 dígitos

`views/SvgKittyDisplay.fsx` (SVG -> Magick.NET -> protocolo gráfico do
kitty, exibido inline no terminal via `\x1b_G...`) tentou reaproveitar
o truque de alpha por hex `"#RRGGBBAA"` (ex.: `COLOR_MAP[t] + "20"`)
para a sombra da peça. **Não funciona** — isso é sintaxe CSS Color 4,
e o parser SVG usado pelo Magick.NET (librsvg) não entende no atributo
`fill`: `"#00FFFF20"` virava `"#FFFF20"` opaco (cor errada, sem alpha
nenhum), testado renderizando sobre dois fundos diferentes e comparando
o pixel. O jeito certo, testado e confirmado numericamente (blend
`0.25·frente + 0.75·fundo` bateu exato), é o atributo `fill-opacity`
(ou `style="fill:rgba(...)"`). Diferença real em relação a `TUI.fsx` e
`GnuplotDisplay.fsx`: SVG faz alpha de verdade (librsvg compõe as
camadas), então essa view **não precisa** do truque `mix`/lerp manual
que as outras duas usam por não terem RGBA nativo. Detalhe complementar
usado em `rasterize`: `MagickReadSettings(BackgroundColor = Transparent)`
preserva o canal alpha no PNG gerado — sem isso o Magick.NET achata
para opaco antes mesmo de chegar no kitty (o board aqui pinta seu
próprio fundo sólido por baixo, mas é o correto caso esse retângulo de
fundo seja removido no futuro).

**Efeito colateral que esse `Transparent` revelou (não causou):** a
moldura em volta do tabuleiro sumiu. Até então, quem pintava aquela
borda era o **canvas branco default** do Magick.NET (medido: pixel
`#FFFFFF` na área da parede sem `BackgroundColor`, `#00000000` com
`Transparent`) — ou seja, a borda branca era acidente de rasterização,
não a parede desenhada.

**Convenção de desenho desta view — região sólida vira um rect, não N
rects por célula.** O `render` filtra as células `Wall` de propósito
(`Map.filter`), pelo mesmo critério que já dispensava um rect por
célula vazia do tabuleiro: onde a região é sólida e de geometria fixa,
pinta-se **um** retângulo. Então a moldura é feita por empilhamento —
um rect de `WALL_COLOR` cobrindo todo o viewBox (`COLS+2` × `ROWS+1`),
e por cima o rect de `BG_COLOR` (`x=1`, `COLS` × `ROWS`). A sobra é
exatamente `x=0`, `x=COLS+1` e `y=ROWS`, que são as posições de `Wall`
no modelo — verificado renderizando dos dois jeitos e comparando: saída
idêntica, com 1 rect extra em vez de ~52. Custo do frame completo (SVG
+ raster + base64 + escape): **8,1 ms/frame** contra 8,4 ms na versão
por célula — o gargalo é a rasterização, não a montagem da string, mas
a economia não tem contrapartida. Ambas na faixa dos ~9 ms/frame do
`SvgGstDemo`.

Consequência a não esquecer: a geometria da moldura fica **implícita no
SVG**, não derivada do `board`. Se um dia o tabuleiro ganhar parede no
topo ou contorno irregular, os dois rects passam a discordar do modelo
em silêncio — aí sim vale voltar a renderizar `Wall` célula a célula.
Enquanto a moldura for constante do domínio, o empilhamento vence.
(Nota: com o filtro ativo, o ramo `| Wall -> WALL_COLOR` de `colorFrom`
é inalcançável; ele fica só para a exaustividade do match.)

## Aviso de auditoria do NuGet (Magick.NET) antes do jogo iniciar

Qualquer `.fsx` com `#r "nuget: Magick.NET-Q8-AnyCPU"` (`SvgGstDemo.fsx`,
`SvgKittyDisplay.fsx`) imprime dezenas de `warning NU190x: ... has a
known ... severity vulnerability` no arranque — o ImageMagick nativo
empacotado tem um histórico grande de CVEs (a maioria exige processar
um arquivo malicioso externo pra ser explorável; nenhuma view aqui lê
arquivo de fora, então o risco prático é baixo, mas isso muda no dia
em que alguma view passar a carregar asset de terceiro). **Trocar de
versão não resolve de vez** — testado: até a mais recente disponível
(14.12.0) ainda emitia ~15 avisories de severidades variadas, é traço
estrutural da lib, não bug pontual desta versão.

Fatos medidos sobre esses avisos (importam para escolher a saída):
- São **320 linhas** no caso deste projeto (`Elmish` + `Magick.NET`).
- Saem em **stdout**, não stderr (testado contando `NU19` nos dois
  fluxos separadamente). Ou seja, `2>/dev/null` **não** resolve — e,
  pior, eles compartilham o fluxo com os escapes gráficos do kitty.
- **Reaparecem com o cache quente** — não é custo só do primeiro run.

A chave é a propriedade MSBuild `NuGetAudit=false`. Duas armadilhas de
onde tentar setar isso:
- **Não dá para suprimir de dentro do próprio `.fsx`** — o `#r
  "nuget:"` dispara o restore e imprime os avisos antes de qualquer
  código do script rodar (é a primeira linha do arquivo).
- **Um `Directory.Build.props` na raiz do repo não é lido** — o projeto
  temporário do restore do fsi fica fora da árvore do repo, em
  `~/.packagemanagement/nuget/Projects/<hash>/Project.fsproj`, então o
  MSBuild nunca sobe o diretório até achar o `.props` daqui.

Duas soluções, ambas testadas (320 avisos -> 0):
1. **`~/.packagemanagement/nuget/Projects/Directory.Build.props`** com
   `<NuGetAudit>false</NuGetAudit>`. O MSBuild sobe a árvore a partir do
   projeto temporário e acha esse arquivo. **Funciona com `dotnet fsi`
   puro**, sem mudar o comando — é a opção adotada. Ressalvas: vale para
   todo script fsi da máquina (não só este repo), fica fora do
   versionamento, e mora num diretório gerenciado pelo fsi (se ele
   limpar aquilo, os avisos voltam e basta recriar o arquivo).
2. **`run.sh` na raiz do repo** — `NuGetAudit=false dotnet fsi "$@"`,
   usar `./run.sh demos/xxx.fsx`. Escopado ao repo e versionável, mas
   exige lembrar de trocar o comando.

## Custo de ASCII: o gargalo estava no parse do consumidor

O experimento do bevel a S=16 no gnuplot foi arquivado com o
diagnóstico de "~38ms/frame de serialização". **A atribuição estava
errada, e isso levou à conclusão errada** (que era preciso migrar para
uma view com rendering próprio). Medido depois, separando as etapas:

| S | serializar (CPU nossa) | pipe + consumo do gnuplot |
|---|---|---|
| 1  | 0,0 ms | 0,0 ms |
| 8  | 0,3 ms | 20,4 ms |
| 16 | **0,9 ms** | **81,0 ms** |

Montar o texto sempre foi barato; caro era o gnuplot **reparsear 64 mil
inteiros decimais** por frame (159 KB de ASCII). Trocando para binário
(`plot '-' binary array=(w,h) format='%uchar'`, 64 KB), com
rasterização real medida via `pngcairo`:

| envio a S=16 | ms/frame | fps |
|---|---|---|
| ASCII | 89,8 | 11 |
| binário | **11,5** | **87** |

Lições que valem além deste caso:
- **Meça o consumidor, não só o produtor.** O tempo de parede de um
  `write` num pipe inclui o consumidor; atribuí-lo à própria
  serialização faz procurar o conserto no lugar errado.
- **Texto decimal é caro para dado denso.** Cada valor vira ~2,5 bytes
  e exige `strtol` do outro lado. Para matriz/imagem, formato binário é
  a primeira coisa a tentar — antes de trocar de stack.
- Só desarquive experimento com número novo. Este ficou parado tempo
  demais por um diagnóstico plausível e nunca conferido.

## Lição geral: pipe sem descarte de frame vira fila, não estado

Achado com o experimento de sprites do gnuplot (ver acima), mas a causa
é estrutural e vale para **qualquer** view que empurre frames por um
pipe bloqueante sem coalescência (gstreamer via `fdsrc`, terminal via
stdout, etc.): se a produção de frames (auto-repeat de tecla, tick)
for mais rápida que o consumo/render do outro lado, os frames
enfileiram — o pipe é FIFO fiel, entrega todo estado intermediário,
mesmo obsoleto. O sintoma não é "input atrasado", é "o vídeo atrasado
continua tocando" mesmo depois de soltar a tecla. Não tem solução
barata dentro da arquitetura de pipe de texto/bytes puro; a saída é um
"último estado vence" antes de enviar — ex.: um agente/ref que só
guarda o `ViewParams` mais recente e um loop de render separado que
lê esse valor no seu próprio ritmo, descartando frames intermediários
de propósito.

## Três gargalos distintos, três consertos distintos

A confusão mais cara desta sessão foi tratar "o jogo está lento" como um
problema só. Apareceram **três**, e cada um só cede ao conserto do seu
tipo. Aplicar o remédio errado custou meses de experimento arquivado.

| gargalo | exemplo medido aqui | o que resolve | buffer resolve? |
|---|---|---|---|
| **CPU nossa** para produzir o frame | rasterizar SVG pesado: 47 ms | fazer menos trabalho: cache de camada estática, dirty rect | **não** |
| **produtor mais rápido que o consumidor** | escrita no pipe presa: 32 ms | **conflation** (descartar estado obsoleto) | sim, mal |
| **consumidor lento por formato ruim** | gnuplot parseando ASCII: 81 ms | trocar a codificação (binário) | **não** |

Regras que sobrevivem ao caso:

- **Buffer nunca encolhe gargalo.** Ele não cria ciclo de CPU: um frame
  que custa X ms custa X com um, dois ou dez buffers. Buffer serve para
  *desacoplar* produtor de consumidor e para não exibir frame pela
  metade — nada além disso.
- **Double buffering perde para conflation, mas triple buffering *é*
  conflation.** Um double buffer é uma fila de profundidade 2: se o
  produtor é persistentemente mais rápido, ela enche e você volta a
  bloquear — comprou um frame de folga. Conflation é um slot de
  profundidade 1 que **sobrescreve**, então não enche por definição. Com
  três buffers o produtor nunca bloqueia e sempre apresenta o mais
  recente concluído, descartando intermediários — que é exatamente
  conflation. O conceito não estava errado; a variante *depth-2* estava.
- **Meça o consumidor, não só o produtor.** O tempo de parede de um
  `write` num pipe inclui quem lê do outro lado. Atribuir isso à própria
  serialização manda procurar o conserto no lugar errado (foi o erro do
  experimento arquivado do bevel: 0,9 ms eram nossos, 81 ms eram do
  gnuplot).
- **Conflation descarta frame, nunca lógica.** Medido no
  `test15-SafeAgent-conflate.fsx`: 60 estados produzidos, 16
  renderizados, 44 descartados — e o jogo avançou os 60. Nenhuma tecla
  ignorada.

## Views por webview: Photino vs SharpWebview (avaliado, não implementado)

Motivação: SVG **com CSS** (transições, `@keyframes`, variáveis) — que o
Magick.NET/librsvg não faz, porque librsvg não é motor de layout. As
duas candidatas embrulham o webview nativo do sistema (WebKitGTK no
Linux), sem empacotar Chromium.

**Ambas carregam em `dotnet fsi` puro**, com o nativo resolvido pelo
`#r "nuget:"` — testado, sem `.fsproj`. Requisito de sistema:
`libwebkit2gtk-4.1` (as duas linkam contra ela).

**Armadilha de glibc, que já inverteu a decisão uma vez:** em Ubuntu
22.04 (glibc 2.35 / GLIBCXX 3.4.30) o `Photino.Native.so` **não
carregava** — exige GLIBC 2.38 e GLIBCXX 3.4.31. Em Pop!_OS 24.04
(glibc 2.39 / GLIBCXX 3.4.33) passou. Diagnóstico rápido antes de
qualquer código: `ldd <pacote>/runtimes/linux-x64/native/*.so | grep
"not found"`.

**Photino é a escolha, pelo formato da fronteira.** MVU é fire-and-forget
nos dois sentidos, e a API dele é exatamente isso:

| | Photino.NET | SharpWebview |
|---|---|---|
| render (nativo → JS) | `SendWebMessage(string)` — mensagem | `Evaluate(js)` — injeta JS |
| dispatch (JS → nativo) | `WebMessageReceived` — evento | `Bind(nome, cb)` — **RPC** com Promise |
| marshalling p/ thread de UI | `Invoke(Action)` | `Dispatch(Action)` |
| gate do processo | `WaitForClose()` | `Run()` |

Usar `Bind` para dispatch é o mesmo desconforto do `Call` onde cabia
`Cast` (ver `test15`). SharpWebview não fica desqualificado: `Evaluate`
é mais direto e `InitScript` injeta a camada de view no load.

Detalhes achados que economizam tempo:
- **`LogVerbosity <- 0`**: o Photino loga cada `SendWebMessage` em
  stdout por padrão. Num jogo isso polui o fluxo (mesma classe de
  problema dos avisos do NuGet).
- Chamar `Terminate()`/`Close()` fora da thread de UI gera
  `Gtk-CRITICAL: gtk_main_quit: assertion 'main_loops != NULL' failed`.
  Vale a mesma regra do render: passe por `Invoke`/`Dispatch`.

**`Photino.Blazor` funciona em fsi** (testado: o `RenderBatch` chegou ao
webview), mas exige dois contornos: montar um `wwwroot/index.html` à mão
(o pacote **não** traz — num projeto o MSBuild comporia os static web
assets) e usar a sobrecarga `CreateDefault(IFileProvider, args)` com um
`PhysicalFileProvider`. O `blazor.webview.js` vem embutido como recurso
no assembly, então é servido sozinho.

**`Bolero` NÃO sobe em fsi.** Conflito duro de assembly: ele depende de
`Microsoft.AspNetCore.Components` 8.x (e de `Components.WebAssembly` —
é feito para Blazor WASM), enquanto `Photino.Blazor` 4.x traz a 9.0.1;
o .NET carrega só uma versão por contexto. Tentado também com
`Photino.Blazor` 3.2.0, sem sucesso. Num `.fsproj` o NuGet provavelmente
reconciliaria — o `#r "nuget:"` não faz unificação transitiva de versão.

**Consequência arquitetural a não esquecer:** Bolero (como Fable+Feliz)
roda o próprio loop Elmish por dentro, então **substitui os motores**
deste repo — SafeAgent, AsyncSeq, agentes, conflation viram bypass. Para
um projeto cujo objetivo é *comparar motores*, isso colapsa tudo em
"Elmish". A escolha é legítima, mas é troca de premissa, não etapa
seguinte.

## O que muda (e o que não muda) ao sair para um webview

Vale registrar porque é contraintuitivo: **as técnicas desta sessão não
somem, mudam de dono.**

- **Dirty rect sai do nosso código, não do problema.** O motor do
  navegador já faz damage region internamente. Do nosso lado sobrevive
  como a regra "não reconstrua o DOM, mude atributo" — mesmo princípio,
  não refazer o que não mudou. E é obrigatório: trocar `innerHTML` a
  cada frame recria os nós e **reinicia toda transição/`@keyframes`**,
  ou seja, mata justamente o CSS que motivou a migração.
- **Conflation continua valendo e fica trivial.** O canal
  `SendWebMessage` também é fila. O idioma vira: guardar o último estado
  numa variável e pintar no próximo `requestAnimationFrame` — conflation
  no ritmo do compositor. Com CSS ela melhora: descartar intermediário
  deixa de causar engasgo porque a `transition` interpola o buraco.
- **A lição de codificação muda de alvo.** Deixa de valer para o
  tabuleiro (JSON pequeno) e passa a valer na fronteira F# → JS no dia
  em que trafegar dado numérico denso — o caso da leitura da B3 com
  candlesticks, que é o próximo domínio pretendido.
- **Quem acelera é o compositor, não WebGL.** SVG+CSS no DOM é
  rasterizado e composto pelo WebKit com aceleração de GPU; WebGL só
  entraria com `<canvas>` e chamadas GL — outro caminho, que abre mão do
  CSS declarativo.

## O DOM não é o texto HTML: mutar atributo vs. `innerHTML`

Ponto contraintuitivo que confunde na primeira vez: **a string de HTML é
só um bootstrap.** Ela é parseada uma vez para construir uma árvore de
objetos em memória; depois disso o texto não é mais consultado por
ninguém. O que existe são objetos com **identidade**.

- `elemento.setAttribute(...)` muda um campo de um objeto que **continua
  sendo o mesmo objeto** — preserva transição em andamento, listeners,
  foco, scroll. Não há texto sendo regenerado.
- `pai.innerHTML = "..."` **destrói** os filhos e parseia novos. Objetos
  novos, identidade nova, tudo que estava pendurado morre junto.

Medido (mesmo CSS, `transition: transform 500ms linear`, amostrando na
metade da transição):

```
alvo=200px | meio da transicao -> A(innerHTML)=201px  B(setAttribute)=95px
alvo=400px | meio da transicao -> A(innerHTML)=401px  B(setAttribute)=297px
```

`B` está a meio caminho: a transição rodou. `A` já está no destino. E o
motivo é mais sutil que "a transição reiniciou": o nó de `A` **nasceu**
já com o valor final — não havia "de" onde interpolar. Transição precisa
de um "de" e um "para"; nó recém-criado só tem o "para".

**Quando um virtual DOM é necessário:** a saída de um vDOM é exatamente
uma sequência de `setAttribute` — ele é uma máquina que converte
"descrição completa da árvore" em "mutações mínimas". Se você escreve as
mutações à mão, pulou a máquina e chegou no mesmo lugar. Ele passa a
valer quando a **estrutura** muda (nós entrando, saindo, reordenando),
porque aí calcular o mínimo na mão vira fonte de bug. Para grid de
geometria fixa (tabuleiro de Tetris), estrutura não muda — só atributo —
e vDOM é over-engineering.

Isto já aparecia no repo com outros nomes: `TUI.renderWithShadow` remonta
o frame inteiro (é o modo `innerHTML`); dirty rect é o modo
`setAttribute`; e o `plot '-' matrix` do gnuplot **não tem primitiva de
atualização parcial**, ou seja, força o modo `innerHTML` todo frame — por
isso cache do nosso lado não teria salvado o S=16. O webview é a primeira
view do projeto que oferece mutação parcial, e isso pesa mais que a
aceleração de GPU.

## Contrato da camada JS: `init` / `apply` / `onEvent`

O risco de sair para webview não é o JS crescer em linhas — é
**duplicação de estado**. No instante em que o JS guarda estado próprio
(zoom, item sob o cursor, origem de arrasto), existem dois modelos e o
MVU morreu: duas fontes de verdade divergindo. Volume de código é
sintoma, não a doença.

Mitigação: um contrato **fixo e pequeno**, de três funções e nada mais.

```js
init(config)       // constrói a estrutura UMA vez e guarda as referências
apply(state)       // só muta atributos dos nós que já existem
onEvent(callback)  // encaminha evento BRUTO para o F#
```

Se o contrato não cresce, funcionalidade não tem para onde ir a não ser
para o F#. O padrão que sustenta o `apply` é guardar os ponteiros na
carga:

```js
const cells = [];
for (let y = 0; y < ROWS; y++)
  for (let x = 0; x < COLS; x++) {
    const r = document.createElementNS(NS, 'rect');
    r.setAttribute('x', x); r.setAttribute('y', y);
    r.setAttribute('width', 1); r.setAttribute('height', 1);
    board.appendChild(r);
    cells[y * COLS + x] = r;          // <- sem isto, innerHTML vira a única saída
  }
```

Duas regras que mantêm o contrato honesto:

- **O JS fica ignorante do domínio.** O vocabulário entre os lados é
  id/`data-*`: o JS manda `{tipo:'click', alvo:'candle-42'}` sem saber o
  que é um candle. Quem sabe é o F#.
- **Exceção estreita e nomeada para latência.** Interação que precisa de
  resposta sub-frame (crosshair colado no mouse) pode manter estado
  **efêmero** no JS — derivável do ponteiro e que o domínio nunca
  consulta. Tudo que o domínio consulta (seleção, faixa de zoom) fica em
  F#. Sem essa fronteira escrita, a exceção vira regra.

**Sinergia com o reload:** camada JS sem estado é descartável. Quando o
watcher recarregar a página, não se perde nada — basta o F# chamar
`apply(state)` de novo, com o estado ainda vivo na sessão do fsi. A mesma
regra que protege o MVU torna o hot reload gratuito.

## Blazor/Bolero não é caixa-preta no que importa

Medo natural ao considerar framework: "ele vai reconstruir meu DOM e
matar as animações". **Testado, e é falso.** Um componente Blazor com o
`transform` vindo do estado, mudando a cada 700ms, amostrado a cada
120ms:

```
posicoes vistas: 12 17 60 103 141 184 212 232 274 317 360 398 412 450 487 530 573 612
```

Os alvos eram 12, 212, 412, 612 — as amostras passam pelos
intermediários, ou seja, o renderer do Blazor emite **edições em nível de
atributo**, não substituição de markup. É o mesmo que a mão escreveria.

O que você controla dentro dele: `ShouldRender()` (veta re-render),
`@key` (identidade/reuso de nó entre diffs) e — a válvula de escape que
resolve o caso difícil — `ElementReference` + `IJSRuntime`, que entrega
uma referência ao **nó DOM real** para você chamar JS sobre ele. O
framework cuida da estrutura, você desce ao JS só na parte que precisa de
ajuste fino.

Onde ele realmente limita: **laço por frame** (Blazor renderiza por
mudança de estado, não em `requestAnimationFrame` — para 60fps você
brigaria com ele), **diff grande** (250 células é nada; 10 mil pontos por
frame fazem o próprio diff virar o custo) e depuração (ler o seu
`setAttribute` é mais fácil que inferir o que o diff decidiu).

Daí a divisão por domínio, que vale registrar para o repo seguinte:

| domínio | escolha | motivo |
|---|---|---|
| plotting interativo | Blazor/Bolero | orientado a evento, pesado em estrutura, declarativo compensa |
| retro game | JS à mão (ou canvas) | você quer **possuir** o frame loop |

Híbrido é legítimo, não gambiarra: Blazor para HUD/controles/layout, e um
`ElementReference` entregando a subárvore quente para o JS gerenciar —
mesma lógica das camadas estática e dinâmica do dirty rect, aplicada à
divisão entre framework e código próprio.

**Armadilha de F# com componentes Blazor:** `StateHasChanged` e
`InvokeAsync` são `protected`, e o F# **não os alcança de dentro de
lambda** (erro FS0491). Precisam ser envolvidos em membros do próprio
tipo:

```fsharp
type Mover() as self =
    inherit ComponentBase()
    member private _.Bump() = x <- x + 200; self.StateHasChanged()
    member private _.Tick() = self.InvokeAsync(Action(fun () -> self.Bump())) |> ignore
    override _.OnInitialized() = timer <- new Timer((fun _ -> self.Tick()), null, 700, 700)
```

## TypeScript no webview: quem checa e quem entrega

São **dois problemas separados**, e confundi-los leva a escolher a
ferramenta errada.

**Quem checa: o editor, e ele já é o `tsc`.** O checker de TypeScript do
VSCode não é um linter à parte — é o `tsserver`, o próprio compilador
rodando incremental. Quem usa o editor **já roda tsc o tempo todo**. A
CLI `tsc --noEmit` é a mesma coisa em lote, para CI. Não há terceira
ferramenta a escolher.

**Quem entrega o JS ao webview: um type stripper.** O ideal é apagar os
tipos sem transformar mais nada — o que exige evitar as construções não
apagáveis do TS (`enum`, `namespace`, decorators legados). Ferramentas:
`esbuild` (binário Go único, **não precisa de node/npm instalados** — o
que importa porque esta máquina não tem nenhum dos dois) ou `swc` (que é,
inclusive, o que move o type stripping nativo do Node). O TypeScript tem
flag para **forçar** esse subconjunto apagável, transformando "prometo
não usar enum" em garantia verificada pelo editor — conferir a versão
mínima na hora de montar o projeto.

Descartados, com motivo:
- **JSDoc + `checkJs`**: dá para tipar, mas é sofrível para *modelar
  domínio* — união discriminada em comentário, sem `satisfies`, sem
  exaustividade decente. Quem escolhe F# não vai aceitar essa perda para
  economizar um passo de build.
- **Babel via CDN**: não faz type checking (só apaga anotações), e num
  app de desktop introduz dependência de rede em tempo de execução —
  offline não abre. Vendorizado são ~3 MB para fazer o que o esbuild faz
  em milissegundos. E transpilar no arranque é fazer build em runtime.

## RDD não proíbe build; proíbe round-trip que você espera

Formulação corrigida, porque a anterior ("o repo tem alergia a build")
estava preguiçosa. A restrição real é **o laço**: escrever, marcar,
ALT+ENTER, resultado na mão, com o estado da sessão vivo.

Isso não proíbe compilação — proíbe passo que você precisa **invocar e
aguardar** entre a edição e o resultado. Um `esbuild --watch` roda em
background com rebuild de milissegundos e nunca entra no seu laço:
compatível com RDD.

O atrito inerente é outro: **fsi e hot reload são dois laços
diferentes.** O fsi preserva estado entre avaliações; o reload do JS
perde o dele. A saída já está no contrato acima — camada JS sem estado
torna o reload gratuito.

Consequência para a escolha de stack: **F# em fsi tem RDD melhor que
qualquer opção compilada.** Bolero/Blazor exigem `.fsproj` e
`dotnet watch` — recompilação e restart, não ALT+ENTER com estado
preservado. Para este laço, webview fino com a lógica em fsi ganha do
Blazor exatamente onde mais se valoriza.

## Motores de game loop testados

Todos em `demos/`, todos consomem o mesmo `tetris/Game.fsx` (nenhum
tem sua própria cópia de `update`/`getInitState` — ver seção seguinte).

- **Agents (ingênuo)** — `test7-simple-agent.fsx`: `MailboxProcessor`
  cru, `Cast`/`Call` em tipos separados, reply de `Call` sempre igual
  (`selector` fixo). Mantido de propósito como referência "antes" ao
  lado do `SafeAgent`.
- **SafeAgent.Basic** — `testAgents.fsx`: `Cast`/`Call` unificados,
  reply do `Call` vem do handler como `Result<'Reply, exn>` (nunca
  trava o chamador mesmo se o handler lançar). Ver
  `engines/SafeAgent.md` para a API completa e `Supervised` (restart
  automático estilo supervisor OTP).
- **SafeAgent com conflation** — `test15-SafeAgent-conflate.fsx`:
  mesmo motor, mas resolvendo o "pipe vira fila" (ver lição geral
  abaixo) **dentro do modelo de ator**. Três diferenças em relação ao
  `testAgents.fsx`, todas necessárias: (1) `Cast` no lugar de `Call` —
  com request/reply o produtor anda no ritmo do consumidor e a fila
  nunca cresce, então não há o que conflacionar; (2) um **agente só
  para render**, o que serializa a escrita no stdin do gnuplot (no
  `testAgents.fsx` o `timeLoop` e o `keyboardLoop` chamam `render` de
  duas threads) e isola crash de render da lógica do jogo; (3) a
  conflation em si, que é **um `if`**: `if agente.CurrentQueueLength >
  0 then pula`, porque um frame com outro atrás na fila seria
  sobrescrito na tela de qualquer forma. Medido com render forçado a
  20ms contra eventos a cada 5ms: **60 estados produzidos, 16
  renderizados, 44 descartados (73%)** — e o jogo avançou os 60. Ou
  seja, descarta-se **frame**, nunca lógica. Contraste com a versão
  Elmish do mesmo padrão, que precisa de flags `rendering`/`dirty`
  **no modelo** para reconstruir a mesma informação, porque a fila do
  Elmish é opaca — é a vantagem estrutural do ator aqui, e foi o que
  motivou expor `CurrentQueueLength` no `SafeAgent`. O demo tem
  `EXTRA_RENDER_MS` para tornar isso observável: em jogo normal (bevel
  a ~11ms contra auto-repeat a ~33ms) o descarte é zero, que é o
  resultado certo — conflation é seguro, não acelerador.
- **FRP com `Seq.scan`** — `test8-FRP.fsx`: um `seq { }` gerador
  intercalando `Tick`/tecla via polling (`Console.KeyAvailable`),
  sem libs externas. É o mais simples e o mais "puro" dos quatro.
- **FRP com `AsyncSeq`** — `test9-FRP-lib.fsx`: duas fontes
  (`AsyncSeq.intervalMs` + teclado embrulhado em `Task`),
  `AsyncSeq.merge |> AsyncSeq.scan |> AsyncSeq.takeWhile |> AsyncSeq.iter`.
  Requer `FSharp.Control.AsyncSeq`.
- **Elmish (subscrições)** — `test10-Elmish-subs.fsx`: `Program.mkProgram` +
  `Program.withSubscription` + `Sub.batch` (tick e teclado, ambos como
  subscrição). Duas armadilhas reais
  encontradas aqui, guardar para a próxima vez:
  1. Uma função de subscrição (`Dispatch<Msg> -> IDisposable`) **não
     pode ter um loop síncrono infinito no corpo** — ela precisa
     devolver o `IDisposable` imediatamente. `while true do ...` sem
     `Async.Start`/`Async.StartImmediate` em volta trava o `Elmish`
     para sempre tentando "iniciar" aquela assinatura, e nenhuma
     assinatura seguinte da lista chega a rodar.
  2. `Program.run` (variante "core", sem framework de UI por trás)
     **não bloqueia** — ele dispara `init`+assinaturas e devolve o
     controle na hora. É preciso algo depois dele para segurar o
     processo vivo. **Não use `Console.ReadKey()` para isso se
     alguma assinatura já lê teclado** — os dois competem pelo mesmo
     stdin, e a primeira tecla digitada pode ser "roubada" pelo
     `ReadKey` solto, encerrando o script. Use um gate que não
     toque em stdin, sinalizado pelo próprio estado do jogo:
     ```fsharp
     let gate = new ManualResetEventSlim(false)
     let view s _ =
         render ...
         if s.status = Quit || s.status = GameOver then gate.Set()
     // ... Program.run ...
     gate.Wait()
     ```
- **Elmish (Cmd)** — `test11-Elmish-cmd.fsx`: variação do anterior em que
  o `Tick` sai das subscrições e vira um loop de `Cmd`: o `update` embrulha
  o `update` puro de `Game.fsx` e, no caso `Tick`, devolve
  `Cmd.OfAsync.perform wait () Tick` — cada tick agenda o próximo. Resta
  uma única subscrição, o teclado, lido **na própria janela do gnuplot**
  via `GnuplotDisplay.listenKeys` (ver seção de views) — nada no processo
  lê stdin, e o foco que a janela ganha ao abrir já é o foco certo para
  jogar.

Não existe suporte a breakpoint em `.fsx` no VSCode/Ionide (só o
Visual Studio tem isso para F# Interactive). `engines/Debug.fsx`
implementa o análogo mais próximo do `Infiltrator.jl`: `breakHere`
trava só a thread que chama (via `SemaphoreSlim`), o prompt do fsi
continua livre para inspecionar `probe` e depois liberar com
`resumeHere ()`. Só funciona se o código que você quer pausar já roda
numa thread separada da do REPL (verdade para `MailboxProcessor` e
para qualquer subscrição Elmish/FRP feita com `Async.Start`).

## Coisas para não repetir

- Ao criar um novo "motor" ou view, **não duplique `update`/
  `getInitState`** — eles vivem em `tetris/Game.fsx`, um `open Game`
  resolve.
- Ao adicionar um novo arquivo de biblioteca, ele entra em
  `Load.fsx` na posição certa da ordem de dependência, e ganha seu
  próprio `#load` dos arquivos de que depende diretamente.
- Um subscriber/loop de fundo que lê teclado (`Console.ReadKey`/
  `KeyAvailable`) deve ser a **única** coisa no processo lendo stdin.
  Qualquer "truque para segurar o processo vivo" que também leia
  stdin vai roubar teclas do jogo.
