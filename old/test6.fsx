// #load "Load.fsx"

// open System
// open Agent
// open Types
// open Constants
// open Controls
// open GnuplotDisplay


// let update (msg: Msg) (state: Model): Model =
//     match msg with
//     | Tick tetro -> 
//         if state.status = Paused then state
//         else 
//             let virtualPoss, virtualIdx = calcNextMove state Down 
//             if canMove virtualPoss state.board then
//                 {state with pos=virtualPoss[0]; spinIndex=virtualIdx}
//             else
//                 let tetroPoss = getCurrPoss state
//                 if Helper.isNotGameOver tetroPoss then
//                     let newBoard, _ = Helper.checkClear (Array.append tetroPoss (Set.toArray state.board))
//                     {state with pos=INIT_TETRO_POS; spinIndex=0; tetro=tetro; board=newBoard}
//                 else
//                     {state with status=GameOver}

//     | KeyPressed action when action = Pause -> 
//         // printfn "paused"
//         {state with status = if state.status = Paused then Running else Paused}

//     | KeyPressed action -> 
//         if state.status = Paused then state
//         else     
//             let virtualPoss, virtualIdx = calcNextMove state action
//             if canMove virtualPoss state.board then
//                 {state with pos=virtualPoss[0]; spinIndex=virtualIdx}
//             else
//                 // printfn "Movimento não permitido"
//                 state

// let readKeyboard () = Console.ReadKey true |> _.Key

// let getInitState (): Model = {
//     pos = INIT_TETRO_POS
//     spinIndex = 0
//     tetro = Helper.randomTetro()
//     board = Helper.initBoard()
//     status = Running
// }    

// let getDispachers (update: Msg -> Model -> Model) (initState: Model) =
//     let agent = getSyncAgent update initState id
//     {|
//         keyPressedHandler = fun k -> agent.PostAndAsyncReply (fun rc -> SyncMsg (KeyPressed k, rc))
//         tickHandler = fun () -> agent.PostAndAsyncReply (fun rc -> SyncMsg (Tick (Helper.randomTetro()), rc))
//         fetchState = fun () -> agent.PostAndAsyncReply SyncFetchState
//     |}


// let resp = getDispachers update (getInitState ())
// let handleKeyPressed = resp.keyPressedHandler
// let handleTick = resp.tickHandler
// let fetchState = resp.fetchState


// let rec timeLoop () =
//     async {
//         do! Async.Sleep 1000
//         let! state = handleTick ()
//         render (getCurrPoss state) state.board
//         if state.status <> GameOver then
//             return! timeLoop ()
//     }
   
// Async.StartImmediate <| timeLoop () 

// let rec keyboardLoop () =
//     async {
//         let key = readKeyboard()
//         if key <> ConsoleKey.Escape && key <> ConsoleKey.Q then
//             if Map.containsKey key ACTION_MAP then
//                 let! state = handleKeyPressed ACTION_MAP[key]
//                 if state.status = Running then
//                     render (getCurrPoss state) state.board
//                     return! keyboardLoop ()
//                 elif state.status = Paused then
//                     return! keyboardLoop () 
//                 else
//                     return GameOver
//             else 
//                 return! keyboardLoop ()
//         else 
//             return Quit
//     }

// let status = Async.RunSynchronously <| keyboardLoop ()

// printfn $"{status}"


// // let matrix = array2D [ [1; 2; 3]; [4; 5; 6]; [7; 8; 9] ]
// // let m = Array2D.zeroCreate<int> 3 2
// // m[1, *]

// // let a =  [for i in 1 .. 10 -> string i]
// // System.String.Join(" ", a)

// // [1, 2] |> List.iter (fun n -> printfn $"{n}")

// // let source = array2D [ [ 3; 4 ]; [ 13; 14 ] ]
// // let target = array2D [ [ 2; 2; 2 ]; [ 12; 12; 12 ] ]
// // target[0..1,1..2] <- source
// // target