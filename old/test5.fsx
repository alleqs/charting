// #load "Agent.fsx"
// #load "GnuplotDisplay.fsx"

// open System
// open Constants
// open GnuplotDisplay
// open Types
// open Agent

// let getDispachers (update: Msg -> Model -> Model) (initState: Model) =
//     let agent = getAgent update initState
//     {|
//         keyPressedHandler = agent.Post << Msg << KeyPressed
//         handleTick = fun () -> agent.Post <| Msg Tick
//         fetchState = fun () -> agent.PostAndAsyncReply FetchState 
//     |}

// let toSeq (matrix: int array2d) = 
//     seq { for r in 0 .. Array2D.length1 matrix - 1 -> matrix[r, *] }

// let initBoard (): Pos Set = 
//     seq { 
//         yield! Seq.init ROWS (fun i -> (0, i));
//         yield! Seq.init ROWS (fun i -> (COLS + 1, i));
//         yield! Seq.init (COLS + 2) (fun i -> (i, ROWS)) 
//     } |> Set.ofSeq

// let calcNextMove ((x, y): Pos) = function 
//     | Right -> x + 1, y
//     | Left  -> x - 1, y
//     | Down  -> x, y + 1
//     | SpinCW -> x, y
//     | SpinACW -> x, y
//     | NoOp -> x, y

// let canMove (pos: Pos) (board: Pos Set) =
//     not <| Set.contains pos board

// let update (msg: Msg) (state: Model): Model =
//     match msg with
//     | Tick -> 
//         let nextMove = calcNextMove state.pos Down
//         if canMove nextMove state.board then
//             {state with pos=nextMove}
//         else
//             {state with pos=5, -2; board=Set.union (Set.ofArray state.pos) state.board}
//     | KeyPressed action -> 
//         let nextMove = calcNextMove state.pos action
//         if canMove nextMove state.board then
//             {state with pos=nextMove}
//         else
//             // printfn "Movimento não permitido"
//             state

// let readKeyboard () = 
//     Console.ReadKey true
//     |> _.Key

// let toAction (key: ConsoleKey) =
//     Map.tryFind key actionMap


// let getInitState (): Model = {
//     pos = 5, -2
//     board = initBoard()
//     tetro = J
//     status = Running
//     spinIndex = 0
// }    

// let resp = getDispachers update (getInitState ())
// let keyPressedHandler = resp.keyPressedHandler
// let handleTick = resp.handleTick
// let fetchState = resp.fetchState

// // let rec debugLoop (state: Model) =
// //     render [state.poss] state.board
// //     let key = readKeyboard()
// //     if key <> ConsoleKey.Escape then
// //         debugLoop <| update (KeyPressed (toAction key)) state

// let updateScreen () = 
//     async {
//         let! {pos=pos; board=board} = fetchState()
//         render poss board
//     }

// let rec timeLoop () =
//     async {
//         do! Async.Sleep 1000
//         handleTick ()
//         do! updateScreen()
//         return! timeLoop ()
//     }
    
// Async.StartImmediate <| timeLoop ()

// let rec keyboardLoop () =
//     async {
//         do! updateScreen()
//         let key = readKeyboard()
//         if key <> ConsoleKey.Escape then
//             keyPressedHandler <| toAction key
//             return! keyboardLoop () 
//     }

// Async.RunSynchronously <| keyboardLoop () 

// printfn "Saindo..." 


// // let matrix = array2D [ [1; 2; 3]; [4; 5; 6]; [7; 8; 9] ]

// // matrix[1, *]

